using System.Collections.Generic;

namespace Stringlets.Tests;

public class SplitTests
{
    private const StringSplitOptions TrimEntries = (StringSplitOptions)2;

    /// <summary>Options the running runtime's string.Split accepts (.NET Framework has no TrimEntries).</summary>
#if NETFRAMEWORK
    private static readonly Gen<StringSplitOptions> Options = Gen.Int[0, 1].Select(i => (StringSplitOptions)i);
#else
    private static readonly Gen<StringSplitOptions> Options = Gen.Int[0, 3].Select(i => (StringSplitOptions)i);
#endif

    private static readonly Gen<int> Count = Gen.Int[-1, 6];

    private static Gen<(Slice s, string sep, StringSplitOptions o, int count)> Cases =>
        Inputs.Slice.SelectMany(s => Gen.Select(Gen.OneOf(Inputs.NeedleFor(s), Gen.Const(","), Gen.Const(" ")), Options, Count)
            .Select(t => (s, t.Item1, t.Item2, t.Item3)));

    private static string[] Strings(Stringlet[] parts) => parts.Select(p => p.ToString()).ToArray();

    private static string[] Strings(IEnumerable<Stringlet> parts) => parts.Select(p => p.ToString()).ToArray();

    /// <summary>
    /// Splitting at characters and at white-space, with and without empty pieces and a count, at the lengths and counts around
    /// which .NET Framework changes its method, with separators close together and more than 32 characters apart.
    /// </summary>
    [Test]
    public void SplittingAtCharactersMatchesStringAtEveryCutoff()
    {
        var random = new Random(9);
        char[]?[] separators = [[','], [',', ';'], [',', ';', ' '], [',', ';', ' ', 'b'], null, []];
        const string whiteSpace = " \t\n\r\v\f\u0085\u00A0\u1680\u2000\u2028\u3000";
        foreach (int length in new[] { 0, 1, 2, 5, 31, 32, 33, 34, 71, 72, 73, 127, 128, 129, 255, 256, 257, 600 })
        {
            for (int round = 0; round < 12; round++)
            {
                int gap = round % 4 == 0 ? 1 : round % 4 == 1 ? 3 : round % 4 == 2 ? 40 : 1000;
                var chars = new char[length];
                for (int i = 0; i < length; i++)
                {
                    chars[i] = random.Next(gap) != 0 ? (char)('a' + random.Next(26)) : random.Next(2) == 0 ? ",;~!\u200B"[random.Next(5)] : whiteSpace[random.Next(whiteSpace.Length)];
                }
                string text = new(chars);
                var view = new Stringlet(", " + text + " ,", 2, length);
                foreach (char[]? separator in separators)
                {
                    foreach (int count in new[] { 0, 1, 2, 3, 15, 16, 17, int.MaxValue })
                    {
                        foreach (StringSplitOptions o in new[] { StringSplitOptions.None, StringSplitOptions.RemoveEmptyEntries })
                        {
                            Diff.Same(() => text.Split(separator, count, o), () => Strings(view.Split(separator, count, o)), () => $"{Slice.Escape(text)}: {separator?.Length} characters, {count}, {o}");
                            if (separator is { Length: 1 }) Diff.Same(() => text.Split(separator, count, o), () => Strings(view.Split(separator[0], count, o)), () => $"{Slice.Escape(text)}: a character, {count}, {o}");
                        }
                    }
                }
                Diff.Same(() => text.Split(), () => Strings(view.Split()), () => $"{Slice.Escape(text)}: Split()");
            }
        }
    }

