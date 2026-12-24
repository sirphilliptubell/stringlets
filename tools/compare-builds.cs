// Compares the compiled code of two builds member by member, to prove that moving code changed nothing.
// Build the source before and after (Release), keep both sets of assemblies, then run from the repo root:
//   dotnet run tools/compare-builds.cs -- <before> <after> [--namespace <name>] [--show]
// <before> and <after> are two assemblies, or two folders whose files of the same name are compared. --namespace
// compares only the types of exactly that namespace (for a test assembly with the source embedded in it). --show prints
// both versions of each member that differs.
//
// Compared: each method's IL, locals, InitLocals (cleared by [SkipLocalsInit]), implementation flags (inlining),
// exception regions, signature and attributes; each type's flags, attributes, layout and fields, instance fields in
// order. Not compared: metadata order, debug information, and the numbers in compiler-generated names, which say where
// in its type a method is.
// "differs", "added" and "removed" exit with 1. "reordered" is a static constructor that runs the same initializers in
// another order (partial files compile in path order): fine when no initializer reads another field, so check that.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Text;
using System.Text.RegularExpressions;

string? ns = null;
bool show = args.Contains("--show");
var paths = new List<string>();
for (int i = 0; i < args.Length; i++)
{
    if (args[i] == "--namespace" && i + 1 < args.Length) ns = args[++i];
    else if (args[i] != "--show") paths.Add(args[i]);
}
if (paths.Count != 2)
{
    Console.Error.WriteLine("usage: dotnet run tools/compare-builds.cs -- <before> <after> [--namespace <name>] [--show]");
    return 2;
}

var pairs = new List<(string Name, string Before, string After)>();
if (Directory.Exists(paths[0]))
{
    foreach (string before in Directory.GetFiles(paths[0], "*.dll").Order(StringComparer.Ordinal))
        pairs.Add((Path.GetFileName(before), before, Path.Combine(paths[1], Path.GetFileName(before))));
}
else pairs.Add((Path.GetFileName(paths[0]), paths[0], paths[1]));
if (pairs.Count == 0)
{
    Console.Error.WriteLine("No assemblies in " + paths[0]);
    return 2;
}

int failures = 0;
foreach ((string name, string beforePath, string afterPath) in pairs)
{
    SortedDictionary<string, List<string>> before = Build.Read(beforePath, ns), after = Build.Read(afterPath, ns);
    int differences = 0, reordered = 0;
    foreach (string key in before.Keys.Union(after.Keys).Order(StringComparer.Ordinal))
    {
        string? verdict =
            !after.TryGetValue(key, out List<string>? now) ? "removed"
            : !before.TryGetValue(key, out List<string>? old) ? "added"
            : old.SequenceEqual(now) ? null
            : key.Contains("::.cctor(", StringComparison.Ordinal) && Build.SameInitializers(old, now) ? "reordered"
            : "differs";
        if (verdict is null) continue;
        if (verdict == "reordered") reordered++; else differences++;
        Console.WriteLine($"{name}: {verdict}: {key}");
        if (show) Console.WriteLine($"--- before\n{string.Join("\n", before.GetValueOrDefault(key) ?? [])}--- after\n{string.Join("\n", after.GetValueOrDefault(key) ?? [])}");
    }
    Console.WriteLine($"{name}: {before.Values.Sum(v => v.Count)} members and types compared, {differences} different, {reordered} reordered.");
    if (before.Count == 0) differences++; // nothing compared proves nothing
    failures += differences;
}
return failures == 0 ? 0 : 1;

/// <summary>One assembly as text per member, with names in place of metadata tokens.</summary>
internal sealed class Build
{
    private static readonly OpCode[] s_oneByte = new OpCode[256], s_twoByte = new OpCode[256];

    static Build()
    {
        foreach (System.Reflection.FieldInfo f in typeof(OpCodes).GetFields())
        {
            if (f.GetValue(null) is not OpCode op) continue;
            ushort value = unchecked((ushort)op.Value);
            if (op.Size == 1) s_oneByte[value] = op; else s_twoByte[value & 0xFF] = op;
        }
    }

