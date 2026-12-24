using System;

namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary>Right-aligns the characters by padding on the left with spaces to <paramref name="totalWidth"/>. Returns this view when no padding is needed.</summary>
    public Stringlet PadLeft(int totalWidth) => PadLeft(totalWidth, ' ');

    /// <summary>Right-aligns the characters by padding on the left with <paramref name="paddingChar"/>. Returns this view when no padding is needed.</summary>
    public Stringlet PadLeft(int totalWidth, char paddingChar)
    {
        if (totalWidth < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(totalWidth));
        int count = totalWidth - _length;
        if (count <= 0) return this;
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        if (!DictionaryHashing.RuntimeHashes) return new Stringlet(PadFramework(totalWidth, paddingChar, left: true));
#endif
        string result = StringFactory.AllocateForFill(totalWidth, out Span<char> dest);
        dest.Slice(0, count).Fill(paddingChar);
        AsSpan().CopyTo(dest.Slice(count));
        return new Stringlet(result);
    }

    /// <summary>Left-aligns the characters by padding on the right with spaces to <paramref name="totalWidth"/>. Returns this view when no padding is needed.</summary>
    public Stringlet PadRight(int totalWidth) => PadRight(totalWidth, ' ');

    /// <summary>Left-aligns the characters by padding on the right with <paramref name="paddingChar"/>. Returns this view when no padding is needed.</summary>
    public Stringlet PadRight(int totalWidth, char paddingChar)
    {
        if (totalWidth < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(totalWidth));
        int count = totalWidth - _length;
        if (count <= 0) return this;
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        if (!DictionaryHashing.RuntimeHashes) return new Stringlet(PadFramework(totalWidth, paddingChar, left: false));
#endif
        string result = StringFactory.Create(totalWidth, (self: this, paddingChar), static (dest, s) =>
        {
            s.self.AsSpan().CopyTo(dest);
            dest.Slice(s.self._length).Fill(s.paddingChar);
        });
        return new Stringlet(result);
    }
}
