using System;
using System.Buffers;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Stringlets;

/// <summary>
/// A mutable sequence of characters that mirrors <see cref="System.Text.StringBuilder"/> and takes
/// <see cref="Stringlet"/> values without copying them.
/// </summary>
/// <remarks>
/// Text longer than a small threshold (32 characters) that comes from a <see cref="string"/> or a
/// <see cref="Stringlet"/> is kept as a reference to its source; shorter text, characters and formatted values are
/// copied into pooled chunks. <see cref="ToString()"/> allocates the result once and copies each piece into it.
/// Referenced source strings stay alive until the builder is cleared, disposed or that text is overwritten.
/// <see cref="Clear"/> and <see cref="Dispose"/> return pooled buffers, so a reused builder allocates only its results.
/// Like <see cref="System.Text.StringBuilder"/>, an instance is not thread-safe.
/// </remarks>
/// <example>
/// <code>
/// string source = "The quick brown fox";
/// var builder = new StringletBuilder();
/// builder.Append(source.AsStringlet(4, 5)).Append(' ').Append(source.AsStringlet(16));
/// Console.WriteLine(builder); // quick fox
/// </code>
/// </example>
#if STRINGLET_UNSAFE && NET5_0_OR_GREATER
// Stack buffers here are only read where they were written, so they needn't be zeroed first (ADR 0004).
[System.Runtime.CompilerServices.SkipLocalsInit]
#endif
[DebuggerDisplay("{DebuggerDisplay,nq}")]
public sealed partial class StringletBuilder : IDisposable
{
    /// <summary>Appended text from a string longer than this many characters is referenced instead of copied.</summary>
    internal const int CopyThreshold = 32;

    internal const int MinChunkSize = 16;
    internal const int MaxChunkSize = 8000;
    private const int DefaultCapacity = 16;

    /// <summary>When a write lands in referenced text, at most this many characters around it are copied.</summary>
    private const int WriteWindow = 256;

    private BuilderSegment[] _segments = Array.Empty<BuilderSegment>();
    private int _count;
    private int _length;

    // The chunk being filled, and every chunk rented (including _chunk); all are returned by Clear/Dispose.
    private char[]? _chunk;
    private int _chunkPos;
    private char[]?[] _owned = Array.Empty<char[]?>();
    private int _ownedCount;

    private int _capacityHint;
    private readonly int _maxCapacity;

    // Segments below this index are never extended by an append (Insert appends then rotates new segments into place).
    private int _sealedCount;

    // Lookup cache: segment _cacheIndex starts at character _cacheStart. Index 0 / start 0 is always valid.
    private int _cacheIndex;
    private int _cacheStart;

    #region Constructors

    /// <summary>Initializes a new, empty builder.</summary>
    public StringletBuilder() : this(DefaultCapacity)
    {
    }

    /// <summary>Initializes a new, empty builder that reserves <paramref name="capacity"/> characters on first use.</summary>
    public StringletBuilder(int capacity)
    {
        if (capacity < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(capacity), "'capacity' must be greater than zero.");
        _capacityHint = capacity;
        _maxCapacity = int.MaxValue;
    }

    /// <summary>Initializes a builder holding <paramref name="value"/>.</summary>
    public StringletBuilder(string? value) : this(value, DefaultCapacity)
    {
    }

    /// <summary>Initializes a builder holding <paramref name="value"/>, reserving <paramref name="capacity"/> characters.</summary>
    public StringletBuilder(string? value, int capacity) : this(capacity) => Append(value);

    /// <summary>Initializes a builder holding a substring of <paramref name="value"/>.</summary>
    public StringletBuilder(string? value, int startIndex, int length, int capacity)
    {
        if (capacity < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(capacity), "'capacity' must be greater than zero.");
        if (length < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(length), "'length' must be non-negative.");
        if (startIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "StartIndex cannot be less than zero.");
        value ??= string.Empty;
        if (startIndex > value.Length - length) ThrowHelper.ThrowArgumentOutOfRange(nameof(length), "Index and length must refer to a location within the string.");
        _capacityHint = capacity;
        _maxCapacity = int.MaxValue;
        AppendReference(value, startIndex, length);
    }