    /// <summary>
    /// Splitting at several strings, of which some overlap, begin alike, are empty or null, or have first characters 64 apart
    /// (which one test of the .NET Framework build doesn't tell apart). The view ends in the middle of a separator.
    /// </summary>
    [Test]
    public void SplittingAtSeveralStringsMatchesString()
    {
        string?[][] separators = [["ab"], ["ab", "a"], ["a", "ab"], ["b,", ",", "ab"], ["", null, "aa"], [null], [""], ["\u0061b", "!"], ["\u00E1", "\u0121"], ["aba", "ba", "\r\n", "\n"]];
        var random = new Random(5);
        const string alphabet = "aaabbb,,!\u00E1\u0121\r\n";
        for (int round = 0; round < 3000; round++)
        {
            var chars = new char[random.Next(0, round % 100 == 0 ? 1000 : round % 10 == 0 ? 120 : 12)];
            for (int i = 0; i < chars.Length; i++) chars[i] = alphabet[random.Next(alphabet.Length)];
            string text = new(chars);
            foreach (string?[] separator in separators)
            {
                var view = new Stringlet("a" + text + "b,ab", 1, text.Length);
                string[] expected = text.Split(separator!, StringSplitOptions.None);
                string[] actual = Array.ConvertAll(view.Split(separator, StringSplitOptions.None), static piece => piece.ToString());
                if (!expected.AsSpan().SequenceEqual(actual)) throw new DiffException($"{Slice.Escape(text)} at {string.Join(" | ", separator.Select(x => x is null ? "null" : Slice.Escape(x)))}");
            }
        }
    }

    /// <summary>
    /// Long, separator-dense views: exercises the vectorized separator scan across block boundaries and its scalar tail,
    /// and growth past the stack buffer (more than 128 separators).
    /// </summary>
    [Test]
    public void LongInputsMatchString()
    {
        Gen<string> text = Gen.OneOf(
            Gen.String[Gen.Char[",ab"], 0, 90],
            Gen.String[Gen.Char[",a"], 120, 400],
            Gen.String[Gen.Char[", \u00e9"], 0, 70],
            // Random-length segments: long separator-free gaps next to adjacent separators.
            Gen.Select(Gen.String[Gen.Char["ab "], 0, 40].Array[0, 12], Gen.OneOf(Gen.Const(","), Gen.Const(",,"), Gen.Const(", ")))
                .Select(t => string.Join(t.Item2, t.Item1)));
        Gen.Select(text, Gen.Int[0, 5], Gen.Int[0, 5], Options, Gen.OneOf(Gen.Const(int.MaxValue), Gen.Int[2, 200])).Sample(t =>
        {
            (string str, int cutStart, int cutEnd, StringSplitOptions o, int count) = t;
            int start = Math.Min(cutStart, str.Length);
            int length = Math.Max(0, str.Length - start - cutEnd);
            var view = new Stringlet(str, start, length);
            string sub = str.Substring(start, length);
            string label = $"\"{sub}\" (len {length})";
            Diff.Same(() => sub.Split(new[] { ',' }, count, o), () => Strings(view.Split(',', count, o)), () => $"{label}.Split(',', {count}, {o})");
            Diff.Same(() => sub.Split(new[] { ',' }, count, o), () => Strings(view.EnumerateSplit(',', count, o)), () => $"{label}.EnumerateSplit(',', {count}, {o})");
            Diff.Same(() => sub.Split(new[] { ',', ' ' }, count, o), () => Strings(view.Split(new[] { ',', ' ' }, count, o)), () => $"{label}.Split([',', ' '], {count}, {o})");
            Diff.Same(() => sub.Split(new[] { ",," }, count, o), () => Strings(view.Split(",,", count, o)), () => $"{label}.Split(\",,\", {count}, {o})");
            Diff.Same(() => sub.Split((char[]?)null, count, o), () => Strings(view.Split((char[]?)null, count, o)), () => $"{label}.Split(null, {count}, {o})");
        });
    }

