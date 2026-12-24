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
        src.Slice(0, firstIndex).CopyTo(dest);
        src.Slice(firstIndex).Replace(dest.Slice(firstIndex), oldChar, newChar);
        return new Stringlet(filled);
    }
}
#endif
