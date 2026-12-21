namespace Stringlets;

/// <summary>
/// A case conversion applied while text is copied: by <see cref="Stringlet.ToString(Casing)"/>,
/// <see cref="Stringlet.CopyTo(System.Span{char}, Casing)"/>, and the builders' casing appends and inserts.
/// Every value keeps the text's length.
/// </summary>
/// <remarks>
/// <see cref="Upper"/> and <see cref="Lower"/> depend on <see cref="System.Globalization.CultureInfo.CurrentCulture"/>
/// (in Turkish, "i" uppercases to "İ"). Use the invariant or ASCII values for identifiers, keys and protocol text.
/// </remarks>
/// <example>
/// <code>
/// var builder = new StringletBuilder().Append("id: ").Append("abc", Casing.UpperInvariant);
/// Console.WriteLine(builder); // id: ABC
/// </code>
/// </example>
public enum Casing : byte
{
    /// <summary>The text is copied as is.</summary>
    Unchanged = 0,

    /// <summary>Uppercase using the current culture, as it is when the call is made.</summary>
    Upper,

    /// <summary>Lowercase using the current culture, as it is when the call is made.</summary>
    Lower,

    /// <summary>Uppercase using the invariant culture, like <see cref="string.ToUpperInvariant"/>.</summary>
    UpperInvariant,

    /// <summary>Lowercase using the invariant culture, like <see cref="string.ToLowerInvariant"/>.</summary>
    LowerInvariant,

    /// <summary>Uppercase the ASCII letters a–z only; every other character is copied as is.</summary>
    UpperAscii,

    /// <summary>Lowercase the ASCII letters A–Z only; every other character is copied as is.</summary>
    LowerAscii,
}