    /// <summary>
    /// Split without options or a count, which .NET Framework runs on the pinned string, and from 40 characters on after counting the
    /// separators in vectors: every length up to 59 and some longer ones, texts with many, few and no separators, and characters just outside the view that would complete a separator.
    /// </summary>
    [Test]
    public void SplitWithoutOptionsMatchesString()
    {
        string[] patterns = { ",", "a", ", ", "ab, cd,, ", "a,,b", " ,;", ",,,", "\u00E9\u4E2D,\uD83D\uDE00 " };
        foreach (string pattern in patterns)
        {
            string filler = string.Concat(Enumerable.Repeat(pattern, 180));
            foreach (int length in Enumerable.Range(0, 60).Concat([70, 71, 72, 73, 128, 169]))
            {
                for (int start = 0; start <= 2; start++)
                {
                    var view = new Stringlet(filler, start, length);
                    string sub = filler.Substring(start, length);
                    string label = $"\"{sub}\"";
                    Diff.Same(() => sub.Split(','), () => Strings(view.Split(',')), () => $"{label}.Split(',')");
                    foreach (string set in new[] { ",", ", ", ",,", " ,;", ", ;a" })
                    {
                        Diff.Same(() => sub.Split(set.ToCharArray()), () => Strings(view.Split(set.ToCharArray())), () => $"{label}.Split(any of \"{set}\")");
                    }
                    foreach (string separator in new[] { ",", ", ", ",,", ",,,", "ab,", filler.Substring(start, length + 1), "" })
                    {
                        Diff.Same(() => sub.Split(new[] { separator }, StringSplitOptions.None),
                            () => Strings(view.Split(new Stringlet("<" + separator + ">", 1, separator.Length))), () => $"{label}.Split(\"{separator}\")");
                    }
                }
            }
        }
    }

    /// <summary>
    /// Separators at random distances, on average on both sides of where .NET Framework goes from a loop to IndexOf. Every character
    /// next to the view is a separator, and so are more characters than one vector lane can count.
    /// </summary>
    [Test]
    public async Task SplitLongerTextMatchesString()
    {
        var random = new Random(17);
        char[][] sets = [[','], [',', ';'], [',', ';', '\uFFFF'], [',', ',', ';']];
        for (int round = 0; round < 1500; round++)
        {
            int length = random.Next(35, 700), gap = random.Next(1, 40);
            var chars = new char[length];
            for (int i = 0; i < length; i++) chars[i] = random.Next(gap) == 0 ? ",;\uFFFF"[random.Next(3)] : "ab\0\u012C"[random.Next(4)];
            string text = new(chars);
            var view = new Stringlet(",;" + text + ";,", 2, length);
            foreach (char[] set in sets)
            {
                Diff.Same(() => text.Split(set), () => Strings(view.Split(set)), () => $"{Slice.Escape(text)}: {set.Length} characters");
            }
            Diff.Same(() => text.Split(','), () => Strings(view.Split(',')), () => $"{Slice.Escape(text)}: a character");
            foreach (string pair in new[] { ",;", ",,", ";a", "a\0" })
            {
                Diff.Same(() => text.Split(new[] { pair }, StringSplitOptions.None), () => Strings(view.Split((Stringlet)pair)), () => $"{Slice.Escape(text)}: {Slice.Escape(pair)}");
            }
        }

        const int many = 65535 * 16 + 100;
        Stringlet[] pieces = new Stringlet(new string(',', many)).Split(',', ';');
        await Assert.That(pieces.Length).IsEqualTo(many + 1);
        await Assert.That(pieces.All(p => p.Length == 0)).IsTrue();
        pieces = new Stringlet(string.Concat(Enumerable.Repeat(",;", many))).Split((Stringlet)",;");
        await Assert.That(pieces.Length).IsEqualTo(many + 1);
    }