    /// <summary>Initializes an empty builder that can hold at most <paramref name="maxCapacity"/> characters.</summary>
    public StringletBuilder(int capacity, int maxCapacity)
    {
        if (capacity > maxCapacity) ThrowHelper.ThrowArgumentOutOfRange(nameof(capacity), "Capacity exceeds maximum capacity.");
        if (maxCapacity < 1) ThrowHelper.ThrowArgumentOutOfRange(nameof(maxCapacity), "MaxCapacity must be one or greater.");
        if (capacity < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(capacity), "'capacity' must be greater than zero.");
        _capacityHint = capacity;
        _maxCapacity = maxCapacity;
    }

    /// <summary>Initializes a builder holding <paramref name="value"/>, without copying it when it is long.</summary>
    public StringletBuilder(Stringlet value) : this(value, DefaultCapacity)
    {
    }

    /// <summary>Initializes a builder holding <paramref name="value"/>, reserving <paramref name="capacity"/> characters.</summary>
    public StringletBuilder(Stringlet value, int capacity) : this(capacity) => Append(value);

    /// <summary>Initializes a builder holding part of <paramref name="value"/>.</summary>
    public StringletBuilder(Stringlet value, int startIndex, int length, int capacity)
    {
        if (capacity < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(capacity), "'capacity' must be greater than zero.");
        if (length < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(length), "'length' must be non-negative.");
        if (startIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "StartIndex cannot be less than zero.");
        if (startIndex > value.Length - length) ThrowHelper.ThrowArgumentOutOfRange(nameof(length), "Index and length must refer to a location within the string.");
        _capacityHint = capacity;
        _maxCapacity = int.MaxValue;
        if (length > 0) AppendReference(value.OriginalString!, value.Start + startIndex, length);
    }

    #endregion

    #region Properties

    /// <summary>Gets or sets the length of the text. Shortening truncates; lengthening appends <c>'\0'</c> characters.</summary>
    public int Length
    {
        get => _length;
        set
        {
            if (value < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(value), "Length cannot be less than zero.");
            if (value > _maxCapacity) ThrowHelper.ThrowArgumentOutOfRange(nameof(value), "Capacity exceeds maximum capacity.");
            int delta = value - _length;
            if (delta > 0) Append('\0', delta);
            else if (delta < 0) RemoveRange(value, -delta);
        }
    }

    /// <summary>Gets the maximum number of characters this builder can hold.</summary>
    public int MaxCapacity => _maxCapacity;

    /// <summary>
    /// Gets or sets the number of characters the builder can hold without renting more buffer space, counting
    /// referenced text as held. It is never less than <see cref="Length"/>; its value can differ from
    /// <see cref="System.Text.StringBuilder.Capacity"/>'s for the same content.
    /// </summary>
    public int Capacity
    {
        get
        {
            long available = (long)_length + ChunkFree;
            return (int)Math.Min(Math.Max(available, _capacityHint), _maxCapacity);
        }
        set
        {
            if (value < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(value), "Capacity must be positive.");
            if (value > _maxCapacity) ThrowHelper.ThrowArgumentOutOfRange(nameof(value), "Capacity exceeds maximum capacity.");
            if (value < _length) ThrowHelper.ThrowArgumentOutOfRange(nameof(value), "capacity was less than the current size.");
            _capacityHint = value;
            int needed = value - _length;
            if (needed > ChunkFree && (_chunk is not null || _ownedCount > 0)) RentChunk(needed);
        }
    }

    /// <summary>Ensures <see cref="Capacity"/> is at least <paramref name="capacity"/>, and returns it.</summary>
    public int EnsureCapacity(int capacity)
    {
        if (capacity < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(capacity), "Capacity must be positive.");
        if (Capacity < capacity) Capacity = capacity;
        return Capacity;
    }

