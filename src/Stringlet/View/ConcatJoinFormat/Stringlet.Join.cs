using System;
using System.Collections.Generic;
#if NET8_0_OR_GREATER
using System.Runtime.InteropServices;
#endif

namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary>Concatenates the views in <paramref name="value"/>, separated by <paramref name="separator"/>.</summary>
    public static Stringlet Join(char separator, params Stringlet[] value)
    {
        if (value is null) ThrowHelper.ThrowArgumentNull(nameof(value));
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        return JoinArray(separator, value);
#else
        ReadOnlySpan<char> sep = stackalloc char[1] { separator };
        return JoinCore(sep, value);
#endif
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
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        return JoinArray(separator, value);
#else
        return JoinCore(separator.AsSpan(), value);
#endif
    }

    /// <summary>Concatenates the views in <paramref name="value"/>, separated by <paramref name="separator"/>.</summary>
    public static Stringlet Join(Stringlet separator, params ReadOnlySpan<Stringlet> value) => JoinCore(separator.AsSpan(), value);

    /// <summary>Concatenates <paramref name="count"/> views from <paramref name="value"/> starting at <paramref name="startIndex"/>, separated by <paramref name="separator"/>.</summary>
    public static Stringlet Join(char separator, Stringlet[] value, int startIndex, int count)
    {
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        return RangeJoin.JoinRange(separator, value, startIndex, count);
#else
        ReadOnlySpan<char> sep = stackalloc char[1] { separator };
        return JoinCore(sep, value, startIndex, count);
#endif
    }

    /// <summary>Concatenates <paramref name="count"/> views from <paramref name="value"/> starting at <paramref name="startIndex"/>, separated by <paramref name="separator"/>.</summary>
    public static Stringlet Join(Stringlet separator, Stringlet[] value, int startIndex, int count)
    {
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        return RangeJoin.JoinRange(separator, value, startIndex, count);
#else
        return JoinCore(separator.AsSpan(), value, startIndex, count);
#endif
    }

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
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        if (values is Stringlet[] array) return JoinArray(separator, array);
        if (values is List<Stringlet> list) return JoinArray(separator, list.ToArray());
        return JoinArray(separator, new List<Stringlet>(values).ToArray());
#else
        if (values is Stringlet[] array) return JoinCore(separator.AsSpan(), array);
#if NET8_0_OR_GREATER
        if (values is List<Stringlet> list) return JoinCore(separator.AsSpan(), CollectionsMarshal.AsSpan(list));
#else
        if (values is List<Stringlet> list) return JoinCore(separator.AsSpan(), list.ToArray());
#endif
        return JoinCore(separator.AsSpan(), new List<Stringlet>(values).ToArray());
#endif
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
}