    /// <summary>
    /// Splitting once at the first and last occurrence, around the length from which .NET Framework searches in vectors, in text with
    /// many beginnings of a separator, and with a separator just outside the view.
    /// </summary>
    [Test]
    public void SplitOnceFindsWhatStringFinds()
    {
        var random = new Random(29);
        for (int round = 0; round < 3000; round++)
        {
            int length = random.Next(0, 45), letters = random.Next(2, 6);
            var chars = new char[length];
            for (int i = 0; i < length; i++) chars[i] = "=>ab\uFFFF"[random.Next(letters)];
            string text = new(chars);
            foreach (string separator in new[] { "=", "=>", "==", "=>a", "a\uFFFF", "", new string('=', 21) })
            {
                var view = new Stringlet(">" + text + separator, 1, length);
                Stringlet part = new Stringlet("=" + separator + ">", 1, separator.Length);
                Diff.Same(
                    () => At(text, text.IndexOf(separator, StringComparison.Ordinal), separator.Length),
                    () => (view.TrySplitFirst(part, out Stringlet before, out Stringlet after), before.ToString(), after.ToString()),
                    () => $"{Slice.Escape(text)}: first {Slice.Escape(separator)}");
                Diff.Same(
                    () => At(text, separator.Length == 0 ? text.Length : text.LastIndexOf(separator, StringComparison.Ordinal), separator.Length),
                    () => (view.TrySplitLast(part, out Stringlet before, out Stringlet after), before.ToString(), after.ToString()),
                    () => $"{Slice.Escape(text)}: last {Slice.Escape(separator)}");
            }
        }

        static (bool, string, string) At(string text, int index, int length) =>
            index < 0 ? (false, text, "") : (true, text.Substring(0, index), text.Substring(index + length));
    }

    /// <summary>
    /// Split without empty pieces: runs of separators at the start, at the end and across vector ends, and text of separators alone.
    /// </summary>
    [Test]
    public async Task SplitWithoutEmptyPiecesMatchesString()
    {
        const StringSplitOptions options = StringSplitOptions.RemoveEmptyEntries;
        var random = new Random(23);
        char[][] sets = [[','], [',', ';'], [',', ';', '\uFFFF'], [',', ',', ';']];
        for (int round = 0; round < 3000; round++)
        {
            int length = random.Next(0, round % 4 == 0 ? 400 : 60), gap = random.Next(1, 30), run = random.Next(1, 20);
            var chars = new char[length];
            bool separators = false;
            for (int i = 0; i < length; i++)
            {
                if (random.Next(separators ? run : gap) == 0) separators = !separators;
                chars[i] = separators ? ",;\uFFFF"[random.Next(3)] : "ab\0\u012C"[random.Next(4)];
            }
            string text = new(chars);
            var view = new Stringlet("a," + text + ",a", 2, length); // what is outside the view must not count
            foreach (char[] set in sets)
            {
                Diff.Same(() => text.Split(set, options), () => Strings(view.Split(set, options)), () => $"{Slice.Escape(text)}: {set.Length} characters");
            }
            foreach (string separator in new[] { ",", ",;", ",,", ",;\uFFFF", "a\0" })
            {
                Diff.Same(() => text.Split(new[] { separator }, options), () => Strings(view.Split((Stringlet)separator, options)), () => $"{Slice.Escape(text)}: {Slice.Escape(separator)}");
            }
        }

        const int many = 65535 * 16 + 100;
        await Assert.That(new Stringlet(new string(',', many)).Split([',', ';'], options).Length).IsEqualTo(0);
        await Assert.That(new Stringlet(string.Concat(Enumerable.Repeat("a,", many))).Split([',', ';'], options).Length).IsEqualTo(many);
    }

    /// <summary>
    /// EnumerateSplit, which .NET Framework runs on the pinned string for the first 64 or 128 characters of each search and
    /// then with IndexOf: a separator at every distance around those limits, as the first one and as a later one, and
    /// characters just outside the view that would complete a separator.
    /// </summary>
    [Test]
    public void EnumerateSplitFindsSeparatorsAtEveryDistance()
    {
        int[] gaps = Enumerable.Range(0, 12).Concat(Enumerable.Range(60, 10)).Concat(Enumerable.Range(124, 10)).Concat([200]).ToArray();
        foreach (string separator in new[] { ",", ", ", ",;", "<=>", "\u4E2D" })
        {
            foreach (int first in gaps)
            {
                foreach (int second in gaps)
                {
                    // The near misses share the separator's first character, so the search has to go on past them.
                    string miss = separator.Length > 1 && second > 1 ? separator[0] + "x" : "";
                    string sub = new string('a', first) + separator + miss + new string('b', second - miss.Length) + separator + "c" + separator[0];
                    var view = new Stringlet(separator[0] + sub + separator, 1, sub.Length);
                    string label = $"gaps {first} and {second}, separator \"{separator}\"";
                    char[] any = [separator[0], ';'], anyOfThree = [';', 'c', separator[0]];
                    foreach (StringSplitOptions o in new[] { StringSplitOptions.None, StringSplitOptions.RemoveEmptyEntries })
                    {
                        Diff.Same(() => sub.Split([separator[0]], o), () => Strings(view.EnumerateSplit(separator[0], o)), () => $"{label}: char, {o}");
                        Diff.Same(() => sub.Split([separator[0]], 2, o), () => Strings(view.EnumerateSplit(separator[0], 2, o)), () => $"{label}: char, at most 2, {o}");
                        Diff.Same(() => sub.Split(any, o), () => Strings(view.EnumerateSplit(any, o)), () => $"{label}: two characters, {o}");
                        Diff.Same(() => sub.Split(anyOfThree, o), () => Strings(view.EnumerateSplit(anyOfThree, o)), () => $"{label}: three characters, {o}");
                        Diff.Same(() => sub.Split(new[] { separator }, o), () => Strings(view.EnumerateSplit(separator, o)), () => $"{label}: string, {o}");
                    }
                }
            }
        }
    }

