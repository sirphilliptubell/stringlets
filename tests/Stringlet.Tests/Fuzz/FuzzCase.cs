using System.Globalization;
using System.Text;

namespace Stringlets.Tests;

/// <summary>A text as a string and as a view into a longer string, or null as both.</summary>
internal sealed record FuzzText(string? Text, string Before = "", string After = "")
{
    private readonly string _source = Before + Text + After;

    /// <summary>Set for a view into another text's source, so that code comparing references takes part.</summary>
    public Stringlet? Shared { get; init; }

    public Stringlet View => Shared ?? (Text is null ? default : new Stringlet(_source, Before.Length, Text.Length));

    public override string ToString() => Text is null ? "null" : $"{Slice.Escape(Text)} between {Slice.Escape(Before)} and {Slice.Escape(After)}{(Shared is null ? "" : ", in the source of the text")}";
}

/// <summary>The arguments of an operation. S, O, N and R are strings; SV, OV, NV and RV the same as views.</summary>
internal sealed record FuzzCase
{
    /// <summary>What the operation is called on.</summary>
    public FuzzText Text { get; init; } = new("");

    /// <summary>Something to compare with, often almost the same text.</summary>
    public FuzzText Other { get; init; } = new("");

    /// <summary>Something to search for, usually short and often there.</summary>
    public FuzzText Needle { get; init; } = new("");

    public FuzzText Replacement { get; init; } = new("");

    public char C { get; init; }

    public char D { get; init; }

    public char[] Set { get; init; } = [];

    public string?[] Separators { get; init; } = [];

    /// <summary>A position in the text; rarely just outside it.</summary>
    public int I { get; init; }

    /// <summary>A position in the other text.</summary>
    public int J { get; init; }

    /// <summary>A number of characters that fits after I, or rarely doesn't.</summary>
    public int Forward { get; init; }

    /// <summary>A number of characters that fits before I (and with it), or rarely doesn't.</summary>
    public int Backward { get; init; }

    public int Count { get; init; }

    public StringComparison Comparison { get; init; }

    public bool IgnoreCase { get; init; }

    public CultureInfo? Culture { get; init; }

    public CompareOptions CompareOptions { get; init; }

    public StringSplitOptions Options { get; init; }

    public NormalizationForm Form { get; init; }

    public string S => Text.Text!;

    public string O => Other.Text!;

    public string N => Needle.Text!;

    public string R => Replacement.Text!;

    public Stringlet SV => Text.View;

    public Stringlet OV => Other.View;

    public Stringlet NV => Needle.View;

    public Stringlet RV => Replacement.View;

    public override string ToString() =>
        $"""
          text:        {Text}
          other:       {Other}
          needle:      {Needle}
          replacement: {Replacement}
          C, D, set:   {Slice.Escape(C.ToString())}, {Slice.Escape(D.ToString())}, {Slice.Escape(new string(Set))}
          separators:  {string.Join(", ", Separators.Select(Slice.Escape))}
          numbers:     I {I}, J {J}, Forward {Forward}, Backward {Backward}, Count {Count}
          options:     {Comparison}, IgnoreCase {IgnoreCase}, culture '{Culture?.Name ?? "null"}', {CompareOptions}, {Options}, {Form}
        """;
}
