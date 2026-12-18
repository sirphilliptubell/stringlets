namespace LibB;

public static class Use
{
    // LibB sees LibA's internals (including LibA.Stringlet) and has its own LibB.Stringlet.
    public static int Length(string text) => new Stringlet(text).Trim().Length + LibA.Use.Hello.Length;
}