    /// <summary>
    /// EnumerateLines and ReplaceLineEndings against a plain loop: every character that ends a line, and its neighbours that
    /// don't, at every position of short texts in several scripts, with a line feed or a carriage return just outside the view.
    /// .NET Framework tests four characters at a time with bit arithmetic, which must not take one for another.
    /// </summary>
    [Test]
    public void LineEndingsAtEveryPositionMatchAPlainLoop()
    {
        const string Ends = "\n\f\r\u0085\u2028\u2029", Near = "\0\t\v\u000E\u007F\u0080\u0084\u0086\u2027\u202A\u7FFF\u8000\u8085\uFFFF";
        foreach (char fill in "x \u00E9\u0430\u3042\u4E2D\uD83D")
        {
            for (int length = 1; length <= 11; length++)
            {
                for (int at = 0; at < length; at++)
                {
                    foreach (char c in Ends + Near)
                    {
                        foreach (char after in new[] { fill, '\n', '\r', '\v' })
                        {
                            char[] chars = new string(fill, length).ToCharArray();
                            chars[at] = c;
                            if (at + 1 < length) chars[at + 1] = after;
                            string text = new(chars);
                            var view = new Stringlet("\r" + text + "\n", 1, length);
                            List<string> lines = [];
                            foreach (string newLine in new[] { "\r\n", "\n", "\r", "", " <> " })
                            {
                                lines.Clear();
                                int start = 0;
                                for (int i = 0; i < length; i++)
                                {
                                    if (Ends.IndexOf(text[i]) < 0) continue;
                                    lines.Add(text.Substring(start, i - start));
                                    if (text[i] == '\r' && i + 1 < length && text[i + 1] == '\n') i++;
                                    start = i + 1;
                                }
                                lines.Add(text.Substring(start));
                                Stringlet replaced = view.ReplaceLineEndings(newLine);
                                string expected = string.Join(newLine, lines);
                                if (replaced.ToString() != expected) throw new DiffException($"{Slice.Escape(text)}.ReplaceLineEndings({Slice.Escape(newLine)}) gave {Slice.Escape(replaced.ToString())}");
                                if (expected == text && !ReferenceEquals(replaced.OriginalString, view.OriginalString)) throw new DiffException($"{Slice.Escape(text)}.ReplaceLineEndings({Slice.Escape(newLine)}) copied unchanged text");
                            }
                            if (!Strings(view.EnumerateLines()).SequenceEqual(lines)) throw new DiffException($"EnumerateLines({Slice.Escape(text)})");
                        }
                    }
                }
            }
        }
    }

