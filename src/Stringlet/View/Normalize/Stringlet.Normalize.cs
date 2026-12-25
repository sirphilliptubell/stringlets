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
#if NET8_0_OR_GREATER
        // Not empty: that is in every form already.
        if (normalizationForm == NormalizationForm.FormC && FormC.TryCountComposed(AsSpan(), any: true, out int composed)) return composed == 0;
#elif STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        if (normalizationForm == NormalizationForm.FormC && !DictionaryHashing.RuntimeHashes && FormC.TryCountComposed(_value!, _start, _length, any: true, out int composed)) return composed == 0;
#endif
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
#if NET8_0_OR_GREATER
        ReadOnlySpan<char> text = AsSpan();
        if (normalizationForm == NormalizationForm.FormC && FormC.TryCountComposed(text, any: false, out int composed))
        {
            return composed == 0 ? this : new Stringlet(FormC.Compose(text, composed));
        }
#elif STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        string text = _value!;
        int start = _start, length = _length;
        if (normalizationForm == NormalizationForm.FormC && !DictionaryHashing.RuntimeHashes && FormC.TryCountComposed(text, start, length, any: false, out int composed))
        {
            return composed == 0 ? this : new Stringlet(FormC.Compose(text, start, length, composed));
        }
#endif
        string source = ToString();
        string normalized = source.Normalize(normalizationForm);
        return ReferenceEquals(normalized, source) || string.Equals(normalized, source, StringComparison.Ordinal) ? this : new Stringlet(normalized);
    }

    /// <summary>
    /// Whether the view holds only ASCII, or on .NET Framework only characters below U+0300: ASCII, and Latin text with composed
    /// accents. On .NET 8 and later <c>FormC</c> looks at such text.
    /// </summary>
    private bool IsBelowCombiningMarks()
    {
#if NET8_0_OR_GREATER
        return System.Text.Ascii.IsValid(AsSpan()); // FormC looks at the rest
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