    /// <summary>Gets or sets the character at <paramref name="index"/>. Setting never modifies a referenced source string.</summary>
    [IndexerName("Chars")]
    public char this[int index]
    {
        get
        {
            if ((uint)index >= (uint)_length) ThrowHelper.ThrowIndexOutOfRange();
            int i = FindSegment(index, out int start);
            ref BuilderSegment seg = ref _segments[i];
            int offset = seg.Start + index - start;
            return seg.Source is string s ? s[offset] : ((char[])seg.Source)[offset];
        }
        set
        {
            if ((uint)index >= (uint)_length) ThrowHelper.ThrowArgumentOutOfRange(nameof(index), "Index was out of range. Must be non-negative and less than the size of the collection.");
            int i = FindSegment(index, out int start);
            if (_segments[i].Source is not char[])
            {
                i = MakeWritable(i, start, index, 1);
                start = SegmentStartOf(i);
            }
            ref BuilderSegment seg = ref _segments[i];
            ((char[])seg.Source)[seg.Start + index - start] = value;
        }
    }

    private string DebuggerDisplay => ToString();

    #endregion

    #region Results

    /// <summary>
    /// Returns the text as a new string, allocated once at its exact length. When the whole text is one appended
    /// string, returns that string without allocating.
    /// </summary>
    public override string ToString()
    {
        if (_length == 0) return string.Empty;
        if (_count == 1 && _segments[0].Source is string only && _segments[0].Start == 0 && _segments[0].Length == only.Length) return only;
#if NET6_0_OR_GREATER
        return string.Create(_length, this, static (destination, builder) => builder.CopyAll(destination));
#else
        string result = new('\0', _length);
        // The string is new and not yet visible to anyone; fill it in place instead of copying a buffer into it.
        CopyAll(MemoryMarshal.AsMemory(result.AsMemory()).Span);
        return result;
#endif
    }

    /// <summary>Returns <paramref name="length"/> characters starting at <paramref name="startIndex"/> as a new string.</summary>
    public string ToString(int startIndex, int length)
    {
        ValidateRange(startIndex, length);
        if (length == 0) return string.Empty;
        int i = FindSegment(startIndex, out int segStart);
        ref BuilderSegment seg = ref _segments[i];
        if (seg.Source is string s && startIndex + length <= segStart + seg.Length)
        {
            int offset = seg.Start + startIndex - segStart;
            if (offset == 0 && length == s.Length) return s;
        }
#if NET6_0_OR_GREATER
        return string.Create(length, (builder: this, startIndex), static (destination, state) => state.builder.CopyRange(state.startIndex, destination));
#else
        string result = new('\0', length);
        CopyRange(startIndex, MemoryMarshal.AsMemory(result.AsMemory()).Span);
        return result;
#endif
    }

    /// <summary>
    /// Returns the text as a <see cref="Stringlet"/>. When the whole text is one piece of a referenced string, the
    /// result views that string without allocating; otherwise it views a new string.
    /// </summary>
    /// <example>
    /// <code>
    /// var builder = new StringletBuilder().Append("ab").Append("cd");
    /// Stringlet text = builder.ToStringlet();
    /// Console.WriteLine(text); // abcd
    /// </code>
    /// </example>
    public Stringlet ToStringlet()
    {
        if (_count == 1 && _segments[0].Source is string s) return Stringlet.CreateUnchecked(s, _segments[0].Start, _segments[0].Length);
        return new Stringlet(ToString());
    }

    /// <summary>
    /// Returns <paramref name="length"/> characters starting at <paramref name="startIndex"/> as a <see cref="Stringlet"/>,
    /// without allocating when they lie within one referenced string.
    /// </summary>
    public Stringlet ToStringlet(int startIndex, int length)
    {
        ValidateRange(startIndex, length);
        if (length == 0) return Stringlet.Empty;
        int i = FindSegment(startIndex, out int segStart);
        ref BuilderSegment seg = ref _segments[i];
        if (seg.Source is string s && startIndex + length <= segStart + seg.Length)
            return Stringlet.CreateUnchecked(s, seg.Start + startIndex - segStart, length);
        return new Stringlet(ToString(startIndex, length));
    }

    /// <summary>Copies <paramref name="count"/> characters starting at <paramref name="sourceIndex"/> to <paramref name="destination"/>.</summary>
    public void CopyTo(int sourceIndex, Span<char> destination, int count)
    {
        if (count < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(count), "Count cannot be less than zero.");
        if ((uint)sourceIndex > (uint)_length) ThrowHelper.ThrowArgumentOutOfRange(nameof(sourceIndex), "Index was out of range. Must be non-negative and less than the size of the collection.");
        if (sourceIndex > _length - count) ThrowHelper.ThrowArgument("Source string was not long enough. Check sourceIndex and count.");
        if (destination.Length < count) ThrowHelper.ThrowArgument("Destination is too short.", nameof(destination));
        CopyRange(sourceIndex, destination.Slice(0, count));
    }

