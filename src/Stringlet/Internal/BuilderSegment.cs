using System;

namespace Stringlets;

/// <summary>
/// A piece of a <see cref="StringletBuilder"/>'s text: a range of a referenced <see cref="string"/> (zero-copy) or of
/// a pooled <see cref="char"/>[] chunk the builder owns. A chunk range is referenced by at most one segment, so it can
/// be written in place.
/// </summary>
internal struct BuilderSegment
{
    public object Source;
    public int Start;
    public int Length;

    public BuilderSegment(object source, int start, int length)
    {
        Source = source;
        Start = start;
        Length = length;
    }

    public readonly ReadOnlySpan<char> Span => Source is string s
        ? s.AsSpan(Start, Length)
        : new ReadOnlySpan<char>((char[])Source, Start, Length);

    public readonly ReadOnlyMemory<char> Memory => Source is string s
        ? s.AsMemory(Start, Length)
        : new ReadOnlyMemory<char>((char[])Source, Start, Length);
}
