#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary>
    /// Takes the first line (as <see cref="EnumerateLines"/> defines them) off <paramref name="remaining"/>. Returns false when
    /// that was the last one, the rest of the text. The fields are copied to locals and checked against their own string, so a torn view can't read past it.
    /// </summary>
    internal static unsafe bool TakeLine(ref Stringlet remaining, out Stringlet line)
    {
        string? text = remaining._value;
        int start = remaining._start, length = remaining._length;
        if (length == 0) goto Last;
        if (text is null || (uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start)) ThrowHelper.ThrowArgumentOutOfRange(nameof(length));
        fixed (char* p = text)
        {
            char* s = p + start;
            int index = NewLineSearch.IndexOf(s, 0, length);
            if (index >= 0)
            {
                int next = s[index] == '\r' && index + 1 < length && s[index + 1] == '\n' ? index + 2 : index + 1;
                line = CreateUnchecked(text, start, index);
                remaining = CreateUnchecked(text, start + next, length - next);
                return true;
            }
        }
    Last:
        line = remaining;
        remaining = default;
        return false;
    }
}

public partial struct LineEnumerator
{
    // The netstandard2.0 build uses this on every runtime.
    private bool MoveNextFramework()
    {
        if (!_active)
        {
            _current = default;
            return false;
        }
        _active = Stringlet.TakeLine(ref _remaining, out _current);
        return true;
    }
}
#endif