    private readonly MetadataReader _md;
    private readonly PEReader _pe;
    private readonly Names _names;

    private Build(PEReader pe)
    {
        _pe = pe;
        _md = pe.GetMetadataReader();
        _names = new Names();
    }

    /// <summary>Descriptions by member. A key holds several when only the removed numbers told two generated members apart.</summary>
    public static SortedDictionary<string, List<string>> Read(string path, string? ns)
    {
        using var pe = new PEReader(new MemoryStream(File.ReadAllBytes(path)));
        var build = new Build(pe);
        var members = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
        void Add(string key, string text)
        {
            if (!members.TryGetValue(key, out List<string>? list)) members[key] = list = [];
            list.Add(text);
        }
        foreach (TypeDefinitionHandle handle in build._md.TypeDefinitions)
        {
            if (ns is not null && build.OuterNamespace(handle) != ns) continue;
            TypeDefinition type = build._md.GetTypeDefinition(handle);
            string typeName = build._names.GetTypeFromDefinition(build._md, handle, 0);
            Add("type " + typeName, build.Describe(type));
            foreach (MethodDefinitionHandle m in type.GetMethods())
            {
                MethodDefinition method = build._md.GetMethodDefinition(m);
                Add($"{typeName}::{build.Name(method.Name)}{build.Signature(method.DecodeSignature(build._names, null))}", build.Describe(method));
            }
        }
        foreach (List<string> list in members.Values) list.Sort(StringComparer.Ordinal);
        return members;
    }

    /// <summary>True when two static constructors store the same values in the same fields, in any order.</summary>
    public static bool SameInitializers(List<string> before, List<string> after)
    {
        // The part before the code (flags, locals) is an item of its own, so that it doesn't depend on which statement is first.
        static string[] Statements(string body) => Regex.Split(body, @"(?<=\n  code\n|\n\s*stsfld [^\n]*\n)").Order(StringComparer.Ordinal).ToArray();
        return before.Count == 1 && after.Count == 1 && Statements(before[0]).SequenceEqual(Statements(after[0]));
    }

    /// <summary>
    /// Drops a method's position in its type from compiler-generated names, and keeps the position within the method:
    /// <c>&lt;Replace&gt;b__12_0</c> becomes <c>&lt;Replace&gt;b__#_0</c>.
    /// </summary>
    public static string Generated(string name)
    {
        if (!name.Contains('<', StringComparison.Ordinal)) return name;
        name = Regex.Replace(name, @"(__|DisplayClass|\|)\d+(?=_|$|/|`|<)", "$1#");
        return Regex.Replace(name, @"<\d+>__", "<#>__");
    }

    private string Name(StringHandle handle) => Generated(_md.GetString(handle));

    private string OuterNamespace(TypeDefinitionHandle handle)
    {
        TypeDefinition type = _md.GetTypeDefinition(handle);
        while (!type.GetDeclaringType().IsNil) type = _md.GetTypeDefinition(type.GetDeclaringType());
        return _md.GetString(type.Namespace);
    }

