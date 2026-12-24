#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary><see cref="GetLinePosition"/> for a view that starts at <paramref name="start"/> &lt; <see cref="ShortLinePositionPrefix"/>.</summary>
    private static (int LineIndex, int ColumnIndex) ShortLinePosition(string value, int start)
    {
        int line = 0, lineStart = 0;
        // On .NET Framework, indexing a portable span costs a call per character: read the pinned string instead,
        // checked once against the string held here so a torn view can't read past it.
        if ((uint)start > (uint)value.Length) ThrowHelper.ThrowArgumentOutOfRange(nameof(start));
        unsafe
        {
            fixed (char* p = value)
            {
                for (int i = 0; i < start; i++)
                {
                    char c = p[i];
                    if (c == '\n')
                    {
                        line++;
                        lineStart = i + 1;
                    }
                    else if (c == '\r')
                    {
                        if (i + 1 < value.Length && p[i + 1] == '\n') continue;
                        line++;
                        lineStart = i + 1;
                    }
                }
            }
        }
        return (line, start - lineStart);
    }

    /// <summary><see cref="GetLineIndex"/> for a view that starts at <paramref name="start"/> &lt; <see cref="ShortLineIndexPrefix"/>.</summary>
    private static int ShortLineIndex(string value, int start)
    {
        int line = 0;
        // As in ShortLinePosition: the pinned string, not a portable span, on .NET Framework.
        if ((uint)start > (uint)value.Length) ThrowHelper.ThrowArgumentOutOfRange(nameof(start));
        unsafe
        {
            fixed (char* p = value)
            {
                for (int i = 0; i < start; i++)
                {
                    char c = p[i];
                    if (c == '\n' || (c == '\r' && (i + 1 >= value.Length || p[i + 1] != '\n'))) line++;
                }
            }
        }
        return line;
    }
}
#endif
