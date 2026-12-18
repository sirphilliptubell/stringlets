namespace OwnPolyfills;

public static class Use
{
    public static int Length(string text)
    {
        Stringlet s = text;
        return s.Trim().Length;
    }
}
