#if NET8_0_OR_GREATER
using System;

namespace Stringlets;

public readonly partial struct Stringlet
{
    private Stringlet[] SplitString(Stringlet separator)
    {
        Stringlet self = this; // one copy: the searched text and the returned piece are the same view, even if torn
        if (self._length != 0 && self._length < StringNoSeparatorCheck && separator._length != 0
            && self.AsSpan().IndexOf(separator.AsSpan()) < 0)
        {
            return [self];
        }
        return ToArray(EnumerateSplit(separator, int.MaxValue, StringSplitOptions.None));
    }
}
#endif
