using System;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;

namespace Stringlets;

/// <summary>
/// SipHash (Jean-Philippe Aumasson and Daniel J. Bernstein), written from the paper and the public-domain (CC0)
/// reference implementation at https://github.com/veorq/SipHash. The round counts are parameters: the dictionary
/// uses SipHash-1-3, and the tests check SipHash-2-4 against the reference's published vectors. It is the randomized
/// hash on runtimes without one of their own (.NET Framework); compiled on every target so tests can check it.
/// </summary>
internal static class SipHash
{
    /// <summary>A 128-bit key drawn once per process from a cryptographically secure source.</summary>
    internal static readonly ulong ProcessKey0;

    /// <inheritdoc cref="ProcessKey0"/>
    internal static readonly ulong ProcessKey1;

    static SipHash()
    {
        byte[] key = new byte[16];
        using (RandomNumberGenerator rng = RandomNumberGenerator.Create()) rng.GetBytes(key);
        ProcessKey0 = BitConverter.ToUInt64(key, 0);
        ProcessKey1 = BitConverter.ToUInt64(key, 8);
    }

    /// <summary>SipHash-c-d of <paramref name="data"/> with the given key; the reference definition, over bytes.</summary>
    internal static ulong Hash(ReadOnlySpan<byte> data, ulong k0, ulong k1, int cRounds, int dRounds)
    {
        var s = new State(k0, k1);
        int whole = data.Length & ~7;
        for (int i = 0; i < whole; i += 8)
        {
            ulong m = 0;
            for (int b = 7; b >= 0; b--) m = (m << 8) | data[i + b];
            s.Compress(m, cRounds);
        }
        ulong last = (ulong)(data.Length & 0xFF) << 56;
        for (int b = data.Length - 1; b >= whole; b--) last |= (ulong)data[b] << (8 * (b - whole));
        return s.Finish(last, cRounds, dRounds);
    }

    /// <summary>
    /// SipHash-1-3 of the UTF-16 (little-endian) bytes of <paramref name="text"/>, with each char passed through
    /// upper-casing first when <paramref name="upperInvariant"/>; equal to <see cref="Hash"/> over those bytes.
    /// </summary>
    internal static ulong Hash13(ReadOnlySpan<char> text, bool upperInvariant, ulong k0, ulong k1)
    {
        var s = new State(k0, k1);
        int whole = text.Length & ~3;
        for (int i = 0; i < whole; i += 4)
        {
            ulong m = Map(text[i], upperInvariant)
                | ((ulong)Map(text[i + 1], upperInvariant) << 16)
                | ((ulong)Map(text[i + 2], upperInvariant) << 32)
                | ((ulong)Map(text[i + 3], upperInvariant) << 48);
            s.Compress(m, 1);
        }
        // Each char is 2 bytes; the byte length is what the final block carries.
        ulong last = (ulong)((text.Length * 2) & 0xFF) << 56;
        for (int i = whole; i < text.Length; i++) last |= (ulong)Map(text[i], upperInvariant) << (16 * (i - whole));
        return s.Finish(last, 1, 3);
    }

    /// <summary>Upper-cases by <c>char.ToUpperInvariant</c>, with an ASCII fast path that gives the same result.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static char Map(char c, bool upperInvariant)
    {
        if (!upperInvariant) return c;
        if (c < 0x80) return (uint)(c - 'a') <= 'z' - 'a' ? (char)(c & ~0x20) : c;
        return char.ToUpperInvariant(c);
    }

    private struct State
    {
        private ulong _v0, _v1, _v2, _v3;

        public State(ulong k0, ulong k1)
        {
            _v0 = k0 ^ 0x736f6d6570736575UL;
            _v1 = k1 ^ 0x646f72616e646f6dUL;
            _v2 = k0 ^ 0x6c7967656e657261UL;
            _v3 = k1 ^ 0x7465646279746573UL;
        }

        public void Compress(ulong m, int rounds)
        {
            _v3 ^= m;
            for (int r = 0; r < rounds; r++) Round();
            _v0 ^= m;
        }

        public ulong Finish(ulong last, int cRounds, int dRounds)
        {
            Compress(last, cRounds);
            _v2 ^= 0xFF;
            for (int r = 0; r < dRounds; r++) Round();
            return _v0 ^ _v1 ^ _v2 ^ _v3;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void Round()
        {
            unchecked
            {
                _v0 += _v1; _v1 = Rotl(_v1, 13); _v1 ^= _v0; _v0 = Rotl(_v0, 32);
                _v2 += _v3; _v3 = Rotl(_v3, 16); _v3 ^= _v2;
                _v0 += _v3; _v3 = Rotl(_v3, 21); _v3 ^= _v0;
                _v2 += _v1; _v1 = Rotl(_v1, 17); _v1 ^= _v2; _v2 = Rotl(_v2, 32);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ulong Rotl(ulong x, int b) => (x << b) | (x >> (64 - b));
    }
}
