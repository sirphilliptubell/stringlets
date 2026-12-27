using System;
using System.Linq;
using System.Text;

namespace Stringlets.Tests;

/// <summary>Members that change algorithm with the length of the text, on both sides of each limit, compared with string.</summary>
public class ThresholdTests
{
    private static string Text(Random random, int length, string alphabet) =>
        new(Enumerable.Range(0, length).Select(_ => alphabet[random.Next(alphabet.Length)]).ToArray());

    private static Stringlet View(string text) => new(", " + text + ",", 2, text.Length);

    [Test]
    public void SplitWithACountMatchesString()
    {
        var random = new Random(3);
        char[]?[] separators = [[' '], [' ', ','], [' ', ',', ';'], [' ', ',', ';', 'x'], null];
        string[] alphabets = [" ab", " ,;abcdefghijkl", "     a", "abcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyz ", "abc"];
        for (int length = 0; length <= 300; length += length < 80 ? 1 : 37)
        {
            foreach (string alphabet in alphabets)
            {
                string text = Text(random, length, alphabet);
                foreach (int count in new[] { 0, 1, 2, 15, 16, 17, 18, 25, 60, int.MaxValue })
                {
                    foreach (StringSplitOptions options in new[] { StringSplitOptions.None, StringSplitOptions.RemoveEmptyEntries })
                    {
                        foreach (char[]? separator in separators)
                        {
                            Same(text.Split(separator, count, options), View(text).Split(separator, count, options), $"{Slice.Escape(text)}, {separator?.Length}, {count}, {options}");
                        }
                        Same(text.Split([' '], count, options), View(text).Split(' ', count, options), $"{Slice.Escape(text)}, char, {count}, {options}");
                    }
                }
            }
        }

        static void Same(string[] expected, Stringlet[] actual, string what)
        {
            if (!expected.SequenceEqual(actual.Select(piece => piece.ToString()))) throw new DiffException("Split of " + what);
        }
    }

    [Test]
    public void SplitWithACountChecksItsArguments()
    {
        foreach (char[]? separator in new char[]?[] { [' '], [' ', ','], null })
        {
            foreach (int length in new[] { 0, 5, 100 })
            {
                var text = new Stringlet(new string('a', length));
                Assert.Throws<ArgumentOutOfRangeException>(() => text.Split(separator, -1, StringSplitOptions.None));
                Assert.Throws<ArgumentException>(() => text.Split(separator, 20, (StringSplitOptions)64));
            }
        }
    }

    /// <summary>Pieces on both sides of the length that a builder copies, with halves of surrogate pairs at their ends.</summary>
    [Test]
    public void BuilderUtf8MatchesEncoding()
    {
        var random = new Random(4);
        string[] alphabets = ["abc", "ab\u00E9\u03B1\u4E2D", "a\uD83D\uDE00", "\uD83D", "\uDE00\u00E9"];
        int[] lengths = [1, 2, 31, 32, 33, 34, 63, 100, 255, 256, 257, 600];
        for (int round = 0; round < 3000; round++)
        {
            var expected = new StringBuilder();
            using var builder = new StringletBuilder();
            for (int pieces = random.Next(1, 7); pieces > 0; pieces--)
            {
                string piece = Text(random, lengths[random.Next(lengths.Length)], alphabets[random.Next(alphabets.Length)]);
                if (random.Next(3) == 0) piece = "\uDE00" + piece;
                if (random.Next(3) == 0) piece += "\uD83D";
                expected.Append(piece);
                builder.Append(View(piece));
            }
            byte[] bytes = Encoding.UTF8.GetBytes(expected.ToString());
            if (!builder.ToUtf8Bytes().SequenceEqual(bytes)) throw new DiffException($"ToUtf8Bytes of {Slice.Escape(expected.ToString())}");
            if (builder.GetUtf8ByteCount() != bytes.Length) throw new DiffException($"GetUtf8ByteCount of {Slice.Escape(expected.ToString())}");
            var exact = new byte[bytes.Length];
            if (!builder.TryEncodeToUtf8(exact, out int written) || written != bytes.Length || !exact.SequenceEqual(bytes)) throw new DiffException("TryEncodeToUtf8");
            if (builder.TryEncodeToUtf8(new byte[bytes.Length - 1], out _)) throw new DiffException("TryEncodeToUtf8 without room");

            var value = new ValueStringletBuilder(16);
            value.Append(expected.ToString());
            bool same = value.ToUtf8Bytes().SequenceEqual(bytes) && value.GetUtf8ByteCount() == bytes.Length;
            value.Dispose();
            if (!same) throw new DiffException($"ValueStringletBuilder's UTF-8 of {Slice.Escape(expected.ToString())}");
        }
    }

    /// <summary>The value's first character at most distances before the match, once or twice, and only at the start or not at all.</summary>
    [Test]
    public void IndexOfIgnoringCaseInLongTextMatchesString()
    {
        foreach (string value in new[] { "key", "K", "-ab", "\u00E9k" })
        {
            string near = value.Substring(0, value.Length - 1) + "~";
            for (int gap = 0; gap <= 420; gap += gap is > 5 and < 110 or > 140 and < 250 ? 7 : 1)
            {
                string fill = new('x', gap), more = new('y', 130);
                foreach (string text in new[] { fill + value, fill + value.ToUpperInvariant() + more, fill + near + fill + value, near + fill + near + more + fill, fill + more + fill, more + near + fill + value + more })
                {
                    Diff.Same(() => text.IndexOf(value, StringComparison.OrdinalIgnoreCase), () => View(text).IndexOf(value, StringComparison.OrdinalIgnoreCase), () => $"IndexOf({value}) in {text}");
                }
            }
        }
    }

    [Test]
    public void TrimOfLargeSetsMatchesString()
    {
        const string all = "-_=+*/.,;:!?#~|<>()";
        for (int size = 1; size <= all.Length; size++)
        {
            char[] set = all.Substring(0, size).ToCharArray();
            foreach (string text in new[] { "", "a", all, all + "a b" + all, "a" + all, all + "a" })
            {
                Diff.Same(() => text.Trim(set), () => View(text).Trim(set).ToString(), () => $"Trim of {text}, {size}");
                Diff.Same(() => text.TrimEnd(set), () => View(text).TrimEnd(set).ToString(), () => $"TrimEnd of {text}, {size}");
            }
        }
    }
}