    /// <summary>Copies <paramref name="count"/> characters starting at <paramref name="sourceIndex"/> into <paramref name="destination"/>.</summary>
    public void CopyTo(int sourceIndex, char[] destination, int destinationIndex, int count)
    {
        if (destination is null) ThrowHelper.ThrowArgumentNull(nameof(destination));
        if (destinationIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(destinationIndex), "'destinationIndex' must be non-negative.");
        if (destinationIndex > destination.Length - count) ThrowHelper.ThrowArgument("Either offset did not refer to a position in the string, or there is an insufficient length of destination character array.");
        CopyTo(sourceIndex, new Span<char>(destination, destinationIndex, destination.Length - destinationIndex), count);
    }

    /// <summary>Determines whether <paramref name="sb"/> holds the same characters.</summary>
    public bool Equals([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] StringletBuilder? sb)
    {
        if (sb is null || sb._length != _length) return false;
        if (ReferenceEquals(sb, this) || _length == 0) return true;
        int i = 0, j = 0;
        ReadOnlySpan<char> a = _segments[0].Span, b = sb._segments[0].Span;
        while (true)
        {
            int n = Math.Min(a.Length, b.Length);
            if (!a.Slice(0, n).SequenceEqual(b.Slice(0, n))) return false;
            a = a.Slice(n);
            b = b.Slice(n);
            if (a.IsEmpty)
            {
                if (++i == _count) return true;
                a = _segments[i].Span;
            }
            if (b.IsEmpty) b = sb._segments[++j].Span;
        }
    }

    /// <summary>Determines whether the text equals <paramref name="span"/>.</summary>
    public bool Equals(ReadOnlySpan<char> span)
    {
        if (span.Length != _length) return false;
        int offset = 0;
        for (int i = 0; i < _count; i++)
        {
            ReadOnlySpan<char> piece = _segments[i].Span;
            if (!piece.SequenceEqual(span.Slice(offset, piece.Length))) return false;
            offset += piece.Length;
        }
        return true;
    }

    /// <summary>
    /// Returns an enumerator over the text's pieces, in order, without allocating. A piece is valid only until the
    /// builder is next modified, cleared or disposed. Pieces can differ from <see cref="System.Text.StringBuilder"/>'s.
    /// </summary>
    public ChunkEnumerator GetChunks() => new(this);

    /// <summary>Enumerates the pieces of a <see cref="StringletBuilder"/>'s text as <see cref="ReadOnlyMemory{T}"/>.</summary>
    public struct ChunkEnumerator
    {
        private readonly StringletBuilder _builder;
        private int _index;

        internal ChunkEnumerator(StringletBuilder builder)
        {
            _builder = builder;
            _index = -1;
        }

        /// <summary>Returns this enumerator, so it can be used in <c>foreach</c>.</summary>
        [EditorBrowsable(EditorBrowsableState.Never)]
        public ChunkEnumerator GetEnumerator() => this;

        /// <summary>Advances to the next piece.</summary>
        public bool MoveNext() => ++_index < _builder._count;

        /// <summary>The current piece.</summary>
        public ReadOnlyMemory<char> Current => _builder._segments[_index].Memory;
    }

    #endregion

    #region Lifetime

    /// <summary>
    /// Removes all text. Referenced source strings are released and pooled buffers except one are returned, so the
    /// builder can be refilled without allocating.
    /// </summary>
    public StringletBuilder Clear()
    {
        for (int i = 0; i < _ownedCount; i++)
        {
            char[]? chunk = _owned[i];
            if (chunk is not null && !ReferenceEquals(chunk, _chunk)) ArrayPool<char>.Shared.Return(chunk);
            _owned[i] = null;
        }
        _ownedCount = 0;
        if (_chunk is not null) _owned[_ownedCount++] = _chunk;
        _chunkPos = 0;
        _segments.AsSpan(0, _count).Clear();
        _count = 0;
        _length = 0;
        _sealedCount = 0;
        InvalidateCache();
        return this;
    }

