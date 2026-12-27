using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace Stringlets.Tests;

/// <summary>
/// Random texts and arguments that reach the paths for long text. The same seed gives the same cases on a given build; between
/// builds they differ, since the lengths come from the thresholds the build has.
/// </summary>
internal sealed class FuzzGenerator
{
    private const int MaxLength = 1500;

    public static readonly string[] CultureNames = ["", "en-US", "tr-TR", "az-Latn-AZ", "de-DE", "hu-HU", "da-DK", "lt-LT", "cs-CZ", "sv-SE", "el-GR", "th-TH", "ja-JP"];

    /// <summary>Characters that some method treats specially, a kind of text each. A character that stands here twice is twice as common.</summary>
    private static readonly string[] s_alphabets =
    [
        "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ",
        "ab",
        "aAbB",
        "@AaZz[_`{Bb09 \u007F",                                         // around the ASCII letters
        "abc,;\"' \r\n01239",                                           // CSV
        " \t\r\n\v\f\u0085\u00A0\u1680\u2000\u2028\u2029\u3000a\u200B", // white-space, line breaks
        "kK\u212AsS\u017FiI\u0131\u0130\u00E9",                         // letters that fold to ASCII ones on some runtimes
        "\u00E9\u00C9\u00FF\u0178\u00B5\u00DFsS\u1E9E\u00E6\u00C6aeAE", // Latin with special cases
        "\u03B1\u0391\u03C3\u03C2\u03A3\u03AC\u0386\u0390",             // Greek, with both small sigmas
        "\u0436\u0416\u0451\u0401\u0435\u0415a",                        // Cyrillic
        "e\u0301o\u0308a\u030Ac\u0327\u00E9\u00F6\u00E5",               // combining marks and their composed letters
        "dzscnyDZSCNY\u0301",                                           // digraphs that are letters in Hungarian, Czech or Danish
        "a\uD83D\uDE00\uD801\uDC00\uD801\uDC28",                        // surrogates, paired and alone
        "ab\0\u00AD\u200D\u200B\uFEFF",                                 // characters that cultures ignore
        "\u30A2\u3042\uFF71\uFF21A\uFF41a\uAC00\u1100\u1161",           // width, kana, Hangul
        ",\u002E\u802C\u012C\uFFFFa\u3B00;",                            // the same as another character in one byte or all but one bit
    ];

    private static readonly CompareOptions[] s_compareOptions =
    [
        CompareOptions.None, CompareOptions.IgnoreCase, CompareOptions.IgnoreNonSpace, CompareOptions.IgnoreSymbols, CompareOptions.IgnoreKanaType | CompareOptions.IgnoreWidth,
        CompareOptions.StringSort, CompareOptions.Ordinal, CompareOptions.OrdinalIgnoreCase, CompareOptions.Ordinal | CompareOptions.IgnoreCase,
    ];

    /// <summary>
    /// Every constant in this build of the library that may be a length at which a method changes, and the sizes of vectors. Read
    /// by reflection, so a new threshold is covered without a change here. Constants that are something else do no harm.
    /// </summary>
    public static readonly int[] Thresholds = FindThresholds();

    private readonly Random _random;
    private readonly string _alphabet;

    public FuzzGenerator(int seed)
    {
        // Random's first numbers are much alike for seeds that are close together, so spread them.
        uint mixed = unchecked((uint)seed * 2654435769u);
        _random = new Random((int)((mixed ^ (mixed >> 15)) & int.MaxValue));
        _alphabet = s_alphabets[_random.Next(s_alphabets.Length)];
        CurrentCulture = TestCultures.Get(CultureNames[_random.Next(CultureNames.Length)]);
        int length = Length();
        Text = Surround(Characters(length));
    }

    public CultureInfo CurrentCulture { get; }

    public FuzzText Text { get; }

    public int Next(int max) => _random.Next(max);

