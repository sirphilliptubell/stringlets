[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("LibB")]

namespace LibA;

public static class Use
{
    internal static Stringlet Hello => "hello";

    public static int Length(string text) => new Stringlet(text).Trim().Length;
}
