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
    private static bool IsIgnored(string value, CompareInfo ci, CompareOptions options)
    {
        // No culture ignores printable ASCII, so nearly every value is done at its first character.
        foreach (char c in value)
        {
            if (c is >= ' ' and <= '~') return false;
        }
        return ci.Compare(value, string.Empty, options) == 0 && ci.IndexOf("a" + value, value, options) == 0;
    }

    /// <summary>
    /// Whether the match at <paramref name="index"/> is the value itself, or differs only in the case of ASCII letters. Then it is as long as
    /// the value. I and i are left out, as they are different letters in Turkish.
    /// </summary>
    private static bool SameButForCase(string source, int index, string value)
    {
        if (value.Length > source.Length - index) return false;
        for (int i = 0; i < value.Length; i++)
        {
            char a = source[index + i], b = value[i];
            if (a != b && ((a ^ b) != 0x20 || (uint)((a | 0x20) - 'a') > 'z' - 'a' || (a | 0x20) == 'i')) return false;
        }
        return true;
    }

    /// <summary>
    /// How many characters the match at <paramref name="index"/> takes up, which <see cref="CompareInfo"/> doesn't say here. By culture it can
    /// be more or fewer than <paramref name="value"/> has: "ss" matches "\u00DF", and an accented letter its two-character form.
    /// </summary>
    private static int MatchLength(string source, int index, string value, CompareInfo ci, CompareOptions options)
    {
        int rest = source.Length - index, usual = Math.Min(value.Length, rest);
        if (options == CompareOptions.OrdinalIgnoreCase || SameButForCase(source, index, value)) return usual;

        // Characters at the end that compare equal to nothing would make any shorter match look complete, so they are matched one by one.
        int body = value.Length;
        while (body > 0 && EqualsNothing(value[body - 1])) body--;

        // The shortest text from here on that equals the rest of the value. Nearly always it is as long.
        int length = 0;
        if (body > 0)
        {
            int likely = Math.Min(body, rest);
            if (Equal(likely) && (likely == 1 || !Equal(likely - 1)))
            {
                length = likely;
            }
            else
            {
                // One character stands for at most 18 others (U+FDFA), so a match is hardly ever longer than this.
                int most = (int)Math.Min(rest, 18L * body);
                for (int i = 1; i <= most && length == 0; i++)
                {
                    if (Equal(i)) length = i;
                }
            }
            if (length == 0) return DoubledLength(source, index, value, ci, options) ?? usual;
        }
        for (int i = body; i < value.Length; i++)
        {
            int next = index + length;
            if (value[i] == '\0')
            {
                // U+0000 is found only where there is one, perhaps after ignored characters.
                while (next < source.Length && source[next] != '\0' && EqualsNothing(source[next])) next++;
                if (next < source.Length && source[next] == '\0') length = next + 1 - index;
            }
            else if (next < source.Length && source[next] != '\0' && EqualsNothing(source[next]))
            {
                length++;
            }
        }
        return length == 0 ? usual : length;

        bool Equal(int count) => ci.Compare(source, index, count, value, 0, body, options) == 0;

        bool EqualsNothing(char c) => c == '\0' || (c is < ' ' or > '~' && IsIgnored(c.ToString(), ci, options));
    }

    /// <summary>
    /// Hungarian writes a doubled "sz" as "ssz", which equals "szsz". The search finds "sz" in it twice, the first time as only the first "s".
    /// Null when the match isn't the first half of such a pair.
    /// </summary>
    private static int? DoubledLength(string source, int index, string value, CompareInfo ci, CompareOptions options)
    {
        for (int length = 1; length <= value.Length && index + length < source.Length; length++)
        {
            // The second half has two or three characters: "sz", "dzs".
            for (int second = 2; second <= 3 && index + length + second <= source.Length; second++)
            {
                if (ci.Compare(source.Substring(index, length + second), value + source.Substring(index + length, second), options) == 0) return length;
            }
        }
        return null;
    }
}
#endif
