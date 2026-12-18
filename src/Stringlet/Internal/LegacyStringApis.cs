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

        // Portable fallback: match lengths are assumed to equal oldValue.Length.
        var sb = new StringBuilder(source.Length);
        int pos = 0;
        bool replaced = false;
        while (pos < source.Length)
        {
            int idx = ci.IndexOf(source, oldValue, pos, options);
            if (idx < 0) break;
            sb.Append(source, pos, idx - pos).Append(newValue);
            pos = idx + oldValue.Length;
            replaced = true;
        }
        if (!replaced) return null;
        sb.Append(source, pos, source.Length - pos);
        return sb.ToString();
    }
}
#endif