    /// <summary>Removes all text and returns every pooled buffer. The builder stays usable and rents again when needed.</summary>
    public void Dispose()
    {
        for (int i = 0; i < _ownedCount; i++)
        {
            if (_owned[i] is { } chunk) ArrayPool<char>.Shared.Return(chunk);
            _owned[i] = null;
        }
        _ownedCount = 0;
        _chunk = null;
        _chunkPos = 0;
        if (_segments.Length > 0) ArrayPool<BuilderSegment>.Shared.Return(_segments, clearArray: true);
        _segments = Array.Empty<BuilderSegment>();
        _count = 0;
        _length = 0;
        _sealedCount = 0;
        InvalidateCache();
    }

    /// <summary>
    /// Returns a new builder that takes over <paramref name="source"/>'s text without copying it, leaving
    /// <paramref name="source"/> empty with no capacity (like .NET 11's <c>StringBuilder.MoveChunks</c>).
    /// </summary>
    public static StringletBuilder MoveChunks(StringletBuilder source)
    {
        if (source is null) ThrowHelper.ThrowArgumentNull(nameof(source));
        var result = new StringletBuilder(0, source._maxCapacity)
        {
            _segments = source._segments,
            _count = source._count,
            _length = source._length,
            _chunk = source._chunk,
            _chunkPos = source._chunkPos,
            _owned = source._owned,
            _ownedCount = source._ownedCount,
            _capacityHint = source._capacityHint,
            _sealedCount = source._sealedCount,
        };
        source._segments = Array.Empty<BuilderSegment>();
        source._count = 0;
        source._length = 0;
        source._chunk = null;
        source._chunkPos = 0;
        source._owned = Array.Empty<char[]?>();
        source._ownedCount = 0;
        source._capacityHint = 0;
        source._sealedCount = 0;
        source.InvalidateCache();
        return result;
    }

    #endregion

    #region Storage primitives

    private int ChunkFree => _chunk is null ? 0 : _chunk.Length - _chunkPos;

