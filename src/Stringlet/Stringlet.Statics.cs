using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;

namespace Stringlets;

// Static members mirroring System.String's, so that `string.Join(...)` etc. still compile after replacing the
// `string` keyword with `Stringlet`. All of them produce a Stringlet over a new string, except where the result
// is exactly one of the inputs, which is returned without copying.
public readonly partial struct Stringlet
{
    #region Concat

    /// <summary>Returns the string representation of <paramref name="arg0"/>, or an empty view when it is null.</summary>
    public static Stringlet Concat(object? arg0) => arg0 switch
    {
        null => Empty,
        Stringlet s => s._value is null ? Empty : s,
        string str => new Stringlet(str),
        _ => new Stringlet(arg0.ToString() ?? string.Empty),
    };

    /// <summary>Concatenates the string representations of two objects.</summary>
    public static Stringlet Concat(object? arg0, object? arg1) => Concat(Concat(arg0), Concat(arg1));

    /// <summary>Concatenates the string representations of three objects.</summary>
    public static Stringlet Concat(object? arg0, object? arg1, object? arg2) => Concat(Concat(arg0), Concat(arg1), Concat(arg2));

    /// <summary>Concatenates the string representations of the elements of <paramref name="args"/>.</summary>
    public static Stringlet Concat(params object?[] args)
    {
        if (args is null) ThrowHelper.ThrowArgumentNull(nameof(args));
        return Concat((ReadOnlySpan<object?>)args);
    }

    /// <summary>Concatenates the string representations of the elements of <paramref name="args"/>.</summary>
    public static Stringlet Concat(params ReadOnlySpan<object?> args)
    {
        if (args.Length == 0) return Empty;
        if (args.Length == 1) return Concat(args[0]);
        Stringlet[] parts = new Stringlet[args.Length];
        for (int i = 0; i < args.Length; i++) parts[i] = Concat(args[i]);
        return ConcatViews(parts);
    }

    /// <summary>Concatenates the members of a collection.</summary>
    public static Stringlet Concat<T>(IEnumerable<T> values)
    {
        if (values is null) ThrowHelper.ThrowArgumentNull(nameof(values));
        if (values is IEnumerable<Stringlet> stringlets) return Concat(stringlets);
        if (values is IEnumerable<string?> strings) return Concat(strings);
        var parts = new List<Stringlet>();
        foreach (T value in values)
        {
            if (value is not null) parts.Add(Concat((object)value));
        }
        return ConcatViews(parts.ToArray());
    }

    /// <summary>Concatenates the members of a collection of views.</summary>
    public static Stringlet Concat(IEnumerable<Stringlet> values)
    {
        if (values is null) ThrowHelper.ThrowArgumentNull(nameof(values));
        if (values is Stringlet[] array) return ConcatViews(array);
        var parts = new List<Stringlet>(values);
        return ConcatViews(parts.ToArray());
    }

    /// <summary>Concatenates the members of a collection of strings.</summary>
    public static Stringlet Concat(IEnumerable<string?> values)
    {
        if (values is null) ThrowHelper.ThrowArgumentNull(nameof(values));
        return new Stringlet(string.Concat(values));
    }

    /// <summary>Concatenates two views. Returns one of them unchanged when the other is empty.</summary>
    // A string argument converts to both Stringlet and ReadOnlySpan<char> (C# 14); bind it as System.String would.
    [OverloadResolutionPriority(1)]
    public static Stringlet Concat(Stringlet str0, Stringlet str1)
    {
        if (str0._length == 0) return str1._value is null ? Empty : str1;
        if (str1._length == 0) return str0;
#if NETCOREAPP3_0_OR_GREATER
        return new Stringlet(string.Concat(str0.AsSpan(), str1.AsSpan()));
#else
#if STRINGLET_UNSAFE
        // .NET Framework: copy from the strings themselves (ADR 0004).
        if (!DictionaryHashing.RuntimeHashes) return new Stringlet(ConcatFramework(str0, str1));
#endif
        ReadOnlySpan<char> first = str0.AsSpan();
        ReadOnlySpan<char> second = str1.AsSpan();
        string result = StringFactory.AllocateForFill(first.Length + second.Length, out Span<char> dest);
        StringFactory.Copy(first, dest);
        StringFactory.Copy(second, dest.Slice(first.Length));
        return new Stringlet(result);
#endif
    }

    /// <summary>Concatenates three views.</summary>
    // A string argument converts to both Stringlet and ReadOnlySpan<char> (C# 14); bind it as System.String would.
    [OverloadResolutionPriority(1)]
    public static Stringlet Concat(Stringlet str0, Stringlet str1, Stringlet str2)
    {
        if (str0._length == 0) return Concat(str1, str2);
        if (str1._length == 0) return Concat(str0, str2);
        if (str2._length == 0) return Concat(str0, str1);
        long total = (long)str0._length + str1._length + str2._length;
        if (total > int.MaxValue) ThrowHelper.ThrowOutOfMemory();
#if NETCOREAPP3_0_OR_GREATER
        return new Stringlet(string.Concat(str0.AsSpan(), str1.AsSpan(), str2.AsSpan()));
#else
        string result = StringFactory.Create((int)total, (str0, str1, str2), static (dest, s) =>
        {
            s.str0.AsSpan().CopyTo(dest);
            s.str1.AsSpan().CopyTo(dest.Slice(s.str0._length));
            s.str2.AsSpan().CopyTo(dest.Slice(s.str0._length + s.str1._length));
        });
        return new Stringlet(result);
#endif
    }

    /// <summary>Concatenates four views.</summary>
    // A string argument converts to both Stringlet and ReadOnlySpan<char> (C# 14); bind it as System.String would.
    [OverloadResolutionPriority(1)]
    public static Stringlet Concat(Stringlet str0, Stringlet str1, Stringlet str2, Stringlet str3)
    {
        if (str0._length == 0) return Concat(str1, str2, str3);
        if (str1._length == 0) return Concat(str0, str2, str3);
        if (str2._length == 0) return Concat(str0, str1, str3);
        if (str3._length == 0) return Concat(str0, str1, str2);
        return ConcatViews(new[] { str0, str1, str2, str3 });
    }

    /// <summary>Concatenates two spans into a new view.</summary>
    public static Stringlet Concat(ReadOnlySpan<char> str0, ReadOnlySpan<char> str1) =>
        new(ConcatSpans(str0, str1, default, default));

    /// <summary>Concatenates three spans into a new view.</summary>
    public static Stringlet Concat(ReadOnlySpan<char> str0, ReadOnlySpan<char> str1, ReadOnlySpan<char> str2) =>
        new(ConcatSpans(str0, str1, str2, default));

    /// <summary>Concatenates four spans into a new view.</summary>
    public static Stringlet Concat(ReadOnlySpan<char> str0, ReadOnlySpan<char> str1, ReadOnlySpan<char> str2, ReadOnlySpan<char> str3) =>
        new(ConcatSpans(str0, str1, str2, str3));

    private static string ConcatSpans(ReadOnlySpan<char> a, ReadOnlySpan<char> b, ReadOnlySpan<char> c, ReadOnlySpan<char> d)
    {
        long total = (long)a.Length + b.Length + c.Length + d.Length;
        if (total > int.MaxValue) ThrowHelper.ThrowOutOfMemory();
        if (total == 0) return string.Empty;
#if NETCOREAPP3_0_OR_GREATER
        return string.Concat(a, b, c, d);
#else
        string result = StringFactory.AllocateForFill((int)total, out Span<char> dest);
        a.CopyTo(dest);
        b.CopyTo(dest.Slice(a.Length));
        c.CopyTo(dest.Slice(a.Length + b.Length));
        d.CopyTo(dest.Slice(a.Length + b.Length + c.Length));
        return result;
#endif
    }

    /// <summary>Concatenates the elements of an array of views.</summary>
    public static Stringlet Concat(params Stringlet[] values)
    {
        if (values is null) ThrowHelper.ThrowArgumentNull(nameof(values));
        return ConcatViews(values);
    }

    /// <summary>Concatenates the elements of a span of views.</summary>
    public static Stringlet Concat(params ReadOnlySpan<Stringlet> values) => ConcatViews(values);

    /// <summary>Concatenates the elements of an array of strings.</summary>
    public static Stringlet Concat(params string?[] values)
    {
        if (values is null) ThrowHelper.ThrowArgumentNull(nameof(values));
        return new Stringlet(string.Concat(values));
    }

    private static Stringlet ConcatViews(ReadOnlySpan<Stringlet> values)
    {
        long total = 0;
        int nonEmpty = 0;
        int lastNonEmpty = -1;
        for (int i = 0; i < values.Length; i++)
        {
            int len = values[i]._length;
            if (len != 0)
            {
                total += len;
                nonEmpty++;
                lastNonEmpty = i;
            }
        }
        if (total > int.MaxValue) ThrowHelper.ThrowOutOfMemory();
        if (nonEmpty == 0) return Empty;
        if (nonEmpty == 1) return values[lastNonEmpty];

        string result = StringFactory.AllocateForFill((int)total, out Span<char> dest);
        int pos = 0;
        foreach (Stringlet value in values)
        {
            value.AsSpan().CopyTo(dest.Slice(pos));
            pos += value._length;
        }
        return new Stringlet(result);
    }

    #endregion

    #region Join

    /// <summary>Concatenates the views in <paramref name="value"/>, separated by <paramref name="separator"/>.</summary>
    public static Stringlet Join(char separator, params Stringlet[] value)
    {
        if (value is null) ThrowHelper.ThrowArgumentNull(nameof(value));
        ReadOnlySpan<char> sep = stackalloc char[1] { separator };
        return JoinCore(sep, value);
    }

    /// <summary>Concatenates the views in <paramref name="value"/>, separated by <paramref name="separator"/>.</summary>
    public static Stringlet Join(char separator, params ReadOnlySpan<Stringlet> value)
    {
        ReadOnlySpan<char> sep = stackalloc char[1] { separator };
        return JoinCore(sep, value);
    }

    /// <summary>Concatenates the views in <paramref name="value"/>, separated by <paramref name="separator"/>.</summary>
    public static Stringlet Join(Stringlet separator, params Stringlet[] value)
    {
        if (value is null) ThrowHelper.ThrowArgumentNull(nameof(value));
        return JoinCore(separator.AsSpan(), value);
    }

    /// <summary>Concatenates the views in <paramref name="value"/>, separated by <paramref name="separator"/>.</summary>
    public static Stringlet Join(Stringlet separator, params ReadOnlySpan<Stringlet> value) => JoinCore(separator.AsSpan(), value);

    /// <summary>Concatenates <paramref name="count"/> views from <paramref name="value"/> starting at <paramref name="startIndex"/>, separated by <paramref name="separator"/>.</summary>
    public static Stringlet Join(char separator, Stringlet[] value, int startIndex, int count)
    {
        ReadOnlySpan<char> sep = stackalloc char[1] { separator };
        return JoinCore(sep, value, startIndex, count);
    }

    /// <summary>Concatenates <paramref name="count"/> views from <paramref name="value"/> starting at <paramref name="startIndex"/>, separated by <paramref name="separator"/>.</summary>
    public static Stringlet Join(Stringlet separator, Stringlet[] value, int startIndex, int count) =>
        JoinCore(separator.AsSpan(), value, startIndex, count);

    /// <summary>Concatenates the strings in <paramref name="value"/>, separated by <paramref name="separator"/>.</summary>
    public static Stringlet Join(Stringlet separator, params string?[] value)
    {
        if (value is null) ThrowHelper.ThrowArgumentNull(nameof(value));
        return new Stringlet(string.Join(separator.ToString(), value));
    }

    /// <summary>Concatenates the strings in <paramref name="value"/>, separated by <paramref name="separator"/>.</summary>
    public static Stringlet Join(char separator, params string?[] value)
    {
        if (value is null) ThrowHelper.ThrowArgumentNull(nameof(value));
        return new Stringlet(string.Join(separator.ToString(), value));
    }

    /// <summary>Concatenates the views in <paramref name="values"/>, separated by <paramref name="separator"/>.</summary>
    public static Stringlet Join(Stringlet separator, IEnumerable<Stringlet> values)
    {
        if (values is null) ThrowHelper.ThrowArgumentNull(nameof(values));
        if (values is Stringlet[] array) return JoinCore(separator.AsSpan(), array);
        if (values is List<Stringlet> list) return JoinCore(separator.AsSpan(), list.ToArray());
        return JoinCore(separator.AsSpan(), new List<Stringlet>(values).ToArray());
    }

    /// <summary>Concatenates the strings in <paramref name="values"/>, separated by <paramref name="separator"/>.</summary>
    public static Stringlet Join(Stringlet separator, IEnumerable<string?> values)
    {
        if (values is null) ThrowHelper.ThrowArgumentNull(nameof(values));
        return new Stringlet(string.Join(separator.ToString(), values));
    }

    /// <summary>Concatenates the string representations of <paramref name="values"/>, separated by <paramref name="separator"/>.</summary>
    public static Stringlet Join(char separator, params object?[] values)
    {
        if (values is null) ThrowHelper.ThrowArgumentNull(nameof(values));
        ReadOnlySpan<char> sep = stackalloc char[1] { separator };
        return JoinObjects(sep, values);
    }

    /// <summary>Concatenates the string representations of <paramref name="values"/>, separated by <paramref name="separator"/>.</summary>
    public static Stringlet Join(char separator, params ReadOnlySpan<object?> values)
    {
        ReadOnlySpan<char> sep = stackalloc char[1] { separator };
        return JoinObjects(sep, values);
    }

    /// <summary>Concatenates the string representations of <paramref name="values"/>, separated by <paramref name="separator"/>.</summary>
    public static Stringlet Join(Stringlet separator, params object?[] values)
    {
        if (values is null) ThrowHelper.ThrowArgumentNull(nameof(values));
        return JoinObjects(separator.AsSpan(), values);
    }

    /// <summary>Concatenates the string representations of <paramref name="values"/>, separated by <paramref name="separator"/>.</summary>
    public static Stringlet Join(Stringlet separator, params ReadOnlySpan<object?> values) => JoinObjects(separator.AsSpan(), values);

    /// <summary>Concatenates the members of a collection, separated by <paramref name="separator"/>.</summary>
    public static Stringlet Join<T>(char separator, IEnumerable<T> values)
    {
        ReadOnlySpan<char> sep = stackalloc char[1] { separator };
        return JoinEnumerable(sep, values);
    }

    /// <summary>Concatenates the members of a collection, separated by <paramref name="separator"/>.</summary>
    public static Stringlet Join<T>(Stringlet separator, IEnumerable<T> values) => JoinEnumerable(separator.AsSpan(), values);

    private static Stringlet JoinCore(ReadOnlySpan<char> separator, Stringlet[] value, int startIndex, int count)
    {
        if (value is null) ThrowHelper.ThrowArgumentNull(nameof(value));
        if (startIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        if (count < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(count));
        if (startIndex > value.Length - count) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        return JoinCore(separator, new ReadOnlySpan<Stringlet>(value, startIndex, count));
    }

    private static Stringlet JoinCore(ReadOnlySpan<char> separator, ReadOnlySpan<Stringlet> values)
    {
        if (values.Length <= 1)
        {
            return values.IsEmpty || values[0]._value is null ? Empty : values[0];
        }

        long total = (long)(values.Length - 1) * separator.Length;
        for (int i = 0; i < values.Length; i++) total += values[i]._length;
        if (total > int.MaxValue) ThrowHelper.ThrowOutOfMemory();
        if (total == 0) return Empty;

#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        // .NET Framework has no fast span copy: copy from the strings themselves (ADR 0004).
        if (!DictionaryHashing.RuntimeHashes) return new Stringlet(JoinFramework(separator, values, (int)total));
#endif
        string result = StringFactory.AllocateForFill((int)total, out Span<char> dest);
        ReadOnlySpan<char> first = values[0].AsSpan();
        first.CopyTo(dest);
        int pos = first.Length;
        for (int i = 1; i < values.Length; i++)
        {
            // The usual separators are one or two characters (", "): write those directly.
            if (separator.Length == 2)
            {
                dest[pos] = separator[0];
                dest[pos + 1] = separator[1];
            }
            else if (separator.Length == 1)
            {
                dest[pos] = separator[0];
            }
            else
            {
                separator.CopyTo(dest.Slice(pos));
            }
            pos += separator.Length;
            ReadOnlySpan<char> part = values[i].AsSpan();
            part.CopyTo(dest.Slice(pos));
            pos += part.Length;
        }
        return new Stringlet(result);
    }

#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
    /// <summary>
    /// <see cref="JoinCore(ReadOnlySpan{char}, ReadOnlySpan{Stringlet})"/>'s result on .NET Framework, copied with
    /// <c>Buffer.MemoryCopy</c> from each part's string. Each view is copied to a local and its range checked
    /// against that local's string, and every copy is bounded by the room left in the result, so a torn view throws.
    /// </summary>
    private static unsafe string JoinFramework(ReadOnlySpan<char> separator, ReadOnlySpan<Stringlet> values, int total)
    {
        string result = new('\0', total);
        fixed (char* destination = result)
        fixed (char* sep = separator)
        {
            int pos = 0;
            for (int i = 0; i < values.Length; i++)
            {
                if (i != 0)
                {
                    Buffer.MemoryCopy(sep, destination + pos, (long)(total - pos) * sizeof(char), (long)separator.Length * sizeof(char));
                    pos += separator.Length;
                }
                Stringlet part = values[i];
                string? text = part._value;
                int start = part._start, length = part._length;
                if (length == 0) continue;
                if (text is null || (uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start)) ThrowHelper.ThrowArgumentOutOfRange(nameof(values));
                fixed (char* source = text)
                {
                    Buffer.MemoryCopy(source + start, destination + pos, (long)(total - pos) * sizeof(char), (long)length * sizeof(char));
                }
                pos += length;
            }
        }
        return result;
    }

    /// <summary>
    /// The two-view <see cref="Concat(Stringlet, Stringlet)"/> on .NET Framework, copied as in <see cref="JoinFramework"/>:
    /// each view is a local whose range is checked against its own string, so a torn view throws.
    /// </summary>
    private static unsafe string ConcatFramework(Stringlet str0, Stringlet str1)
    {
        string? text0 = str0._value, text1 = str1._value;
        int start0 = str0._start, length0 = str0._length, start1 = str1._start, length1 = str1._length;
        if (text0 is null || (uint)start0 > (uint)text0.Length || (uint)length0 > (uint)(text0.Length - start0)) ThrowHelper.ThrowArgumentOutOfRange(nameof(str0));
        if (text1 is null || (uint)start1 > (uint)text1.Length || (uint)length1 > (uint)(text1.Length - start1)) ThrowHelper.ThrowArgumentOutOfRange(nameof(str1));
        long total = (long)length0 + length1;
        if (total > int.MaxValue) ThrowHelper.ThrowOutOfMemory();
        string result = new('\0', (int)total);
        fixed (char* destination = result)
        fixed (char* source0 = text0)
        fixed (char* source1 = text1)
        {
            Buffer.MemoryCopy(source0 + start0, destination, total * sizeof(char), (long)length0 * sizeof(char));
            Buffer.MemoryCopy(source1 + start1, destination + length0, (total - length0) * sizeof(char), (long)length1 * sizeof(char));
        }
        return result;
    }
#endif

    private static Stringlet JoinObjects(ReadOnlySpan<char> separator, ReadOnlySpan<object?> values)
    {
        if (values.Length == 0) return Empty;
        Stringlet[] parts = new Stringlet[values.Length];
        for (int i = 0; i < values.Length; i++) parts[i] = values[i] is null ? Empty : Concat(values[i]);
        return JoinCore(separator, parts);
    }

    private static Stringlet JoinEnumerable<T>(ReadOnlySpan<char> separator, IEnumerable<T> values)
    {
        if (values is null) ThrowHelper.ThrowArgumentNull(nameof(values));
        var parts = new List<Stringlet>();
        foreach (T value in values)
        {
            parts.Add(value is null ? Empty : Concat((object)value));
        }
        return JoinCore(separator, parts.ToArray());
    }

    #endregion

    #region Format

    /// <summary>Formats like <see cref="string.Format(string, object)"/>.</summary>
    public static Stringlet Format(Stringlet format, object? arg0) => new(string.Format(FormatString(format), Arg(arg0)));

    /// <summary>Formats like <see cref="string.Format(string, object, object)"/>.</summary>
    public static Stringlet Format(Stringlet format, object? arg0, object? arg1) => new(string.Format(FormatString(format), Arg(arg0), Arg(arg1)));

    /// <summary>Formats like <see cref="string.Format(string, object, object, object)"/>.</summary>
    public static Stringlet Format(Stringlet format, object? arg0, object? arg1, object? arg2) => new(string.Format(FormatString(format), Arg(arg0), Arg(arg1), Arg(arg2)));

    /// <summary>Formats like <see cref="string.Format(string, object[])"/>.</summary>
    public static Stringlet Format(Stringlet format, params object?[] args)
    {
        if (args is null) throw new ArgumentNullException(format.IsNull ? nameof(format) : nameof(args));
        return new(string.Format(FormatString(format), Args(args)));
    }

    /// <summary>Formats like <c>string.Format(string, ReadOnlySpan&lt;object?&gt;)</c>.</summary>
    public static Stringlet Format(Stringlet format, params ReadOnlySpan<object?> args) => new(string.Format(FormatString(format), Args(args)));

    /// <summary>Formats like <see cref="string.Format(IFormatProvider, string, object)"/>.</summary>
    public static Stringlet Format(IFormatProvider? provider, Stringlet format, object? arg0) => new(string.Format(provider, FormatString(format), Arg(arg0)));

    /// <summary>Formats like <see cref="string.Format(IFormatProvider, string, object, object)"/>.</summary>
    public static Stringlet Format(IFormatProvider? provider, Stringlet format, object? arg0, object? arg1) => new(string.Format(provider, FormatString(format), Arg(arg0), Arg(arg1)));

    /// <summary>Formats like <see cref="string.Format(IFormatProvider, string, object, object, object)"/>.</summary>
    public static Stringlet Format(IFormatProvider? provider, Stringlet format, object? arg0, object? arg1, object? arg2) => new(string.Format(provider, FormatString(format), Arg(arg0), Arg(arg1), Arg(arg2)));

    /// <summary>Formats like <see cref="string.Format(IFormatProvider, string, object[])"/>.</summary>
    public static Stringlet Format(IFormatProvider? provider, Stringlet format, params object?[] args)
    {
        if (args is null) throw new ArgumentNullException(format.IsNull ? nameof(format) : nameof(args));
        return new(string.Format(provider, FormatString(format), Args(args)));
    }

    /// <summary>Formats like <c>string.Format(IFormatProvider, string, ReadOnlySpan&lt;object?&gt;)</c>.</summary>
    public static Stringlet Format(IFormatProvider? provider, Stringlet format, params ReadOnlySpan<object?> args) => new(string.Format(provider, FormatString(format), Args(args)));

#if NET8_0_OR_GREATER
    /// <summary>Formats like <see cref="string.Format{TArg0}(IFormatProvider, CompositeFormat, TArg0)"/>.</summary>
    public static Stringlet Format<TArg0>(IFormatProvider? provider, CompositeFormat format, TArg0 arg0) => new(string.Format(provider, format, arg0));

    /// <summary>Formats like <see cref="string.Format{TArg0, TArg1}(IFormatProvider, CompositeFormat, TArg0, TArg1)"/>.</summary>
    public static Stringlet Format<TArg0, TArg1>(IFormatProvider? provider, CompositeFormat format, TArg0 arg0, TArg1 arg1) => new(string.Format(provider, format, arg0, arg1));

    /// <summary>Formats like <see cref="string.Format{TArg0, TArg1, TArg2}(IFormatProvider, CompositeFormat, TArg0, TArg1, TArg2)"/>.</summary>
    public static Stringlet Format<TArg0, TArg1, TArg2>(IFormatProvider? provider, CompositeFormat format, TArg0 arg0, TArg1 arg1, TArg2 arg2) => new(string.Format(provider, format, arg0, arg1, arg2));

    /// <summary>Formats like <see cref="string.Format(IFormatProvider, CompositeFormat, object[])"/>.</summary>
    public static Stringlet Format(IFormatProvider? provider, CompositeFormat format, params object?[] args) => new(string.Format(provider, format, args));

    /// <summary>Formats like <c>string.Format(IFormatProvider, CompositeFormat, ReadOnlySpan&lt;object?&gt;)</c>.</summary>
    public static Stringlet Format(IFormatProvider? provider, CompositeFormat format, params ReadOnlySpan<object?> args) =>
#if NET9_0_OR_GREATER
        new(string.Format(provider, format, args));
#else
        new(string.Format(provider, format, args.ToArray()));
#endif
#endif

    private static string FormatString(Stringlet format)
    {
        if (format._value is null) ThrowHelper.ThrowArgumentNull(nameof(format));
        return format.ToString();
    }

    // Stringlet arguments format through ISpanFormattable (net6+) or ToString(), both of which give the view's characters.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static object? Arg(object? arg) => arg;

    private static object?[] Args(object?[] args) => args;

#if NET9_0_OR_GREATER
    private static ReadOnlySpan<object?> Args(ReadOnlySpan<object?> args) => args;
#else
    private static object?[] Args(ReadOnlySpan<object?> args) => args.ToArray();
#endif

    #endregion

    #region Create

#if NET6_0_OR_GREATER
    /// <summary>Creates a new view of <paramref name="length"/> characters, filled by <paramref name="action"/>, like <see cref="string.Create{TState}(int, TState, System.Buffers.SpanAction{char, TState})"/>.</summary>
    public static Stringlet Create<TState>(int length, TState state, System.Buffers.SpanAction<char, TState> action)
#if NET9_0_OR_GREATER
        where TState : allows ref struct
#endif
        => new(string.Create(length, state, action));

    /// <summary>Creates a new view from an interpolated string formatted with <paramref name="provider"/>.</summary>
    public static Stringlet Create(IFormatProvider? provider, [InterpolatedStringHandlerArgument(nameof(provider))] ref DefaultInterpolatedStringHandler handler) =>
        new(string.Create(provider, ref handler));

    /// <summary>Creates a new view from an interpolated string formatted with <paramref name="provider"/>, using <paramref name="initialBuffer"/> as scratch space.</summary>
    public static Stringlet Create(IFormatProvider? provider, Span<char> initialBuffer, [InterpolatedStringHandlerArgument(nameof(provider), nameof(initialBuffer))] ref DefaultInterpolatedStringHandler handler) =>
        new(string.Create(provider, initialBuffer, ref handler));
#endif

    #endregion
}
