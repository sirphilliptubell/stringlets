#if !STRINGLET_UNSAFE
#error StringletAllowUnsafe did not define STRINGLET_UNSAFE.
#endif

namespace UnsafeOptIn;

public static class Use
{
    public static string Upper(string text) => ((Stringlet)text).ToUpperInvariant().ToString();
}