    [Test]
    public async Task CharSeparators()
    {
        Cases.Sample(t =>
        {
            (Slice s, string sep, StringSplitOptions o, int count) = t;
            char c = sep.Length > 0 ? sep[0] : ',';
            char[] any = sep.ToCharArray();
            char[]? anyOrNull = any.Length == 0 ? null : any;
            Diff.Same(() => s.Str.Split(new[] { c }, o), () => Strings(s.View.Split(c, o)), () => $"{s}.Split('{c}', {o})");
            Diff.Same(() => s.Str.Split(new[] { c }, count, o), () => Strings(s.View.Split(c, count, o)), () => $"{s}.Split('{c}', {count}, {o})");
            Diff.Same(() => s.Str.Split(any), () => Strings(s.View.Split(any)), () => $"{s}.Split({Slice.Escape(sep)})");
            Diff.Same(() => s.Str.Split(anyOrNull, count), () => Strings(s.View.Split(anyOrNull, count)), () => $"{s}.Split({Slice.Escape(sep)}, {count})");
            Diff.Same(() => s.Str.Split(anyOrNull, o), () => Strings(s.View.Split(anyOrNull, o)), () => $"{s}.Split({Slice.Escape(sep)}, {o})");
            Diff.Same(() => s.Str.Split(anyOrNull, count, o), () => Strings(s.View.Split(anyOrNull, count, o)), () => $"{s}.Split({Slice.Escape(sep)}, {count}, {o})");
            Diff.Same(() => s.Str.Split(anyOrNull, count, o), () => Strings(s.View.EnumerateSplit(anyOrNull, count, o)), () => $"{s}.EnumerateSplit({Slice.Escape(sep)}, {count}, {o})");
#if !NETFRAMEWORK
            Diff.Same(() => s.Str.Split(c, count, o), () => Strings(s.View.Split(c, count, o)), () => $"{s}.Split('{c}', {count}, {o}) [char overload]");
#endif
        }, iter: 1500);
        await Task.CompletedTask;
    }

    [Test]
    public async Task StringSeparators()
    {
        Cases.Sample(t =>
        {
            (Slice s, string sep, StringSplitOptions o, int count) = t;
            string?[] many = { sep, ",", "" , null };
            Diff.Same(() => s.Str.Split(new[] { sep }, o), () => Strings(s.View.Split(sep, o)), () => $"{s}.Split({Slice.Escape(sep)}, {o})");
            Diff.Same(() => s.Str.Split(new[] { sep }, count, o), () => Strings(s.View.Split(sep, count, o)), () => $"{s}.Split({Slice.Escape(sep)}, {count}, {o})");
            Diff.Same(() => s.Str.Split(many!, o), () => Strings(s.View.Split(many, o)), () => $"{s}.Split([{Slice.Escape(sep)}, \",\", \"\", null], {o})");
            Diff.Same(() => s.Str.Split(many!, count, o), () => Strings(s.View.Split(many, count, o)), () => $"{s}.Split([...], {count}, {o})");
            Diff.Same(() => s.Str.Split((string[]?)null, count, o), () => Strings(s.View.Split((string[]?)null, count, o)), () => $"{s}.Split(null, {count}, {o})");
            Diff.Same(() => s.Str.Split(many!, count, o), () => Strings(s.View.EnumerateSplit(many, count, o)), () => $"{s}.EnumerateSplit([...], {count}, {o})");
#if !NETFRAMEWORK
            Diff.Same(() => s.Str.Split(sep, count, o), () => Strings(s.View.Split(sep, count, o)), () => $"{s}.Split({Slice.Escape(sep)}, {count}, {o}) [string overload]");
            Diff.Same(() => s.Str.Split(sep, count, o), () => Strings(s.View.EnumerateSplit(sep, count, o)), () => $"{s}.EnumerateSplit({Slice.Escape(sep)}, {count}, {o})");
#endif
        }, iter: 1500);
        await Task.CompletedTask;
    }

    [Test]
    public async Task InvalidArguments()
    {
        Stringlet s = "a,b";
        await Assert.That(() => s.Split(',', -1)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => s.Split(',', (StringSplitOptions)4)).Throws<ArgumentException>();
        await Assert.That(() => s.EnumerateSplit(',', (StringSplitOptions)8)).Throws<ArgumentException>();
    }