    /// <summary>
    /// Right-aligns the text from <paramref name="start"/> to the end by <paramref name="padding"/> spaces, in place,
    /// when that text is all at the open end of the current chunk with room to spare. Returns false otherwise.
    /// </summary>
    internal bool TryPadTail(int start, int padding)
    {
        int written = _length - start;
        if (_count <= _sealedCount || ChunkFree < padding || padding > _maxCapacity - _length) return false;
        ref BuilderSegment last = ref _segments[_count - 1];
        if (!ReferenceEquals(last.Source, _chunk) || last.Start + last.Length != _chunkPos || last.Length < written) return false;
        Span<char> chunk = _chunk;
        int from = _chunkPos - written;
        chunk.Slice(from, written).CopyTo(chunk.Slice(from + padding));
        chunk.Slice(from, padding).Fill(' ');
        last.Length += padding;
        _chunkPos += padding;
        _length += padding;
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void EnsureCanGrow(int additional)
    {
        if (additional > _maxCapacity - _length) ThrowCapacityExceeded();
    }

    private static void ThrowCapacityExceeded() =>
        ThrowHelper.ThrowArgumentOutOfRange("requiredLength", "Capacity exceeds maximum capacity.");

    /// <summary>
    /// Copies <paramref name="value"/> onto the end of the last segment when it is the open chunk range with room to
    /// spare: the common case for short appends, kept small enough to inline.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool TryAppendToTail(ReadOnlySpan<char> value)
    {
        char[]? chunk = _chunk;
        int pos = _chunkPos;
        int count = _count;
        if (chunk is null || value.Length > chunk.Length - pos || count <= _sealedCount || value.Length > _maxCapacity - _length) return false;
        ref BuilderSegment last = ref _segments[count - 1];
        if (!ReferenceEquals(last.Source, chunk) || last.Start + last.Length != pos) return false;
        value.CopyTo(new Span<char>(chunk, pos, value.Length));
        last.Length += value.Length;
        _chunkPos = pos + value.Length;
        _length += value.Length;
        return true;
    }

    /// <summary>Appends part of a string: referenced when longer than <see cref="CopyThreshold"/>, otherwise copied.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void AppendReference(string source, int start, int length)
    {
        if (length <= CopyThreshold)
        {
            ReadOnlySpan<char> text = source.AsSpan(start, length);
            if (!TryAppendToTail(text)) AppendCopy(text);
            return;
        }
        AppendReferenceSegment(source, start, length);
    }

    private void AppendReferenceSegment(string source, int start, int length)
    {
        EnsureCanGrow(length);
        AddSegment(new BuilderSegment(source, start, length));
        _length += length;
    }

    /// <summary>Copies <paramref name="value"/> into pooled chunks.</summary>
    internal void AppendCopy(ReadOnlySpan<char> value)
    {
        if (value.IsEmpty) return;
        EnsureCanGrow(value.Length);
        while (true)
        {
            int free = ChunkFree;
            if (free == 0)
            {
                RentChunk(value.Length);
                free = ChunkFree;
            }
            int n = Math.Min(free, value.Length);
            value.Slice(0, n).CopyTo(_chunk.AsSpan(_chunkPos));
            CommitChunkRange(n);
            if (n == value.Length) return;
            value = value.Slice(n);
        }
    }

    /// <summary>
    /// Copies <paramref name="value"/> into pooled chunks, converted as <paramref name="casing"/> specifies. A piece that
    /// spans two chunks is never split inside a surrogate pair, so each pair is converted whole.
    /// </summary>
    internal void AppendCased(ReadOnlySpan<char> value, Casing casing)
    {
        if (value.IsEmpty) return;
        EnsureCanGrow(value.Length);
        CultureInfo? culture = CasingCore.CultureOf(casing);
        while (true)
        {
            int n = Math.Min(ChunkFree, value.Length);
            if (n < value.Length && n > 0 && char.IsHighSurrogate(value[n - 1])) n--;
            if (n == 0)
            {
                RentChunk(value.Length);
                continue;
            }
            CasingCore.Convert(value.Slice(0, n), _chunk.AsSpan(_chunkPos, n), casing, culture);
            CommitChunkRange(n);
            if (n == value.Length) return;
            value = value.Slice(n);
        }
    }

    /// <summary>Appends <paramref name="value"/> <paramref name="repeatCount"/> times by copying.</summary>
    internal void AppendRepeat(char value, int repeatCount)
    {
        EnsureCanGrow(repeatCount);
        while (repeatCount > 0)
        {
            int free = ChunkFree;
            if (free == 0)
            {
                RentChunk(repeatCount);
                free = ChunkFree;
            }
            int n = Math.Min(free, repeatCount);
            _chunk.AsSpan(_chunkPos, n).Fill(value);
            CommitChunkRange(n);
            repeatCount -= n;
        }
    }

    /// <summary>Returns free chunk space of at least <paramref name="minimum"/> characters, to be committed with <see cref="CommitAppend"/>.</summary>
    internal Span<char> GetAppendSpan(int minimum)
    {
        if (ChunkFree < minimum) RentChunk(minimum);
        return _chunk.AsSpan(_chunkPos);
    }

    /// <summary>Commits <paramref name="written"/> characters written into the span from <see cref="GetAppendSpan"/>.</summary>
    internal void CommitAppend(int written)
    {
        if (written == 0) return;
        EnsureCanGrow(written);
        CommitChunkRange(written);
    }

    /// <summary>Records <paramref name="n"/> characters written at the chunk's fill position as appended text.</summary>
    private void CommitChunkRange(int n)
    {
        if (_count > _sealedCount)
        {
            ref BuilderSegment last = ref _segments[_count - 1];
            if (ReferenceEquals(last.Source, _chunk) && last.Start + last.Length == _chunkPos)
            {
                last.Length += n;
                _chunkPos += n;
                _length += n;
                return;
            }
        }
        AddSegment(new BuilderSegment(_chunk!, _chunkPos, n));
        _chunkPos += n;
        _length += n;
    }

    /// <summary>Copies <paramref name="value"/> into contiguous chunk space without appending it; returns where it went.</summary>
    private BuilderSegment CopyToChunk(ReadOnlySpan<char> value)
    {
        if (ChunkFree < value.Length) RentChunk(value.Length);
        value.CopyTo(_chunk.AsSpan(_chunkPos));
        var segment = new BuilderSegment(_chunk!, _chunkPos, value.Length);
        // Moving the fill position past this range also stops the last segment from being extended over it.
        _chunkPos += value.Length;
        return segment;
    }

    private void RentChunk(int minimumFree)
    {
        int size = _ownedCount == 0
            ? Math.Max(_capacityHint - _length, MinChunkSize)
            : Math.Min(Math.Max(_length, MinChunkSize), MaxChunkSize);
        size = Math.Max(size, minimumFree);
        char[] chunk = ArrayPool<char>.Shared.Rent(size);
        if (_ownedCount == _owned.Length)
        {
            var grown = new char[]?[Math.Max(4, _owned.Length * 2)];
            Array.Copy(_owned, grown, _ownedCount);
            _owned = grown;
        }
        _owned[_ownedCount++] = chunk;
        _chunk = chunk;
        _chunkPos = 0;
    }

    private void AddSegment(BuilderSegment segment)
    {
        if (_count == _segments.Length) GrowSegments();
        _segments[_count++] = segment;
    }

    private void InsertSegmentAt(int index, BuilderSegment segment)
    {
        if (_count == _segments.Length) GrowSegments();
        if (index < _count) Array.Copy(_segments, index, _segments, index + 1, _count - index);
        _segments[index] = segment;
        _count++;
    }

    private void GrowSegments()
    {
        BuilderSegment[] grown = ArrayPool<BuilderSegment>.Shared.Rent(Math.Max(8, _segments.Length * 2));
        Array.Copy(_segments, grown, _count);
        if (_segments.Length > 0) ArrayPool<BuilderSegment>.Shared.Return(_segments, clearArray: true);
        _segments = grown;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void InvalidateCache()
    {
        _cacheIndex = 0;
        _cacheStart = 0;
    }

    /// <summary>Returns the segment containing <paramref name="index"/> (0 &lt;= index &lt; Length) and where it starts.</summary>
    private int FindSegment(int index, out int segmentStart)
    {
        int i, start;
        if (_cacheIndex < _count && _cacheStart <= index)
        {
            i = _cacheIndex;
            start = _cacheStart;
        }
        else
        {
            i = 0;
            start = 0;
        }
        // Text near the end (typical after appends) is found from the back.
        BuilderSegment last = _segments[_count - 1];
        if (index >= _length - last.Length && i < _count - 1)
        {
            i = _count - 1;
            start = _length - last.Length;
        }
        else
        {
            while (index >= start + _segments[i].Length)
            {
                start += _segments[i].Length;
                i++;
            }
        }
        _cacheIndex = i;
        _cacheStart = start;
        segmentStart = start;
        return i;
    }

    private int SegmentStartOf(int segmentIndex)
    {
        if (segmentIndex == _cacheIndex) return _cacheStart;
        int start = 0;
        for (int i = 0; i < segmentIndex; i++) start += _segments[i].Length;
        return start;
    }

    /// <summary>Ensures a segment boundary at <paramref name="index"/> and returns the index of the segment starting there.</summary>
    private int SplitAt(int index)
    {
        if (index == 0) return 0;
        if (index == _length) return _count;
        int i = FindSegment(index, out int start);
        if (start == index) return i;
        ref BuilderSegment seg = ref _segments[i];
        int left = index - start;
        var right = new BuilderSegment(seg.Source, seg.Start + left, seg.Length - left);
        seg.Length = left;
        InsertSegmentAt(i + 1, right);
        return i + 1;
    }

    /// <summary>
    /// Makes the characters at [index, index + count) of segment <paramref name="segmentIndex"/> writable by copying
    /// them (or, for long referenced text, a window around them) into a chunk. Returns the segment now holding index.
    /// </summary>
    private int MakeWritable(int segmentIndex, int segmentStart, int index, int count)
    {
        int segLength = _segments[segmentIndex].Length;
        int from = segmentStart, to = segmentStart + segLength;
        if (segLength > WriteWindow && count < WriteWindow)
        {
            from = Math.Max(segmentStart, index - (WriteWindow - count) / 2);
            to = Math.Min(segmentStart + segLength, from + WriteWindow);
            from = Math.Max(segmentStart, to - WriteWindow);
        }
        else if (segLength > WriteWindow)
        {
            from = index;
            to = index + count;
        }
        int k = SplitAt(from);
        SplitAt(to);
        ref BuilderSegment seg = ref _segments[k];
        seg = CopyToChunk(seg.Span);
        InvalidateCache();
        _cacheIndex = k;
        _cacheStart = from;
        return k;
    }

    /// <summary>Removes the characters at [start, start + length).</summary>
    private void RemoveRange(int start, int length)
    {
        if (length == 0) return;
        if (start == 0 && length == _length)
        {
            _segments.AsSpan(0, _count).Clear();
            _count = 0;
            _length = 0;
            InvalidateCache();
            return;
        }
        int a = SplitAt(start);
        int b = SplitAt(start + length);
        int removed = b - a;
        Array.Copy(_segments, b, _segments, a, _count - b);
        _segments.AsSpan(_count - removed, removed).Clear();
        _count -= removed;
        _length -= length;
        InvalidateCache();
    }

    /// <summary>Starts an insert at <paramref name="index"/>: content appended until <see cref="EndInsert"/> moves there.</summary>
    private int BeginInsert(int index)
    {
        int k = SplitAt(index);
        _sealedCount = _count;
        return k;
    }

    private void EndInsert(int insertAt)
    {
        int oldCount = _sealedCount;
        _sealedCount = 0;
        int added = _count - oldCount;
        if (added > 0 && insertAt < oldCount)
        {
            Span<BuilderSegment> moved = _segments.AsSpan(insertAt, _count - insertAt);
            int before = oldCount - insertAt;
            moved.Slice(0, before).Reverse();
            moved.Slice(before).Reverse();
            moved.Reverse();
        }
        InvalidateCache();
    }

    private void CopyAll(Span<char> destination)
    {
        BuilderSegment[] segments = _segments;
        int count = _count;
#if NET8_0_OR_GREATER
        // Segments tile the text exactly by construction, so read them without per-piece range checks.
        ref char target = ref MemoryMarshal.GetReference(destination);
        for (int i = 0; i < count; i++)
        {
            ref BuilderSegment seg = ref segments[i];
            object source = seg.Source;
            ref char from = ref source.GetType() == typeof(string)
                ? ref Unsafe.Add(ref MemoryMarshal.GetReference(Unsafe.As<string>(source).AsSpan()), seg.Start)
                : ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(Unsafe.As<char[]>(source)), seg.Start);
            int length = seg.Length;
            Unsafe.CopyBlockUnaligned(ref Unsafe.As<char, byte>(ref target), ref Unsafe.As<char, byte>(ref from), (uint)length * sizeof(char));
            target = ref Unsafe.Add(ref target, length);
        }
#else
        // Unsafe isn't available to every embedding target (netstandard2.1 has spans but not Unsafe).
        int offset = 0;
        for (int i = 0; i < count; i++)
        {
            ReadOnlySpan<char> piece = segments[i].Span;
            piece.CopyTo(destination.Slice(offset));
            offset += piece.Length;
        }
#endif
    }

    /// <summary>Copies destination.Length characters starting at <paramref name="start"/>.</summary>
    private void CopyRange(int start, Span<char> destination)
    {
        if (destination.IsEmpty) return;
        int i = FindSegment(start, out int segStart);
        ReadOnlySpan<char> piece = _segments[i].Span.Slice(start - segStart);
        while (true)
        {
            int n = Math.Min(piece.Length, destination.Length);
            piece.Slice(0, n).CopyTo(destination);
            destination = destination.Slice(n);
            if (destination.IsEmpty) return;
            piece = _segments[++i].Span;
        }
    }

    private void ValidateRange(int startIndex, int length)
    {
        if (startIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "StartIndex cannot be less than zero.");
        if (startIndex > _length) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "startIndex cannot be larger than length of string.");
        if (length < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(length), "Length cannot be less than zero.");
        if (startIndex > _length - length) ThrowHelper.ThrowArgumentOutOfRange(nameof(length), "Index and length must refer to a location within the string.");
    }

    #endregion
}