    private string Signature(MethodSignature<string> s) =>
        $"{(s.GenericParameterCount > 0 ? "`" + s.GenericParameterCount : "")}({string.Join(", ", s.ParameterTypes)}) : {s.ReturnType}{(s.Header.IsInstance ? "" : " static")}";

    private string Describe(TypeDefinition type)
    {
        TypeLayout layout = type.GetLayout();
        var text = new StringBuilder($"{type.Attributes} base {(type.BaseType.IsNil ? "" : Token(type.BaseType))} pack {layout.PackingSize} size {layout.Size}\n");
        foreach (string i in type.GetInterfaceImplementations().Select(h => Token(_md.GetInterfaceImplementation(h).Interface)).Order(StringComparer.Ordinal)) text.Append($"  implements {i}\n");
        text.Append(Attributes(type.GetCustomAttributes()));
        var statics = new List<string>();
        foreach (FieldDefinitionHandle h in type.GetFields())
        {
            FieldDefinition field = _md.GetFieldDefinition(h);
            string value = field.GetDefaultValue().IsNil ? "" : " = " + Convert.ToHexString(_md.GetBlobBytes(_md.GetConstant(field.GetDefaultValue()).Value));
            string line = $"  field {field.Attributes} {field.DecodeSignature(_names, null)} {Name(field.Name)}{value} at {field.GetOffset()}\n{Attributes(field.GetCustomAttributes())}";
            if ((field.Attributes & System.Reflection.FieldAttributes.Static) != 0) statics.Add(line); else text.Append(line);
        }
        foreach (string s in statics.Order(StringComparer.Ordinal)) text.Append(s);
        return text.ToString();
    }

    private string Describe(MethodDefinition method)
    {
        var text = new StringBuilder($"{method.Attributes} {method.ImplAttributes}\n");
        text.Append(Attributes(method.GetCustomAttributes()));
        foreach (ParameterHandle h in method.GetParameters())
        {
            Parameter p = _md.GetParameter(h);
            text.Append($"  parameter {p.SequenceNumber} {_md.GetString(p.Name)} {p.Attributes}\n{Attributes(p.GetCustomAttributes())}");
        }
        if (method.RelativeVirtualAddress == 0) return text.ToString();
        MethodBodyBlock body = _pe.GetMethodBody(method.RelativeVirtualAddress);
        text.Append($"  init {body.LocalVariablesInitialized} stack {body.MaxStack}\n");
        if (!body.LocalSignature.IsNil)
            text.Append("  locals " + string.Join(", ", _md.GetStandaloneSignature(body.LocalSignature).DecodeLocalSignature(_names, null)) + "\n");
        foreach (ExceptionRegion r in body.ExceptionRegions)
            text.Append($"  {r.Kind} {r.TryOffset}+{r.TryLength} -> {r.HandlerOffset}+{r.HandlerLength} {(r.CatchType.IsNil ? "" : Token(r.CatchType))} {r.FilterOffset}\n");
        text.Append("  code\n");
        BlobReader il = body.GetILReader();
        while (il.RemainingBytes > 0)
        {
            byte first = il.ReadByte();
            OpCode op = first == 0xFE ? s_twoByte[il.ReadByte()] : s_oneByte[first];
            string operand = op.OperandType switch
            {
                OperandType.InlineNone => "",
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => il.ReadByte().ToString(),
                OperandType.InlineVar => il.ReadUInt16().ToString(),
                OperandType.InlineBrTarget or OperandType.InlineI or OperandType.ShortInlineR => il.ReadInt32().ToString(),
                OperandType.InlineI8 or OperandType.InlineR => il.ReadInt64().ToString(),
                OperandType.InlineString => "\"" + _md.GetUserString((UserStringHandle)MetadataTokens.Handle(il.ReadInt32())).Replace("\n", "\\n") + "\"",
                OperandType.InlineSwitch => string.Join(",", Enumerable.Range(0, il.ReadInt32()).Select(_ => il.ReadInt32()).ToArray()),
                _ => Token(MetadataTokens.EntityHandle(il.ReadInt32())),
            };
            text.Append($"    {op.Name} {operand}\n");
        }
        return text.ToString();
    }

    private string Attributes(CustomAttributeHandleCollection handles)
    {
        var lines = new List<string>();
        foreach (CustomAttributeHandle h in handles)
        {
            CustomAttribute a = _md.GetCustomAttribute(h);
            string name = Token(a.Constructor);
            // These name a generated type, number included; the type itself is compared.
            bool namesGenerated = name.Contains("StateMachineAttribute", StringComparison.Ordinal);
            lines.Add($"  [{name} {(namesGenerated || a.Value.IsNil ? "" : Convert.ToHexString(_md.GetBlobBytes(a.Value)))}]\n");
        }
        return string.Concat(lines.Order(StringComparer.Ordinal));
    }

    /// <summary>What a metadata token stands for, by name.</summary>
    private string Token(EntityHandle handle)
    {
        switch (handle.Kind)
        {
            case HandleKind.TypeDefinition: return _names.GetTypeFromDefinition(_md, (TypeDefinitionHandle)handle, 0);
            case HandleKind.TypeReference: return _names.GetTypeFromReference(_md, (TypeReferenceHandle)handle, 0);
            case HandleKind.TypeSpecification: return _md.GetTypeSpecification((TypeSpecificationHandle)handle).DecodeSignature(_names, null);
            case HandleKind.FieldDefinition:
                FieldDefinition f = _md.GetFieldDefinition((FieldDefinitionHandle)handle);
                return $"{f.DecodeSignature(_names, null)} {Token(f.GetDeclaringType())}::{Name(f.Name)}";
            case HandleKind.MethodDefinition:
                MethodDefinition m = _md.GetMethodDefinition((MethodDefinitionHandle)handle);
                return $"{Token(m.GetDeclaringType())}::{Name(m.Name)}{Signature(m.DecodeSignature(_names, null))}";
            case HandleKind.MemberReference:
                MemberReference r = _md.GetMemberReference((MemberReferenceHandle)handle);
                return r.GetKind() == MemberReferenceKind.Field
                    ? $"{r.DecodeFieldSignature(_names, null)} {Token(r.Parent)}::{Name(r.Name)}"
                    : $"{Token(r.Parent)}::{Name(r.Name)}{Signature(r.DecodeMethodSignature(_names, null))}";
            case HandleKind.MethodSpecification:
                MethodSpecification s = _md.GetMethodSpecification((MethodSpecificationHandle)handle);
                return $"{Token(s.Method)}<{string.Join(", ", s.DecodeSignature(_names, null))}>";
            case HandleKind.StandaloneSignature:
                return Signature(_md.GetStandaloneSignature((StandaloneSignatureHandle)handle).DecodeMethodSignature(_names, null));
            default: throw new NotSupportedException("Unexpected token kind " + handle.Kind);
        }
    }
}

/// <summary>Writes types in signatures as names.</summary>
internal sealed class Names : ISignatureTypeProvider<string, object?>
{
    public string GetTypeFromDefinition(MetadataReader r, TypeDefinitionHandle h, byte kind)
    {
        TypeDefinition t = r.GetTypeDefinition(h);
        string name = Build.Generated(r.GetString(t.Name));
        return !t.GetDeclaringType().IsNil ? GetTypeFromDefinition(r, t.GetDeclaringType(), 0) + "/" + name
            : t.Namespace.IsNil ? name : r.GetString(t.Namespace) + "." + name;
    }

    public string GetTypeFromReference(MetadataReader r, TypeReferenceHandle h, byte kind)
    {
        TypeReference t = r.GetTypeReference(h);
        string name = r.GetString(t.Name);
        return t.ResolutionScope.Kind == HandleKind.TypeReference ? GetTypeFromReference(r, (TypeReferenceHandle)t.ResolutionScope, 0) + "/" + name
            : t.Namespace.IsNil ? name : r.GetString(t.Namespace) + "." + name;
    }

    public string GetTypeFromSpecification(MetadataReader r, object? context, TypeSpecificationHandle h, byte kind) => r.GetTypeSpecification(h).DecodeSignature(this, context);
    public string GetPrimitiveType(PrimitiveTypeCode code) => code.ToString();
    public string GetArrayType(string element, ArrayShape shape) => $"{element}[rank {shape.Rank}]";
    public string GetSZArrayType(string element) => element + "[]";
    public string GetByReferenceType(string element) => element + "&";
    public string GetPointerType(string element) => element + "*";
    public string GetPinnedType(string element) => element + " pinned";
    public string GetFunctionPointerType(MethodSignature<string> s) => $"fnptr({string.Join(", ", s.ParameterTypes)}) : {s.ReturnType}";
    public string GetGenericInstantiation(string type, ImmutableArray<string> arguments) => $"{type}<{string.Join(", ", arguments)}>";
    public string GetGenericMethodParameter(object? context, int index) => "!!" + index;
    public string GetGenericTypeParameter(object? context, int index) => "!" + index;
    public string GetModifiedType(string modifier, string type, bool required) => $"{type} {(required ? "modreq" : "modopt")}({modifier})";
}
