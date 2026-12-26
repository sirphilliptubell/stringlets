using System;
using System.Globalization;
#if NETCOREAPP3_0_OR_GREATER
using System.Text;
#endif

namespace Stringlets;

// Replace: returns this view when nothing changes, and allocates once when something does.
public readonly partial struct Stringlet
{
    /// <summary>Replaces every <paramref name="oldChar"/> with <paramref name="newChar"/>. Returns this view when nothing changes.</summary>
    public Stringlet Replace(char oldChar, char newChar)
    {
        if (oldChar == newChar) return this;
        int firstIndex = IndexOf(oldChar);
#if NET10_0_OR_GREATER
        // Building the result is a method of its own, so the common no-match return stays cheap. (On .NET 8 the
        // split made replacing at 32 and 256 characters slower, so there it stays one method.)
        return firstIndex < 0 ? this : ReplaceFrom(firstIndex, oldChar, newChar);
#elif NET8_0_OR_GREATER
        return firstIndex < 0 ? this : new Stringlet(ReplaceFrom(_value!, _start, _length, firstIndex, oldChar, newChar));
#else
        if (firstIndex < 0) return this;

#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        if (!DictionaryHashing.RuntimeHashes) return new Stringlet(ReplacePinned(_value!, _start, _length, oldChar, newChar));
#endif
        string result = StringFactory.Create(_length, (self: this, firstIndex, oldChar, newChar), static (dest, s) =>
        {
            ReadOnlySpan<char> src = s.self.AsSpan();
            src.Slice(0, s.firstIndex).CopyTo(dest);
            for (int i = s.firstIndex; i < src.Length; i++)
            {
                char c = src[i];
                dest[i] = c == s.oldChar ? s.newChar : c;
            }
        });
        return new Stringlet(result);
#endif
    }

#if NET8_0_OR_GREATER && !NET10_0_OR_GREATER
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static string ReplaceFrom(string text, int start, int length, int firstIndex, char oldChar, char newChar) =>
        string.Create(length, (text, start, firstIndex, oldChar, newChar), static (dest, s) =>
        {
            ReadOnlySpan<char> src = s.text.AsSpan(s.start, dest.Length);
            // One pass over everything beats a copy and a second pass, unless there is much to copy.
            int first = s.firstIndex <= ShortReplacePrefix ? 0 : s.firstIndex;
            if (first != 0) src.Slice(0, first).CopyTo(dest);
            src.Slice(first).Replace(dest.Slice(first), s.oldChar, s.newChar);
        });
#endif
#if NET8_0_OR_GREATER
    /// <summary>Up to this many characters before the first match, <c>Replace(char, char)</c> replaces in one pass.</summary>
    private const int ShortReplacePrefix = 64;
#endif

#if NETCOREAPP3_0_OR_GREATER
    /// <summary>Returns a view in which every occurrence of <paramref name="oldRune"/> is replaced by <paramref name="newRune"/> (ordinal).</summary>
    public Stringlet Replace(Rune oldRune, Rune newRune) =>
        oldRune.IsBmp && newRune.IsBmp
            ? Replace((char)oldRune.Value, (char)newRune.Value)
            : Replace(new Stringlet(oldRune.ToString()), new Stringlet(newRune.ToString()));
#endif

    /// <summary>Replaces every occurrence of <paramref name="oldValue"/> (ordinal) with <paramref name="newValue"/>. Returns this view when nothing matches.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="oldValue"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="oldValue"/> is empty.</exception>
#if STRINGLET_UNSAFE && NET5_0_OR_GREATER
    [System.Runtime.CompilerServices.SkipLocalsInit]
#endif
    public Stringlet Replace(Stringlet oldValue, Stringlet newValue)
    {
        if (oldValue._value is null) ThrowHelper.ThrowArgumentNull(nameof(oldValue));
        if (oldValue._length == 0) ThrowHelper.ThrowArgument("The value cannot be an empty string.", nameof(oldValue));

        if (oldValue._length == 1 && newValue._length == 1)
        {
            return Replace(oldValue[0], newValue[0]);
        }

#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        // The netstandard2.0 build uses this on every runtime.
        return ReplaceStringFramework(oldValue, newValue);
#else
        ReadOnlySpan<char> src = AsSpan();
        ReadOnlySpan<char> old = oldValue.AsSpan();
        if (old.Length == 1)
        {
            if (src.IndexOf(old[0]) < 0) return this;
#if NET8_0_OR_GREATER
            if (src.Length <= ShortReplaceChar && newValue._length <= ShortReplacement) return ReplaceCharShort(src, old[0], newValue.AsSpan());
#endif
            return ReplaceChar(src, old[0], old[0], newValue);
        }
        int first = src.IndexOf(old);
        if (first < 0) return this;
        return ReplaceAt(src, first, old, newValue, StringComparison.Ordinal);
#endif
    }

    /// <summary>
    /// Replaces every <paramref name="oldChar"/> and every <paramref name="otherCase"/> (the same character when matching
    /// ordinally) with <paramref name="newValue"/>: all positions in one vectorized pass, as <c>Split</c> finds them,
    /// instead of one search call per match.
    /// </summary>
#if STRINGLET_UNSAFE && NET5_0_OR_GREATER
    // Its stack buffer is only read where it was written (ADR 0004). On the method, not the struct: on the struct it
    // made small members such as RemovePrefix about 3 ns slower on .NET 8 (see CLAUDE.md).
    [System.Runtime.CompilerServices.SkipLocalsInit]
#endif
    private Stringlet ReplaceChar(ReadOnlySpan<char> src, char oldChar, char otherCase, Stringlet newValue)
    {
        var positions = new SplitArray.PositionBuffer(stackalloc int[Math.Min(src.Length, 128)]);
        try
        {
#if NET8_0_OR_GREATER
            if (otherCase != oldChar) SplitArray.CollectEitherChar(src, oldChar, otherCase, ref positions);
            else
#endif
            SplitArray.CollectChar(src, oldChar, ref positions);
            if (positions.Count == 0) return this;
            long newLength = _length + (long)(newValue._length - 1) * positions.Count;
            if (newLength > int.MaxValue) ThrowHelper.ThrowOutOfMemory();
            return new Stringlet(BuildReplacement(src, 1, newValue.AsSpan(), positions.AsSpan(), (int)newLength));
        }
        finally
        {
            positions.Dispose();
        }
    }

    /// <summary>
    /// Replaces every match of <paramref name="old"/> from <paramref name="first"/> on, for comparisons whose matches
    /// always have <paramref name="old"/>'s length (ordinal, ordinal ignore-case).
    /// </summary>
#if STRINGLET_UNSAFE && NET5_0_OR_GREATER
    // Its stack buffer is only read where it was written (ADR 0004). On the method, not the struct: on the struct it
    // made small members such as RemovePrefix about 3 ns slower on .NET 8 (see CLAUDE.md).
    [System.Runtime.CompilerServices.SkipLocalsInit]
#endif
    private Stringlet ReplaceAt(ReadOnlySpan<char> src, int first, ReadOnlySpan<char> old, Stringlet newValue, StringComparison comparison)
    {
        var indices = new IntBuffer(stackalloc int[16]);
        try
        {
            int i = first;
            while (true)
            {
                indices.Add(i);
                i += old.Length;
                int next = comparison == StringComparison.Ordinal ? src.Slice(i).IndexOf(old) : src.Slice(i).IndexOf(old, comparison);
                if (next < 0) break;
                i += next;
            }

            long newLength = _length + (long)(newValue._length - old.Length) * indices.Count;
            if (newLength > int.MaxValue) ThrowHelper.ThrowOutOfMemory();
            return new Stringlet(BuildReplacement(src, old.Length, newValue.AsSpan(), indices.AsSpan(), (int)newLength));
        }
        finally
        {
            indices.Dispose();
        }
    }

    private static string BuildReplacement(ReadOnlySpan<char> src, int oldLength, ReadOnlySpan<char> newValue, ReadOnlySpan<int> indices, int newLength)
    {
        if (newLength == 0) return string.Empty;
        // Write straight into the result (change perf-parity-round-1): no scratch buffer and no second copy.
        string result = StringFactory.AllocateForFill(newLength, out Span<char> dest);
        int srcIdx = 0;
        int dstIdx = 0;
        foreach (int idx in indices)
        {
            int count = idx - srcIdx;
            StringFactory.Copy(src.Slice(srcIdx, count), dest.Slice(dstIdx));
            dstIdx += count;
            // Short new values (", ", "_") are written directly, not through a CopyTo call per match.
            if (newValue.Length == 2)
            {
                dest[dstIdx] = newValue[0];
                dest[dstIdx + 1] = newValue[1];
            }
            else if (newValue.Length == 1)
            {
                dest[dstIdx] = newValue[0];
            }
            else
            {
                StringFactory.Copy(newValue, dest.Slice(dstIdx));
            }
            dstIdx += newValue.Length;
            srcIdx = idx + oldLength;
        }
        StringFactory.Copy(src.Slice(srcIdx), dest.Slice(dstIdx));
        return result;
    }

    /// <summary>Replaces every occurrence of <paramref name="oldValue"/> with <paramref name="newValue"/> using <paramref name="comparisonType"/>. Returns this view when nothing matches.</summary>
    public Stringlet Replace(Stringlet oldValue, Stringlet newValue, StringComparison comparisonType) => comparisonType switch
    {
        StringComparison.CurrentCulture or StringComparison.CurrentCultureIgnoreCase =>
            ReplaceCore(oldValue, newValue, CultureInfo.CurrentCulture.CompareInfo, comparisonType == StringComparison.CurrentCultureIgnoreCase ? CompareOptions.IgnoreCase : CompareOptions.None),
        StringComparison.InvariantCulture or StringComparison.InvariantCultureIgnoreCase =>
            ReplaceCore(oldValue, newValue, CultureInfo.InvariantCulture.CompareInfo, comparisonType == StringComparison.InvariantCultureIgnoreCase ? CompareOptions.IgnoreCase : CompareOptions.None),
        StringComparison.Ordinal => Replace(oldValue, newValue),
        StringComparison.OrdinalIgnoreCase => ReplaceCore(oldValue, newValue, CultureInfo.InvariantCulture.CompareInfo, CompareOptions.OrdinalIgnoreCase),
        _ => throw new ArgumentException("The string comparison type passed in is currently not supported.", nameof(comparisonType)),
    };

    /// <summary>Replaces every occurrence of <paramref name="oldValue"/> with <paramref name="newValue"/> using the given culture and case rules. Returns this view when nothing matches.</summary>
    public Stringlet Replace(Stringlet oldValue, Stringlet newValue, bool ignoreCase, CultureInfo? culture) =>
        ReplaceCore(oldValue, newValue, (culture ?? CultureInfo.CurrentCulture).CompareInfo, ignoreCase ? CompareOptions.IgnoreCase : CompareOptions.None);

    private Stringlet ReplaceCore(Stringlet oldValue, Stringlet newValue, CompareInfo ci, CompareOptions options)
    {
        if (oldValue._value is null) ThrowHelper.ThrowArgumentNull(nameof(oldValue));
        if (oldValue._length == 0) ThrowHelper.ThrowArgument("The value cannot be an empty string.", nameof(oldValue));

#if NET6_0_OR_GREATER
        ReadOnlySpan<char> searchSpace = AsSpan();
        ReadOnlySpan<char> old = oldValue.AsSpan();
        if (options == CompareOptions.OrdinalIgnoreCase)
        {
#if NET8_0_OR_GREATER
            // Ignoring case, an ASCII character equals exactly its two ASCII forms.
            if (old.Length == 1 && old[0] < 0x80)
            {
                char c = old[0];
                char other = (uint)((c | 0x20) - 'a') <= 'z' - 'a' ? (char)(c ^ 0x20) : c;
                return searchSpace.IndexOfAny(c, other) < 0 ? this : ReplaceChar(searchSpace, c, other, newValue);
            }
#endif
            // Ordinal ignore-case matches always have the needle's length: use the vectorized search (perf-parity-round-1).
            int found = searchSpace.IndexOf(old, StringComparison.OrdinalIgnoreCase);
            return found < 0 ? this : ReplaceAt(searchSpace, found, old, newValue, StringComparison.OrdinalIgnoreCase);
        }
        int index = ci.IndexOf(searchSpace, old, options, out int matchLength);
        if (index < 0 || matchLength == 0) return this;

        var result = new CharBuffer(stackalloc char[StringFactory.StackLimit]);
        try
        {
            while (true)
            {
                result.Append(searchSpace.Slice(0, index));
                result.Append(newValue.AsSpan());
                searchSpace = searchSpace.Slice(index + matchLength);
                index = ci.IndexOf(searchSpace, old, options, out matchLength);
                if (index < 0 || matchLength == 0) break;
            }
            result.Append(searchSpace);
            return new Stringlet(result.ToString());
        }
        finally
        {
            result.Dispose();
        }
#else
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        // Text outside ASCII goes to the runtime.
        if (options == CompareOptions.OrdinalIgnoreCase && TryReplaceIgnoreCaseFramework(oldValue, newValue, out Stringlet result)) return result;
#else
        // A definite "no match" on ASCII text needs no copy; a match, or text outside ASCII, goes to the runtime.
        if (options == CompareOptions.OrdinalIgnoreCase && AsciiIgnoreCase.TryIndexOf(AsSpan(), oldValue.AsSpan(), out int found) && found < 0)
        {
            return this;
        }
#endif
        string source = ToString();
        string? replaced = LegacyStringApis.Replace(source, oldValue.ToString(), newValue.ToStringOrNull(), ci, options);
        if (replaced is null || ReferenceEquals(replaced, source) || replaced == source) return this;
        return new Stringlet(replaced);
#endif
    }
}
