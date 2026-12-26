#if !NET6_0_OR_GREATER
using System;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace Stringlets;

/// <summary>
/// netstandard2.0 only: string APIs that exist on .NET Core runtimes but not in netstandard2.0, bound through reflection
/// so that results match the running runtime. On runtimes without them (.NET Framework, Mono), a portable fallback is used.
/// </summary>
internal static class LegacyStringApis
{
    private static readonly Func<string, string, string?, StringComparison, string>? s_replaceComparison = Bind<Func<string, string, string?, StringComparison, string>>(
        "Replace", typeof(string), typeof(string), typeof(StringComparison));

    private static readonly Func<string, string, string?, bool, CultureInfo?, string>? s_replaceCulture = Bind<Func<string, string, string?, bool, CultureInfo?, string>>(
        "Replace", typeof(string), typeof(string), typeof(bool), typeof(CultureInfo));

    private static T? Bind<T>(string name, params Type[] parameterTypes)
        where T : Delegate
    {
        try
        {
            MethodInfo? m = typeof(string).GetMethod(name, BindingFlags.Public | BindingFlags.Instance, null, parameterTypes, null);
            return m is null ? null : (T)Delegate.CreateDelegate(typeof(T), null, m);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Culture- or ordinal-ignore-case-aware replace.</summary>
    public static string? Replace(string source, string oldValue, string? newValue, CompareInfo ci, CompareOptions options)
    {
        if (options == CompareOptions.OrdinalIgnoreCase && s_replaceComparison is not null)
        {
            return s_replaceComparison(source, oldValue, newValue, StringComparison.OrdinalIgnoreCase);
        }
        if (options != CompareOptions.OrdinalIgnoreCase && s_replaceCulture is not null)
        {
            return s_replaceCulture(source, oldValue, newValue, (options & CompareOptions.IgnoreCase) != 0, CultureInfo.GetCultureInfo(ci.Name));
        }

        // Portable fallback. Text that only holds characters the culture ignores matches everywhere, and replaces nothing.
        if (options != CompareOptions.OrdinalIgnoreCase && IsIgnored(oldValue, ci, options)) return null;
        var sb = new StringBuilder(source.Length);
        int pos = 0;
        bool replaced = false;
        while (pos < source.Length)
        {
            int idx = ci.IndexOf(source, oldValue, pos, options);
            if (idx < 0) break;
            sb.Append(source, pos, idx - pos).Append(newValue);
            pos = idx + MatchLength(source, idx, oldValue, ci, options);
            replaced = true;
        }
        if (!replaced) return null;
        sb.Append(source, pos, source.Length - pos);
        return sb.ToString();
    }

    /// <summary>Whether a search for <paramref name="value"/> matches no characters, as for a soft hyphen. U+0000 compares equal to nothing too, but is found.</summary>
    private static bool IsIgnored(string value, CompareInfo ci, CompareOptions options) =>
        ci.Compare(value, string.Empty, options) == 0 && ci.IndexOf("a" + value, value, options) == 0;

    /// <summary>
    /// How many characters the match at <paramref name="index"/> takes up, which <see cref="CompareInfo"/> doesn't say here. By culture it can
    /// be more or fewer than <paramref name="value"/> has: "ss" matches "\u00DF", and an accented letter its two-character form.
    /// </summary>
    private static int MatchLength(string source, int index, string value, CompareInfo ci, CompareOptions options)
    {
        int rest = source.Length - index, usual = Math.Min(value.Length, rest);
        if (options == CompareOptions.OrdinalIgnoreCase || string.CompareOrdinal(source, index, value, 0, value.Length) == 0) return usual;

        // The shortest text from here on that equals the value. Nearly always it is as long as the value.
        int length = 0;
        if (Equal(usual) && (usual == 1 || !Equal(usual - 1)))
        {
            length = usual;
        }
        else
        {
            // One character stands for at most 18 others (U+FDFA), so a match is hardly ever longer than this.
            int most = (int)Math.Min(rest, 18L * value.Length);
            for (int i = 1; i <= most && length == 0; i++)
            {
                if (Equal(i)) length = i;
            }
        }
        if (length == 0)
        {
            // Hungarian writes a doubled "sz" as "ssz". The search finds "sz" in it twice: the first time it is only the first "s".
            return index + 1 < source.Length && ci.IndexOf(source, value, index + 1, options) == index + 1 ? 1 : usual;
        }
        // A value that ends in ignored characters takes those that follow the match with it.
        if (IsIgnored(value.Substring(value.Length - 1), ci, options))
        {
            while (length < rest && Equal(length + 1)) length++;
        }
        return length;

        bool Equal(int count) => ci.Compare(source, index, count, value, 0, value.Length, options) == 0;
    }
}
#endif
