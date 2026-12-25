using System;
using System.Text;

namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary>Indicates whether the view is in Unicode normalization form C.</summary>
    public bool IsNormalized() => IsBelowCombiningMarks() || IsNormalizedByRuntime(NormalizationForm.FormC); // no form to check

    /// <summary>Indicates whether the view is in the given Unicode normalization form.</summary>
    public bool IsNormalized(NormalizationForm normalizationForm)
    {
        CheckNormalizationForm(normalizationForm);
        return (normalizationForm == NormalizationForm.FormC ? IsBelowCombiningMarks() : IsAsciiView()) || IsNormalizedByRuntime(normalizationForm);
    }

    private bool IsNormalizedByRuntime(NormalizationForm normalizationForm)
    {
#if NET10_0_OR_GREATER
        return AsSpan().IsNormalized(normalizationForm); // no copy of the view
#else
        return ToString().IsNormalized(normalizationForm);
#endif
    }

    /// <summary>Returns the view in Unicode normalization form C. Returns this view when already normalized.</summary>
    public Stringlet Normalize() => IsBelowCombiningMarks() ? this : NormalizeByRuntime(NormalizationForm.FormC); // no form to check

    /// <summary>Returns the view in the given Unicode normalization form. Returns this view when already normalized.</summary>
    public Stringlet Normalize(NormalizationForm normalizationForm)
    {
        CheckNormalizationForm(normalizationForm);
        return (normalizationForm == NormalizationForm.FormC ? IsBelowCombiningMarks() : IsAsciiView()) ? this : NormalizeByRuntime(normalizationForm);
    }

    private Stringlet NormalizeByRuntime(NormalizationForm normalizationForm)
    {
        string source = ToString();
        string normalized = source.Normalize(normalizationForm);
        return ReferenceEquals(normalized, source) || string.Equals(normalized, source, StringComparison.Ordinal) ? this : new Stringlet(normalized);
    }

    /// <summary>
    /// The first character that text in form C may not hold as it is, or that joins the one before it. Unicode keeps all text
    /// below it in form C, in every version.
    /// </summary>
    private const char FirstCombiningMark = '\u0300';

    /// <summary>
    /// Whether the view holds only characters below U+0300: ASCII, and Latin text with composed accents. Where that isn't
    /// tuned, whether it holds only ASCII.
    /// </summary>
    private bool IsBelowCombiningMarks()
    {
#if NET8_0_OR_GREATER
        // ASCII has a faster check of its own. Then the ends, so text in another alphabet skips the search.
        ReadOnlySpan<char> span = AsSpan();
        return System.Text.Ascii.IsValid(span) || (span[0] < FirstCombiningMark && span[^1] < FirstCombiningMark && !span.ContainsAnyInRange(FirstCombiningMark, char.MaxValue));
#elif STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        return DictionaryHashing.RuntimeHashes ? IsAsciiView() : IsBelowCombiningMarksFramework();
#else
        return IsAsciiView();
#endif
    }

    private static void CheckNormalizationForm(NormalizationForm form)
    {
        if (form is not (NormalizationForm.FormC or NormalizationForm.FormD or NormalizationForm.FormKC or NormalizationForm.FormKD))
        {
            ThrowHelper.ThrowArgument("Invalid normalization form.", "normalizationForm");
        }
    }

    /// <summary>Whether every character of the view is ASCII, which every normalization form leaves as it is.</summary>
    private bool IsAsciiView()
    {
#if NET8_0_OR_GREATER
        return System.Text.Ascii.IsValid(AsSpan());
#else
#if !NET6_0_OR_GREATER
        // .NET Framework: read the view's string, not a portable span (change perf-parity-round-1).
        if (!DictionaryHashing.RuntimeHashes)
        {
#if STRINGLET_UNSAFE
            return IsAsciiFramework();
#else
            string value = _value!;
            for (int i = _start, end = _start + _length; i < end; i++)
            {
                if (value[i] > 0x7F) return false;
            }
            return true;
#endif
        }
#endif
        foreach (char c in AsSpan())
        {
            if (c > 0x7F) return false;
        }
        return true;
#endif
    }
}
