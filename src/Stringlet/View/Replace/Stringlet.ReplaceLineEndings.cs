using System;
using System.Buffers;
using System.Runtime.CompilerServices;

namespace Stringlets;

// ReplaceLineEndings: finds every line ending first, then writes the result once.
public readonly partial struct Stringlet
{
    private const string NewLineChars = "\r\f\u0085\u2028\u2029\n";
    private const string NewLineCharsExceptLineFeed = "\r\f\u0085\u2028\u2029";
#if NET8_0_OR_GREATER
    // Six values is past IndexOfAny's small-set fast paths; SearchValues builds its lookup once (perf-parity-round-1).
    private static readonly SearchValues<char> NewLineSearch = SearchValues.Create(NewLineChars);
    private static readonly SearchValues<char> NewLineSearchExceptLineFeed = SearchValues.Create(NewLineCharsExceptLineFeed);
#endif

    /// <summary>Replaces all newline sequences (CR, LF, CRLF, NEL, LS, FF, PS) with <see cref="Environment.NewLine"/>. Returns this view when nothing changes.</summary>
#if NET10_0_OR_GREATER
    public Stringlet ReplaceLineEndings() => ReplaceLineEndings(Environment.NewLine);
#elif STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
    public Stringlet ReplaceLineEndings() => ReplaceLineEndings(new Stringlet(Environment.NewLine));
#else
    public Stringlet ReplaceLineEndings() => ReplaceLineEndings(Environment.NewLine.AsSpan());
#endif

    /// <summary>Replaces all newline sequences (CR, LF, CRLF, NEL, LS, FF, PS) with <paramref name="replacementText"/>. Returns this view when nothing changes.</summary>
    public Stringlet ReplaceLineEndings(Stringlet replacementText)
    {
        if (replacementText._value is null) ThrowHelper.ThrowArgumentNull(nameof(replacementText));
#if NET10_0_OR_GREATER
        ReadOnlySpan<char> replacement = replacementText.AsSpan();
        int first = IndexOfNewlineChar(AsSpan(), new NewlineReplacement(replacement), out int stride);
        // The writing is a separate method: its stack buffer and finally block make a costly frame, which text with
        // nothing to replace (the usual case) should not pay for.
        return first < 0 ? this : ReplaceLineEndingsFrom(first, stride, replacement);
#elif STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        return DictionaryHashing.RuntimeHashes ? ReplaceLineEndingsSpans(replacementText) : ReplaceLineEndingsFramework(replacementText);
#else
        return ReplaceLineEndings(replacementText.AsSpan());
#endif
    }

#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
    // Out of line, so ReplaceLineEndings has no span locals for .NET Framework to clear.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private Stringlet ReplaceLineEndingsSpans(in Stringlet replacementText) => ReplaceLineEndings(replacementText.AsSpan());
#endif

#if !NET10_0_OR_GREATER
    // Before .NET 10 the parameterless overload passes the replacement as a span, not a view by value: there a 16-byte
    // view passed by value is stored in parts and read back whole, which stalls. On .NET 10 this was slower.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Stringlet ReplaceLineEndings(ReadOnlySpan<char> replacement)
    {
#if NET8_0_OR_GREATER
        // Short text without a line ending returns before anything about the replacement is worked out.
        if (_length <= ShortLine && IndexOfLineEnding(AsSpan()) < 0) return this;
#endif
        int first = IndexOfNewlineChar(AsSpan(), new NewlineReplacement(replacement), out int stride);
        // The writing is a separate method: its stack buffer and finally block make a costly frame, which text with
        // nothing to replace (the usual case) should not pay for.
        return first < 0 ? this : ReplaceLineEndingsFrom(first, stride, replacement);
    }
#endif

    private Stringlet ReplaceLineEndingsFrom(int first, int stride, ReadOnlySpan<char> replacement)
    {
        ReadOnlySpan<char> text = AsSpan();
        var kind = new NewlineReplacement(replacement);

        // Find every line ending first, then write the result once (change perf-parity-round-1).
        var breaks = new IntBuffer(stackalloc int[32]); // pairs: index of a line ending, its length
        try
        {
            long newLength = _length + replacement.Length - stride;
            breaks.Add(first);
            breaks.Add(stride);
#if NET8_0_OR_GREATER
            CollectLineEndings(text, first + stride, kind, replacement.Length, ref breaks, ref newLength);
#else
            int at = first;
            while (true)
            {
                int next = IndexOfNewlineChar(text.Slice(at + stride), kind, out int nextStride);
                if (next < 0) break;
                at += stride + next;
                stride = nextStride;
                breaks.Add(at);
                breaks.Add(stride);
                newLength += replacement.Length - stride;
            }
#endif
            if (newLength > int.MaxValue) ThrowHelper.ThrowOutOfMemory();
            if (newLength == 0) return new Stringlet(string.Empty);

            string result = StringFactory.AllocateForFill((int)newLength, out Span<char> dest);
            ReadOnlySpan<int> found = breaks.AsSpan();
            int src = 0, dst = 0;
            for (int i = 0; i < found.Length; i += 2)
            {
                int count = found[i] - src;
                text.Slice(src, count).CopyTo(dest.Slice(dst));
                dst += count;
                // The usual replacements (Environment.NewLine) are one or two characters: write those directly.
                if (replacement.Length == 2)
                {
                    dest[dst] = replacement[0];
                    dest[dst + 1] = replacement[1];
                }
                else if (replacement.Length == 1)
                {
                    dest[dst] = replacement[0];
                }
                else
                {
                    replacement.CopyTo(dest.Slice(dst));
                }
                dst += replacement.Length;
                src = found[i] + found[i + 1];
            }
            text.Slice(src).CopyTo(dest.Slice(dst));
            return new Stringlet(result);
        }
        finally
        {
            breaks.Dispose();
        }
    }

    /// <summary>
    /// What <see cref="IndexOfNewlineChar"/> may skip because replacing it changes nothing: the replacement as one
    /// character (or <c>'\0'</c>, which is no newline character, when it is not one character), and whether it is CRLF.
    /// Worked out once per call, not once per line ending.
    /// </summary>
    private readonly struct NewlineReplacement
    {
        public readonly char Single;
        public readonly bool IsCrLf;

        public NewlineReplacement(ReadOnlySpan<char> replacement)
        {
            Single = replacement.Length == 1 ? replacement[0] : '\0';
            IsCrLf = replacement.Length == 2 && replacement[0] == '\r' && replacement[1] == '\n';
        }
    }

    /// <summary>Returns the index of the first newline sequence that is not already the <paramref name="replacement"/>.</summary>
    private static int IndexOfNewlineChar(ReadOnlySpan<char> text, NewlineReplacement replacement, out int stride)
    {
        stride = 0;
        int offset = 0;
        while (true)
        {
#if NET8_0_OR_GREATER && !NET10_0_OR_GREATER
            // SearchValues takes longer to start than the comparisons take on short text.
            int idx = text.Length <= ShortLine
                ? IndexOfLineEnding(text)
                : text.IndexOfAny(replacement.Single == '\n' ? NewLineSearchExceptLineFeed : NewLineSearch);
#elif NET8_0_OR_GREATER
            int idx = text.IndexOfAny(replacement.Single == '\n' ? NewLineSearchExceptLineFeed : NewLineSearch);
#else
            int idx = replacement.Single == '\n'
                ? text.IndexOfAny(NewLineCharsExceptLineFeed.AsSpan())
                : text.IndexOfAny(NewLineChars.AsSpan());
#endif
            if ((uint)idx >= (uint)text.Length) return -1;

            offset += idx;
            stride = 1;
            char c = text[idx];
            if (c == '\r')
            {
                int nextCharIdx = idx + 1;
                if ((uint)nextCharIdx < (uint)text.Length && text[nextCharIdx] == '\n')
                {
                    stride = 2;
                    if (!replacement.IsCrLf) return offset;
                }
                else if (replacement.Single != '\r')
                {
                    return offset;
                }
            }
            else if (replacement.Single != c)
            {
                return offset;
            }

            offset += stride;
            text = text.Slice(idx + stride);
        }
    }
}