    private static int[] FindThresholds()
    {
        const BindingFlags all = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        var found = new SortedSet<int> { 8, 16, 32, 64, 128, 256, 512, 1024 };
        foreach (Type type in typeof(Stringlet).Assembly.GetTypes())
        {
            // The embedded library is in the tests' own assembly.
            if (type.Namespace is null || !type.Namespace.StartsWith("Stringlets", StringComparison.Ordinal) || type.Namespace.StartsWith("Stringlets.Tests", StringComparison.Ordinal)) continue;
            if (type.IsEnum) continue;
            foreach (FieldInfo field in type.GetFields(all))
            {
                if (field.IsLiteral && field.FieldType == typeof(int) && field.GetRawConstantValue() is int value and >= 2 and <= MaxLength) found.Add(value);
            }
        }
        return found.ToArray();
    }

    /// <summary>The arguments for one operation on the text.</summary>
    public FuzzCase Arguments()
    {
        string text = Text.Text!;
        FuzzText other = WithIdentity(Other(text)), needle = WithIdentity(Needle(text));
        int length = text.Length, i = Position(length);
        return new FuzzCase
        {
            Text = Text,
            Other = other,
            Needle = needle,
            Replacement = Chance(100) ? new FuzzText(null) : Surround(Characters(Chance(8) ? Length() : Next(5))),
            C = Character(text),
            D = Character(text),
            Set = Enumerable.Range(0, Chance(6) ? Next(20) : Next(5)).Select(_ => Character(text)).ToArray(),
            Separators = Enumerable.Range(0, Next(4)).Select(_ => Chance(12) ? null : Needle(text).Text).ToArray(),
            I = i,
            J = Position(other.Text?.Length ?? 0),
            Forward = Position(Math.Max(length - i, 0)),
            Backward = Position(Math.Max(Math.Min(i + 1, length), 0)),
            Count = Next(4) switch { 0 => int.MaxValue, 1 => Position(length), _ => Next(6) - (Chance(10) ? 1 : 0) },
            Comparison = (StringComparison)(Chance(40) ? 6 : Next(6)),
            IgnoreCase = Chance(2),
#if NETFRAMEWORK
            Culture = TestCultures.Get(CultureNames[Next(CultureNames.Length)]), // string throws for null there; Stringlet takes the current one, as on modern .NET
#else
            Culture = Chance(10) ? null : TestCultures.Get(CultureNames[Next(CultureNames.Length)]),
#endif
            CompareOptions = s_compareOptions[Next(s_compareOptions.Length)],
#if NETFRAMEWORK
            Options = (StringSplitOptions)Next(2), // no TrimEntries to compare with
#else
            Options = (StringSplitOptions)Next(4),
#endif
            Form = Next(4) switch { 0 => NormalizationForm.FormC, 1 => NormalizationForm.FormD, 2 => NormalizationForm.FormKC, _ => NormalizationForm.FormKD },
        };
    }

    private bool Chance(int oneIn) => Next(oneIn) == 0;

    private int NearThreshold() => Math.Max(0, Thresholds[Next(Thresholds.Length)] + Next(5) - 2);

    private int Length() => Next(20) switch
    {
        < 4 => Next(21),
        < 15 => NearThreshold(),
        < 18 => Next(300),
        _ => Next(MaxLength + 1),
    };

    /// <summary>From 0 to <paramref name="length"/>: often near a threshold or an end, and rarely just outside.</summary>
    private int Position(int length)
    {
        if (Chance(50)) return Chance(2) ? -1 : length + 1;
        int position = Next(5) switch { 0 => 0, 1 => length - Next(3), 2 => NearThreshold(), 3 => length - NearThreshold(), _ => Next(length + 1) };
        return position >= 0 && position <= length ? position : Next(length + 1);
    }

    private char Pick() => _alphabet[Next(_alphabet.Length)];

    /// <summary>A character to search for: one from the text, preferably one that isn't everywhere, or another.</summary>
    private char Character(string text) => text.Length == 0 || Chance(3) ? Pick() : text[RarePosition(text)];

    private int RarePosition(string text)
    {
        int position = Next(text.Length);
        for (int tries = 0; tries < 8 && text[position] == text[0]; tries++) position = Next(text.Length);
        return position;
    }

