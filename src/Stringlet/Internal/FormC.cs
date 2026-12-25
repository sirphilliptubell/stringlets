#if NET8_0_OR_GREATER || (STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER)
using System.Text;
using System.Threading;

namespace Stringlets;

/// <summary>
/// Normalization form C of text whose combining marks each follow one character below U+0300, as in decomposed Latin text. Such a
/// character starts a part that form C treats by itself, so the text is its pairs, one after another. The runtime says what each
/// pair becomes, once.
/// </summary>
internal static partial class FormC
{
    /// <summary>The first combining mark. All characters below it are in form C as they are, and none joins the one before it.</summary>
    internal const char FirstMark = '\u0300';

    private const int MarkCount = 0x70;

    /// <summary>In a table: not asked yet, and a pair that becomes something other than one character or itself.</summary>
    private const char Unknown = '\0', Other = '\u0001';

    /// <summary>For each mark, what it makes of each character below U+0300: one character, or the mark itself where the pair stays.</summary>
    private static readonly char[]?[] Tables = new char[]?[MarkCount];

    private static char Compose(char letter, char mark)
    {
        char[]? table = Tables[mark - FirstMark];
        if (table is not null && table[letter] is not Unknown and char known) return known;
        return Ask(letter, mark);
    }

    private static char Ask(char letter, char mark)
    {
        string pair = new([letter, mark]), normalized = pair.Normalize(NormalizationForm.FormC);
        char result = normalized.Length == 1 ? normalized[0] : normalized == pair ? mark : Other;
        char[] table = Tables[mark - FirstMark] ?? Interlocked.CompareExchange(ref Tables[mark - FirstMark], new char[FirstMark], null) ?? Tables[mark - FirstMark]!;
        table[letter] = result;
        return result;
    }
}
#endif
