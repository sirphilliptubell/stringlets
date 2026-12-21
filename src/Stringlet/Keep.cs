using System;

namespace Stringlets;

/// <summary>
/// Which delimiters <see cref="Stringlet.Between(char, char, Keep)"/>, <c>TryBetween</c> and <c>EnumerateBetween</c>
/// keep in their results. <see cref="None"/>, the default, returns only the text between them.
/// </summary>
/// <example>
/// <code>
/// Stringlet call = "f(x)";
/// Console.WriteLine(call.Between('(', ')', Keep.None)); // x
/// Console.WriteLine(call.Between('(', ')', Keep.Left)); // (x
/// Console.WriteLine(call.Between('(', ')', Keep.Both)); // (x)
/// </code>
/// </example>
[Flags]
public enum Keep : byte
{
    /// <summary>Keep neither delimiter: only the text between them.</summary>
    None = 0,

    /// <summary>Keep the left delimiter: the result starts where it starts.</summary>
    Left = 1,

    /// <summary>Keep the right delimiter: the result ends where it ends.</summary>
    Right = 2,

    /// <summary>Keep both delimiters.</summary>
    Both = Left | Right,
}
