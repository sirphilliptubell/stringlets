using System;
using System.Text;

namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary>Indicates whether the view is in Unicode normalization form C.</summary>
    public bool IsNormalized() => IsNormalized(NormalizationForm.FormC);

    /// <summary>Indicates whether the view is in the given Unicode normalization form.</summary>
    public bool IsNormalized(NormalizationForm normalizationForm)
    {
        CheckNormalizationForm(normalizationForm);
        if (IsAsciiView()) return true;
#if NET10_0_OR_GREATER
        return AsSpan().IsNormalized(normalizationForm); // no copy of the view
#else
        return ToString().IsNormalized(normalizationForm);
#endif
    }

    /// <summary>Returns the view in Unicode normalization form C. Returns this view when already normalized.</summary>
    public Stringlet Normalize() => Normalize(NormalizationForm.FormC);

    /// <summary>Returns the view in the given Unicode normalization form. Returns this view when already normalized.</summary>
    public Stringlet Normalize(NormalizationForm normalizationForm)
    {
        CheckNormalizationForm(normalizationForm);
        if (IsAsciiView()) return this;
        string source = ToString();
        string normalized = source.Normalize(normalizationForm);
        return ReferenceEquals(normalized, source) || string.Equals(normalized, source, StringComparison.Ordinal) ? this : new Stringlet(normalized);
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
