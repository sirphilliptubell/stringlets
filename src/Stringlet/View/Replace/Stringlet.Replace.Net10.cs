#if NET10_0_OR_GREATER
using System;

namespace Stringlets;

public readonly partial struct Stringlet
{
    private Stringlet ReplaceFrom(int firstIndex, char oldChar, char newChar)
    {
        // Written in place, without string.Create's state.
        string filled = StringFactory.AllocateForFill(_length, out Span<char> dest);
        ReadOnlySpan<char> src = AsSpan();
        // One pass over everything beats a copy and a second pass, unless there is much to copy.
        int first = firstIndex <= ShortReplacePrefix ? 0 : firstIndex;
        if (first != 0) src.Slice(0, first).CopyTo(dest);
        src.Slice(first).Replace(dest.Slice(first), oldChar, newChar);
        return new Stringlet(filled);
    }
}
#endif
