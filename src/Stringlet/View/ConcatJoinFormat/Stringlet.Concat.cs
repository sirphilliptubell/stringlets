using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
#if NET8_0_OR_GREATER
using System.Runtime.InteropServices;
#endif

namespace Stringlets;

// Static members mirroring System.String's, so that `string.Join(...)` etc. still compile after replacing the
// `string` keyword with `Stringlet`. All of them produce a Stringlet over a new string, except where the result
// is exactly one of the inputs, which is returned without copying.
public readonly partial struct Stringlet
{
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
        // The exact type: "is" would walk up the base types of every other collection.
#if NET8_0_OR_GREATER
        if (values.GetType() == typeof(List<Stringlet>)) return ConcatViews(CollectionsMarshal.AsSpan((List<Stringlet>)values));
#else
        if (values.GetType() == typeof(List<Stringlet>)) return ConcatViews(((List<Stringlet>)values).ToArray());
#endif
        return ConcatViews(new List<Stringlet>(values).ToArray());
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
#if NET8_0_OR_GREATER
        ReadOnlySpan<char> first = str0.AsSpan(), second = str1.AsSpan();
        return new Stringlet(first.Length <= ConcatHelpers.Short && second.Length <= ConcatHelpers.Short ? ConcatHelpers.Two(first, second) : string.Concat(first, second));
#elif NETCOREAPP3_0_OR_GREATER
        return new Stringlet(string.Concat(str0.AsSpan(), str1.AsSpan()));
#else
#if STRINGLET_UNSAFE
        // .NET Framework: copy from the strings themselves (ADR 0004).
        if (!DictionaryHashing.RuntimeHashes) return new Stringlet(ConcatFramework(str0, str1));
#endif
        return new Stringlet(ConcatSpans(str0, str1));
#endif
    }

#if !NETCOREAPP3_0_OR_GREATER
    // Out of line, so Concat has no span locals: .NET Framework clears them on every call, whichever branch runs.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string ConcatSpans(in Stringlet str0, in Stringlet str1)
    {
        ReadOnlySpan<char> first = str0.AsSpan();
        ReadOnlySpan<char> second = str1.AsSpan();
        string result = StringFactory.AllocateForFill(first.Length + second.Length, out Span<char> dest);
        StringFactory.Copy(first, dest);
        StringFactory.Copy(second, dest.Slice(first.Length));
        return result;
    }
#endif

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
#if STRINGLET_UNSAFE
        if (!DictionaryHashing.RuntimeHashes) return new Stringlet(ConcatFramework(str0, str1, str2, default));
#endif
        return new Stringlet(ConcatSpans((int)total, str0, str1, str2));
#endif
    }

#if !NETCOREAPP3_0_OR_GREATER
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string ConcatSpans(int total, in Stringlet str0, in Stringlet str1, in Stringlet str2) =>
        StringFactory.Create(total, (str0, str1, str2), static (dest, s) =>
        {
            s.str0.AsSpan().CopyTo(dest);
            s.str1.AsSpan().CopyTo(dest.Slice(s.str0._length));
            s.str2.AsSpan().CopyTo(dest.Slice(s.str0._length + s.str1._length));
        });
#endif

    /// <summary>Concatenates four views.</summary>
    // A string argument converts to both Stringlet and ReadOnlySpan<char> (C# 14); bind it as System.String would.
    [OverloadResolutionPriority(1)]
    public static Stringlet Concat(Stringlet str0, Stringlet str1, Stringlet str2, Stringlet str3)
    {
        if (str0._length == 0) return Concat(str1, str2, str3);
        if (str1._length == 0) return Concat(str0, str2, str3);
        if (str2._length == 0) return Concat(str0, str1, str3);
        if (str3._length == 0) return Concat(str0, str1, str2);
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        if (!DictionaryHashing.RuntimeHashes) return new Stringlet(ConcatFramework(str0, str1, str2, str3));
#endif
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

    /// <summary>Concatenates two views into a new view.</summary>
    public static Stringlet operator +(Stringlet left, Stringlet right) => Concat(left, right);

    /// <summary>Concatenates a view and a string into a new view.</summary>
    public static Stringlet operator +(Stringlet left, string? right) => Concat(left, new Stringlet(right));

    /// <summary>Concatenates a string and a view into a new view.</summary>
    public static Stringlet operator +(string? left, Stringlet right) => Concat(new Stringlet(left), right);
}