    [Test]
    public async Task TrimEntriesOnEveryTarget()
    {
        Stringlet csv = new("[ a , ,b ,  ]", 1, 11);
        await Assert.That(Strings(csv.Split(',', TrimEntries))).IsEquivalentTo(new[] { "a", "", "b", "" });
        await Assert.That(Strings(csv.Split(',', TrimEntries | StringSplitOptions.RemoveEmptyEntries))).IsEquivalentTo(new[] { "a", "b" });
        await Assert.That(Strings(csv.Split(',', 2, TrimEntries))).IsEquivalentTo(new[] { "a", ",b ,"});
    }

    [Test]
    public async Task PiecesShareTheSource()
    {
        var src = "x,y,z";
        Stringlet[] parts = new Stringlet(src).Split(',');
        await Assert.That(parts.Length).IsEqualTo(3);
        await Assert.That(parts.All(p => ReferenceEquals(p.OriginalString, src))).IsTrue();
        await Assert.That(parts[2].Start).IsEqualTo(4);
        Stringlet[] whole = new Stringlet(src).Split(';');
        await Assert.That(ReferenceEquals(whole[0].OriginalString, src)).IsTrue();
        await Assert.That(default(Stringlet).Split(',')[0].IsNull).IsFalse();
    }

    [Test]
    public async Task LinesMatchStringReader()
    {
        Gen.Select(Inputs.Slice, Gen.String[Gen.Char["ab\r\n\f\u0085\u2028\u2029"], 0, 12]).Sample(t =>
        {
            (Slice s, string lines) = t;
            foreach (string text in new[] { s.Str, lines })
            {
                var view = new Stringlet("<" + text + ">", 1, text.Length);
#if NET6_0_OR_GREATER
                var expected = new List<string>();
                foreach (ReadOnlySpan<char> line in text.AsSpan().EnumerateLines()) expected.Add(line.ToString());
                Diff.Same(() => expected.ToArray(), () => Strings(view.EnumerateLines()), () => $"EnumerateLines({Slice.Escape(text)})");
#else
                string[] expected = System.Text.RegularExpressions.Regex.Split(text, "\r\n|[\r\n\f\u0085\u2028\u2029]");
                Diff.Same(() => expected, () => Strings(view.EnumerateLines()), () => $"EnumerateLines({Slice.Escape(text)})");
#endif
            }
        }, iter: 2000);
        await Assert.That(Strings(new Stringlet("a\r\nb\n").EnumerateLines())).IsEquivalentTo(new[] { "a", "b", "" });
        await Assert.That(Strings(default(Stringlet).EnumerateLines())).IsEquivalentTo(new[] { "" });
    }

    [Test]
    public async Task ShortTextWithTwoOrThreeSeparatorsSplitsLikeString()
    {
        // Both sides of the no-separator check (16 characters on .NET 8 and later), with no separator, one inside, and
        // one at either end.
        foreach (char[] separators in new[] { new[] { ' ', ',' }, new[] { ' ', ',', ';' } })
        {
            for (int length = 1; length <= 24; length++)
            {
                string plain = new string('x', length);
                foreach (string text in new[] { plain, ";" + plain, plain.Substring(1) + ",", plain.Insert(length / 2, " ") })
                {
                    var view = new Stringlet("<" + text + ">", 1, text.Length);
                    string[] expected = text.Split(separators);
                    Stringlet[] actual = view.Split(separators);
                    await Assert.That(Array.ConvertAll(actual, p => p.ToString())).IsEquivalentTo(expected).Because(text);
                    if (expected.Length == 1) await Assert.That(ReferenceEquals(actual[0].OriginalString, view.OriginalString)).IsTrue();
                }
            }
        }
    }

    [Test]
    public async Task ShortTextWithAStringSeparatorSplitsLikeString()
    {
        // Both sides of the no-separator check (16 characters on .NET 8 and later), with no separator, a partial one,
        // one inside, and one at either end.
        for (int length = 1; length <= 24; length++)
        {
            string plain = new string('x', length);
            foreach (string text in new[] { plain, ", " + plain, plain + ",", plain.Substring(1) + ", ", plain.Insert(length / 2, ", ") })
            {
                var view = new Stringlet("<" + text + ">", 1, text.Length);
                string[] expected = text.Split(new[] { ", " }, StringSplitOptions.None);
                Stringlet[] actual = view.Split(", ");
                await Assert.That(Array.ConvertAll(actual, p => p.ToString())).IsEquivalentTo(expected).Because(text);
            }
        }
    }

