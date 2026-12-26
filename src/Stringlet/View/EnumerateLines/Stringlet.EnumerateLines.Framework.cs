#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
namespace Stringlets;

public partial struct LineEnumerator
{
    // The netstandard2.0 build uses this on every runtime. The fields are copied to locals and checked against the string they
    // came with, so a torn enumerator can't read past it.
    private unsafe bool MoveNextFramework()
    {
        if (!_active) return End();
        string? text = _text;
        int start = _next, length = _end - start;
        _start = start;
        if (length != 0)
        {
            if (text is null || (uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start)) ThrowHelper.ThrowArgumentOutOfRange(nameof(length));
            fixed (char* p = text)
            {
                char* s = p + start;
                int index = NewLineSearch.IndexOf(s, 0, length);
                if (index >= 0)
                {
                    _length = index;
                    _next = start + (s[index] == '\r' && index + 1 < length && s[index + 1] == '\n' ? index + 2 : index + 1);
                    return true;
                }
            }
        }
        _length = length;
        _active = false;
        return true;
    }
}
#endif
