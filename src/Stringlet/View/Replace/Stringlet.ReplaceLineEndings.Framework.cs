#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary>
    /// ReplaceLineEndings on .NET Framework, over the pinned string: one pass finds the length of the result, a second writes
    /// it, copying four characters at a time. Both ranges are checked against the strings held in locals, and strings don't
    /// change, so the second pass finds what the first did.
    /// </summary>
    private unsafe Stringlet ReplaceLineEndingsFramework(in Stringlet replacement)
    {
        string? text = _value, newText = replacement._value;
        int start = _start, length = _length, newStart = replacement._start, newLength = replacement._length;
        if (length == 0) return this;
        if (text is null || (uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start)
            || newText is null || (uint)newStart > (uint)newText.Length || (uint)newLength > (uint)(newText.Length - newStart))
        {
            ThrowHelper.ThrowArgumentOutOfRange(nameof(replacement));
        }
        fixed (char* p = text)
        fixed (char* q = newText)
        {
            char* s = p + start, r = q + newStart;
            long total = length;
            bool changed = false;
            for (int i = NewLineSearch.IndexOf(s, 0, length); i >= 0; i = NewLineSearch.IndexOf(s, i, length))
            {
                char c = s[i++];
                if (c == '\r' && i < length && s[i] == '\n')
                {
                    i++;
                    total += newLength - 2;
                    changed |= newLength != 2 || r[0] != '\r' || r[1] != '\n';
                }
                else
                {
                    total += newLength - 1;
                    changed |= newLength != 1 || r[0] != c;
                }
            }
            if (!changed) return this;
            if (total > int.MaxValue) ThrowHelper.ThrowOutOfMemory();
            if (total == 0) return new Stringlet(string.Empty);

            string result = new('\0', (int)total);
            fixed (char* destination = result)
            {
                char* d = destination, end = s + length;
                while (true)
                {
                    d = NewLineSearch.CopyLine(ref s, end, d);
                    if (s == end) break;
                    s += *s == '\r' && end - s > 1 && s[1] == '\n' ? 2 : 1;
                    if (newLength == 1)
                    {
                        *d++ = r[0];
                    }
                    else
                    {
                        for (int k = 0; k < newLength; k++) *d++ = r[k];
                    }
                }
            }
            return new Stringlet(result);
        }
    }
}
#endif