    [Test]
    public async Task ShortTextWithACharSeparatorSplitsLikeString()
    {
        // Both sides of the no-separator check (16 characters on .NET 8 and later).
        for (int length = 1; length <= 24; length++)
        {
            string plain = new string('x', length);
            foreach (string text in new[] { plain, " " + plain, plain + " ", plain.Insert(length / 2, " ") })
            {
                var view = new Stringlet("<" + text + ">", 1, text.Length);
                await Assert.That(Array.ConvertAll(view.Split(' '), p => p.ToString())).IsEquivalentTo(text.Split(' ')).Because(text);
            }
        }
    }

    /// <summary>The enumerators keep the current piece as numbers: outside the pieces they must give the null state.</summary>
    [Test]
    public async Task CurrentOfTheEnumeratorsIsNullStateOutsideThePieces()
    {
        foreach (string text in new[] { "ab,cd", "ab", "" })
        {
            Stringlet view = new("<" + text + ">", 1, text.Length);
            foreach (SplitEnumerable pieces in new[]
            {
                view.EnumerateSplit(','), view.EnumerateSplit(','.ToString()), view.EnumerateSplit(',', 5), view.EnumerateSplit(',', StringSplitOptions.RemoveEmptyEntries),
                view.EnumerateSplit((char[]?)null), view.EnumerateSplit(new[] { ',', ';', '.', ':', '-' }),
            })
            {
                SplitEnumerator e = pieces.GetEnumerator();
                await Assert.That(e.Current.IsNull).IsTrue();
                while (e.MoveNext()) await Assert.That(ReferenceEquals(e.Current.OriginalString, view.OriginalString)).IsTrue();
                await Assert.That(e.Current.IsNull).IsTrue();
                await Assert.That(e.MoveNext()).IsFalse();
                await Assert.That(e.Current.IsNull).IsTrue();
            }

            LineEnumerator lines = view.EnumerateLines().GetEnumerator();
            await Assert.That(lines.Current.Length).IsEqualTo(0);
            await Assert.That(lines.MoveNext()).IsTrue();
            await Assert.That(lines.Current.ToString()).IsEqualTo(text);
            await Assert.That(lines.MoveNext()).IsFalse();
            await Assert.That(lines.Current.IsNull).IsTrue();
        }

        // A source in the null state has one piece, which isn't.
        SplitEnumerator none = default(Stringlet).EnumerateSplit(',').GetEnumerator();
        await Assert.That(none.MoveNext()).IsTrue();
        await Assert.That(none.Current.IsNull).IsFalse();
        await Assert.That(none.Current.Length).IsEqualTo(0);
    }

    /// <summary>.NET Framework tests for white-space itself: every character, as a separator and trimmed.</summary>
    [Test]
    public void EnumerateSplitKnowsEveryWhiteSpaceCharacter()
    {
        for (int c = 0; c <= char.MaxValue; c++)
        {
            char ch = (char)c;
            string text = $"a{ch}{ch}b{ch}";
            if (!Strings(new Stringlet("x" + text + "x", 1, text.Length).EnumerateSplit((char[]?)null)).SequenceEqual(text.Split((char[]?)null)))
            {
                throw new InvalidOperationException($"white-space U+{c:X4}");
            }
            string[] trimmed = $"{ch}a,{ch},b{ch}".Split(',').Select(s => s.Trim()).ToArray();
            if (!Strings(new Stringlet($"{ch}a,{ch},b{ch}").EnumerateSplit(',', (StringSplitOptions)2)).SequenceEqual(trimmed)) // TrimEntries
            {
                if (ch != ',') throw new InvalidOperationException($"trimmed U+{c:X4}");
            }
        }
    }
}