    private string Characters(int length)
    {
        var chars = new char[length];
        switch (Next(4))
        {
            case 0:
                for (int i = 0; i < length; i++) chars[i] = Pick();
                break;
            case 1: // One character with few others, so that searches go far.
                char fill = Pick();
                int rare = Next(3) switch { 0 => 5, 1 => 40, _ => 400 };
                for (int i = 0; i < length; i++) chars[i] = Next(rare) == 0 ? Pick() : fill;
                break;
            case 2: // The same few characters again and again, so that false starts are close together.
                var unit = new char[Next(6) + 1];
                for (int i = 0; i < unit.Length; i++) unit[i] = Pick();
                for (int i = 0; i < length; i++) chars[i] = unit[i % unit.Length];
                if (length > 0) chars[Next(length)] = Pick();
                break;
            default: // ASCII letters with stretches of the alphabet.
                for (int i = 0; i < length;)
                {
                    for (int plain = Chance(2) ? Next(12) : NearThreshold(); plain > 0 && i < length; plain--) chars[i++] = (char)('a' + Next(26));
                    for (int special = Next(4); special > 0 && i < length; special--) chars[i++] = Pick();
                }
                break;
        }
        return new string(chars);
    }

    private FuzzText Surround(string text) => Next(4) switch
    {
        0 => new FuzzText(text), // the whole string, which some methods treat apart
        1 => new FuzzText(text, Characters(Next(4)), text), // the text again where the view ends
        _ => new FuzzText(text, Characters(Chance(4) ? Length() : Next(4)), Characters(Next(4))),
    };

    /// <summary>
    /// The text as the same string object as <see cref="Text"/> only if the views are the same one too. It matters: by
    /// Windows culture rules, StartsWith and EndsWith always find a string in itself, but not always in an equal one.
    /// </summary>
    private FuzzText WithIdentity(FuzzText text)
    {
        if (text.Text is null) return text;
        string copy = new(text.Text.ToCharArray());
        if (!ReferenceEquals(text, Text) && text.Shared is null) return new FuzzText(copy, text.Before, text.After);
        return text with { Text = copy.Length == Text.Text!.Length ? Text.Text : copy };
    }

    private string Changed(string text)
    {
        if (text.Length == 0) return text;
        char[] chars = text.ToCharArray();
        switch (Next(4))
        {
            case 0:
                chars[Math.Min(Math.Max(Position(text.Length), 0), text.Length - 1)] = Pick();
                break;
            case 1:
                return text.ToUpperInvariant();
            case 2:
                for (int i = 0; i < chars.Length; i++) if (Chance(2)) chars[i] = char.IsLower(chars[i]) ? char.ToUpperInvariant(chars[i]) : char.ToLowerInvariant(chars[i]);
                break;
            default:
                chars[chars.Length - 1] = Pick();
                break;
        }
        return new string(chars);
    }

    private FuzzText Other(string text) => Next(12) switch
    {
        0 => Chance(4) ? new FuzzText(null) : Text,
        < 3 => Surround(text),
        < 8 => Surround(Changed(text)),
        8 => Surround(text.Substring(0, Next(text.Length + 1))),
        9 => Surround(text + Characters(Next(4))),
        _ => Surround(Characters(Length())),
    };

    private FuzzText Needle(string text)
    {
        if (Chance(100)) return new FuzzText(null);
        if (text.Length == 0 || Chance(4)) return Surround(Characters(Next(4)));
        int length = Next(8) switch { 0 => NearThreshold(), 1 => 0, < 5 => 1, _ => Next(6) + 1 };
        int start = Next(8) switch { 0 => 0, 1 => Math.Max(text.Length - length, 0), _ => RarePosition(text) };
        string piece = text.Substring(start, Math.Min(length, text.Length - start));
        return Next(4) switch
        {
            0 => new FuzzText(piece) { Shared = Text.View.Slice(start, piece.Length) },
            1 => Surround(Changed(piece)),
            _ => Surround(piece),
        };
    }
}
