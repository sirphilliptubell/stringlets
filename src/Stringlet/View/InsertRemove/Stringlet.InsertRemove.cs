using System;
using System.Runtime.CompilerServices;

namespace Stringlets;

// Insert and Remove: removing from either end is zero-copy; anything else allocates the result once.
public readonly partial struct Stringlet
{
    /// <summary>Returns the view with <paramref name="count"/> characters removed at <paramref name="startIndex"/>. Removing from either end is zero-copy.</summary>
    public Stringlet Remove(int startIndex, int count)
    {
        if (startIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        if (count < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(count));
        if (count > _length - startIndex) ThrowHelper.ThrowArgumentOutOfRange(nameof(count));

        if (count == 0) return this;
        int newLength = _length - count;
        if (newLength == 0) return Empty;
        if (startIndex == 0) return SliceUnchecked(count);
        if (startIndex + count == _length) return SliceUnchecked(0, startIndex);

#if NETCOREAPP3_0_OR_GREATER
        ReadOnlySpan<char> text = AsSpan();
#if NET10_0_OR_GREATER
        if (startIndex <= ConcatHelpers.Short && newLength - startIndex <= ConcatHelpers.Short)
        {
            return new Stringlet(ConcatHelpers.Two(text.Slice(0, startIndex), text.Slice(startIndex + count)));
        }
#endif
        return new Stringlet(string.Concat(text.Slice(0, startIndex), text.Slice(startIndex + count)));
#else
#if STRINGLET_UNSAFE
        // .NET Framework: copy from the string itself (ADR 0004).
        if (!DictionaryHashing.RuntimeHashes) return new Stringlet(RemoveFramework(startIndex, count));
#endif
        string result = StringFactory.Create(newLength, (self: this, startIndex, count), static (dest, s) =>
        {
            ReadOnlySpan<char> src = s.self.AsSpan();
            src.Slice(0, s.startIndex).CopyTo(dest);
            src.Slice(s.startIndex + s.count).CopyTo(dest.Slice(s.startIndex));
        });
        return new Stringlet(result);
#endif
    }

#if !NETCOREAPP3_0_OR_GREATER
    // Out of line, so Insert has no large locals: .NET Framework clears them on every call, whichever branch runs.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private string InsertSpans(int startIndex, in Stringlet value) =>
        StringFactory.Create(_length + value._length, (self: this, startIndex, value), static (dest, s) =>
        {
            ReadOnlySpan<char> src = s.self.AsSpan();
            src.Slice(0, s.startIndex).CopyTo(dest);
            s.value.AsSpan().CopyTo(dest.Slice(s.startIndex));
            src.Slice(s.startIndex).CopyTo(dest.Slice(s.startIndex + s.value._length));
        });
#endif

    /// <summary>Returns a zero-copy view of the characters before <paramref name="startIndex"/>.</summary>
    public Stringlet Remove(int startIndex)
    {
        if ((uint)startIndex > (uint)_length) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
#if !NET6_0_OR_GREATER
        if (startIndex == _length && RuntimeQuirks.RemoveAtLengthThrows) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
#endif
        return SliceUnchecked(0, startIndex);
    }

    /// <summary>Returns a new view with <paramref name="value"/> inserted at <paramref name="startIndex"/>.</summary>
    public Stringlet Insert(int startIndex, Stringlet value)
    {
        if (value._value is null) ThrowHelper.ThrowArgumentNull(nameof(value));
        if ((uint)startIndex > (uint)_length) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        if (_length == 0) return value;
        if (value._length == 0) return this;

#if NETCOREAPP3_0_OR_GREATER
        ReadOnlySpan<char> text = AsSpan();
#if NET8_0_OR_GREATER
        if (startIndex <= ConcatHelpers.Short && text.Length - startIndex <= ConcatHelpers.Short && value._length <= ConcatHelpers.Short)
        {
            return new Stringlet(ConcatHelpers.Insert(text, startIndex, value.AsSpan()));
        }
#endif
        return new Stringlet(string.Concat(text.Slice(0, startIndex), value.AsSpan(), text.Slice(startIndex)));
#else
#if STRINGLET_UNSAFE
        // .NET Framework: copy from the strings themselves (ADR 0004).
        if (!DictionaryHashing.RuntimeHashes) return new Stringlet(InsertFramework(startIndex, value));
#endif
        return new Stringlet(InsertSpans(startIndex, value));
#endif
    }
}
