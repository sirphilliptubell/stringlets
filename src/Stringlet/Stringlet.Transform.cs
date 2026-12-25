using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Stringlets;

// Substring (zero-copy) and the members that copy characters out of the view.
public readonly partial struct Stringlet
{
    #region Substring

    /// <summary>Returns a zero-copy view from <paramref name="startIndex"/> to the end, like <see cref="string.Substring(int)"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Stringlet Substring(int startIndex)
    {
        if ((uint)startIndex > (uint)_length) ThrowSubstringArgumentOutOfRange(startIndex, _length - startIndex);
        return SliceUnchecked(startIndex);
    }

    /// <summary>Returns a zero-copy view of <paramref name="length"/> characters starting at <paramref name="startIndex"/>, like <see cref="string.Substring(int, int)"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Stringlet Substring(int startIndex, int length)
    {
        if ((uint)startIndex > (uint)_length || (uint)length > (uint)(_length - startIndex))
        {
            ThrowSubstringArgumentOutOfRange(startIndex, length);
        }
        return SliceUnchecked(startIndex, length);
    }

    private void ThrowSubstringArgumentOutOfRange(int startIndex, int length)
    {
        if (startIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        if (startIndex > _length) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        if (length < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(length));
        ThrowHelper.ThrowArgumentOutOfRange(nameof(length));
    }

    #endregion

    #region Copying

    /// <summary>Copies <paramref name="count"/> characters starting at <paramref name="sourceIndex"/> into <paramref name="destination"/>.</summary>
    public void CopyTo(int sourceIndex, char[] destination, int destinationIndex, int count)
    {
        if (destination is null) ThrowHelper.ThrowArgumentNull(nameof(destination));
        if (count < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(count));
        if (sourceIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(sourceIndex));
        if (count > _length - sourceIndex) ThrowHelper.ThrowArgumentOutOfRange(nameof(sourceIndex));
        if (destinationIndex > destination.Length - count || destinationIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(destinationIndex));
#if NET6_0_OR_GREATER
        AsSpan().Slice(sourceIndex, count).CopyTo(destination.AsSpan(destinationIndex));
#else
        // string's own copy of the range, without a portable span on either side.
        if (count != 0) _value!.CopyTo(_start + sourceIndex, destination, destinationIndex, count);
#endif
    }

    /// <summary>Copies the characters of this view into <paramref name="destination"/>.</summary>
    /// <exception cref="ArgumentException"><paramref name="destination"/> is too short.</exception>
    public void CopyTo(Span<char> destination)
    {
        if ((uint)_length > (uint)destination.Length) ThrowHelper.ThrowArgument("Destination is too short.", nameof(destination));
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        CopyToFramework(destination);
#else
        AsSpan().CopyTo(destination);
#endif
    }

#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
    /// <summary>
    /// Copies from the pinned string. The fields are copied to locals and checked against their own string and the
    /// destination, so a torn view throws instead of reading or writing outside them.
    /// </summary>
    private unsafe void CopyToFramework(Span<char> destination)
    {
        string? text = _value;
        int start = _start, length = _length;
        if (length == 0) return;
        CheckRange(text!, start, length);
        if ((uint)length > (uint)destination.Length) ThrowHelper.ThrowArgument("Destination is too short.", nameof(destination));
        fixed (char* source = text)
        fixed (char* target = destination)
        {
            PinnedCopy.Copy(source + start, target, length);
        }
    }
#endif

    /// <summary>Copies the characters of this view into <paramref name="destination"/> if it is long enough.</summary>
    public bool TryCopyTo(Span<char> destination)
    {
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        if ((uint)_length > (uint)destination.Length) return false;
        CopyToFramework(destination);
        return true;
#else
        return AsSpan().TryCopyTo(destination);
#endif
    }

    /// <summary>Copies the characters of this view into a new array.</summary>
    public char[] ToCharArray()
    {
        if (_length == 0) return Array.Empty<char>();
#if !NET6_0_OR_GREATER
        // .NET Framework: string's own copy of the view's range (change perf-parity-round-1).
        if (!DictionaryHashing.RuntimeHashes) return _value!.ToCharArray(_start, _length);
#endif
        return AsSpan().ToArray();
    }

    /// <summary>Copies a region of this view into a new array.</summary>
    public char[] ToCharArray(int startIndex, int length)
    {
        if (startIndex < 0 || startIndex > _length || startIndex > _length - length) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        if (length <= 0)
        {
            if (length == 0) return Array.Empty<char>();
            ThrowHelper.ThrowArgumentOutOfRange(nameof(length));
        }
#if NET6_0_OR_GREATER
        return AsSpan().Slice(startIndex, length).ToArray();
#else
        return _value!.ToCharArray(_start + startIndex, length);
#endif
    }

    /// <summary>
    /// Returns a reference to the first character of this view (or to the terminator or following character when empty),
    /// enabling <c>fixed (char* p = stringlet)</c>. Returns a null reference for the null state.
    /// </summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public ref readonly char GetPinnableReference()
    {
        if (_value is null) return ref MemoryMarshal.GetReference(default(ReadOnlySpan<char>));
        return ref MemoryMarshal.GetReference(_value.AsSpan(_start));
    }

    #endregion
}
