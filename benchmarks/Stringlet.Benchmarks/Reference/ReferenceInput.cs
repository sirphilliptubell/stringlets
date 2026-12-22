using System;
using System.Text;

namespace Stringlets.Benchmarks.Reference;

/// <summary>
/// Inputs for the reference benchmarks (design D2 of the add-benchmarks-reference change). Everything comes from a fixed
/// seed, so every run and every target sees the same characters. A pair's <c>_string</c> method gets a string that already
/// holds the characters; its <c>_Stringlet</c> method gets a view of the same characters in the middle of a longer string.
/// </summary>
public static class ReferenceInput
{
    private const string Letters = "abcdefghijklmnopqrstuvwxyz";

    /// <summary>Lowercase words of 3 to 9 letters separated by single spaces, exactly <paramref name="length"/> characters,
    /// starting and ending with a letter: about one space every 7 characters.</summary>
    public static string Words(int length, int seed = 42)
    {
        var random = new Random(seed);
        var sb = new StringBuilder(length);
        while (sb.Length < length)
        {
            if (sb.Length > 0) sb.Append(' ');
            int word = random.Next(3, 10);
            for (int i = 0; i < word; i++) sb.Append(Letters[random.Next(Letters.Length)]);
        }
        sb.Length = length;
        if (sb[length - 1] == ' ') sb[length - 1] = Letters[random.Next(Letters.Length)];
        return sb.ToString();
    }

    /// <summary><paramref name="text"/> with its last characters replaced by <paramref name="end"/>; same length.</summary>
    public static string EndingWith(string text, string end) => text.Substring(0, text.Length - end.Length) + end;

    /// <summary><paramref name="text"/> with its first characters replaced by <paramref name="start"/>; same length.</summary>
    public static string StartingWith(string text, string start) => start + text.Substring(start.Length);

    /// <summary>A new string with the same characters: the <c>_string</c> operand, never the view's own source.</summary>
    public static string Copy(string text) => new string(text.ToCharArray());

    /// <summary>A view of <paramref name="text"/> at offset 2 of a longer string, as a parser holds a token.</summary>
    public static Stringlet View(string text) => new Stringlet("<<" + text + ">>", 2, text.Length);

    /// <summary>Upper-cases ASCII letters, for the other operand of an ignore-case comparison.</summary>
    public static string Upper(string text) => text.ToUpperInvariant();

    /// <summary><paramref name="text"/> with <c>é</c> as its last character: the non-ASCII path of casing and ignore-case code.</summary>
    public static string NonAscii(string text) => EndingWith(text, "\u00E9");
}
