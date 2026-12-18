namespace Strict;

/// <summary>Uses Stringlet internally.</summary>
public static class Use
{
    /// <summary>Length of the trimmed text.</summary>
    /// <param name="text">Any text.</param>
    /// <returns>The trimmed length.</returns>
    public static int Length(string text)
    {
        Stringlet s = text;
        return s.Trim().Length;
    }
}
