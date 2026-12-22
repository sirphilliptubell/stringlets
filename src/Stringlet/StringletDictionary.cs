// The hash table is a port of System.Collections.Generic.Dictionary<TKey, TValue> and HashHelpers from dotnet/runtime
// (https://github.com/dotnet/runtime), licensed to the .NET Foundation under the MIT license, specialised to
// Stringlet keys and the two hash modes of Internal/DictionaryHashing.cs.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Stringlets;

/// <summary>
/// A dictionary keyed by Stringlet that finds keys by slice or span without allocating, on every target, and hashes
/// like <c>Dictionary&lt;string, TValue&gt;</c>: fast, with protection against hash flooding.
/// </summary>
/// <typeparam name="TValue">The type of the values.</typeparam>
/// <remarks>
/// <para>
/// Keys compare ordinally, or ordinally ignoring case. Results are those of a <c>Dictionary&lt;string, TValue&gt;</c>
/// with <see cref="StringComparer.Ordinal"/> or <see cref="StringComparer.OrdinalIgnoreCase"/> given each key as a
/// string. A null-state key throws <see cref="ArgumentNullException"/>, as a null string key does.
/// </para>
/// <para>
/// Like <c>Dictionary&lt;string, TValue&gt;</c>, it hashes with a fast non-randomized hash until one chain of colliding
/// keys grows past 100 entries, a sign that someone is choosing keys to collide (hash flooding). It then rehashes every
/// key with a randomized hash, seeded per process, for the rest of its life. Unlike
/// <c>Dictionary&lt;Stringlet, TValue&gt;</c> with <see cref="StringletComparer"/>, which uses
/// <see cref="Stringlet.GetHashCode()"/> for every key, this is both faster on long keys and protected on .NET
/// Framework.
/// </para>
/// <para>
/// A key keeps its source string alive. To store keys cut from large strings, construct the dictionary with a
/// <c>retainedThreshold</c>: each key it adds is stored as <see cref="Stringlet.Detach(int)"/> with that threshold.
/// Lookups never copy.
/// </para>
/// <para>
/// It is not thread-safe. As with <c>Dictionary&lt;TKey, TValue&gt;</c>, concurrent reads are safe while nothing
/// writes; any write needs exclusive access. Setting the value of an existing key or removing a key during
/// enumeration is allowed; adding a key invalidates enumerators.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// var counts = new StringletDictionary&lt;int&gt;();
/// Stringlet fruit = "apple,banana,apple";
/// foreach (Stringlet word in fruit.EnumerateSplit(','))
/// {
///     counts[word] = counts.TryGetValue(word, out int n) ? n + 1 : 1;
/// }
/// Console.WriteLine(counts["apple"]); // 2
/// </code>
/// </example>
[DebuggerDisplay("Count = {Count}")]
[DebuggerTypeProxy(typeof(StringletDictionaryDebugView<>))]
public sealed class StringletDictionary<TValue> : IDictionary<Stringlet, TValue>, IReadOnlyDictionary<Stringlet, TValue>
{
    private const int StartOfFreeList = -3;
    private const int HashCollisionThreshold = 100;

    private struct Entry
    {
        public uint HashCode;
        // 0-based index of the next entry in the chain, -1 at its end; for a free entry, StartOfFreeList minus the
        // index of the next free entry.
        public int Next;
        public Stringlet Key;
        public TValue Value;
    }

    private enum InsertionBehavior : byte
    {
        OverwriteExisting,
        ThrowOnExisting,
        None,
    }

    private int[]? _buckets;
    private Entry[]? _entries;
    private ulong _fastModMultiplier;
    private int _count;
    private int _freeList;
    private int _freeCount;
    private int _version;
    private readonly bool _ignoreCase;
    private bool _randomized;
    private readonly int _retainedThreshold;
    private KeyCollection? _keys;
    private ValueCollection? _values;

    /// <summary>Test seam: replaces the fast hash so tests can force collisions. Never set outside tests.</summary>
    internal DictionaryHashOverride? FastHashOverride { get; set; }

    /// <summary>Creates an empty dictionary that compares keys ordinally.</summary>
    public StringletDictionary() : this(0, StringComparison.Ordinal)
    {
    }

    /// <summary>Creates an empty dictionary that compares keys as <paramref name="comparisonType"/> specifies.</summary>
    /// <param name="comparisonType"><see cref="StringComparison.Ordinal"/> or <see cref="StringComparison.OrdinalIgnoreCase"/>.</param>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is another value.</exception>
    public StringletDictionary(StringComparison comparisonType) : this(0, comparisonType)
    {
    }

    /// <summary>Creates an empty dictionary with room for <paramref name="capacity"/> keys before it grows.</summary>
    /// <param name="capacity">The number of keys it can hold without growing.</param>
    /// <param name="comparisonType"><see cref="StringComparison.Ordinal"/> or <see cref="StringComparison.OrdinalIgnoreCase"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="capacity"/> is negative.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is another value.</exception>
    public StringletDictionary(int capacity, StringComparison comparisonType = StringComparison.Ordinal)
        : this(capacity, comparisonType, -1, validateThreshold: false)
    {
    }

    /// <summary>
    /// Creates an empty dictionary that stores each key it adds as <c>key.Detach(retainedThreshold)</c>, so that small
    /// keys cut from large strings do not keep those strings alive.
    /// </summary>
    /// <param name="capacity">The number of keys it can hold without growing.</param>
    /// <param name="comparisonType"><see cref="StringComparison.Ordinal"/> or <see cref="StringComparison.OrdinalIgnoreCase"/>.</param>
    /// <param name="retainedThreshold">
    /// A key is copied when it keeps more than this many unused characters of its source string alive; see
    /// <see cref="Stringlet.Detach(int)"/>. Only keys being added are copied: lookups, and setting the value of a key
    /// that is already present, never copy.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="capacity"/> or <paramref name="retainedThreshold"/> is negative.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not ordinal or ordinal ignoring case.</exception>
    public StringletDictionary(int capacity, StringComparison comparisonType, int retainedThreshold)
        : this(capacity, comparisonType, retainedThreshold, validateThreshold: true)
    {
    }

    private StringletDictionary(int capacity, StringComparison comparisonType, int retainedThreshold, bool validateThreshold)
    {
        if (capacity < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(capacity));
        if (validateThreshold && retainedThreshold < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(retainedThreshold));
        _ignoreCase = comparisonType switch
        {
            StringComparison.Ordinal => false,
            StringComparison.OrdinalIgnoreCase => true,
            _ => throw new ArgumentException("Only StringComparison.Ordinal and StringComparison.OrdinalIgnoreCase are supported.", nameof(comparisonType)),
        };
        _retainedThreshold = retainedThreshold;
        if (capacity > 0) Initialize(capacity);
    }

    /// <summary>How keys are compared: <see cref="StringComparison.Ordinal"/> or <see cref="StringComparison.OrdinalIgnoreCase"/>.</summary>
    /// <example>
    /// <code>
    /// var headers = new StringletDictionary&lt;string&gt;(StringComparison.OrdinalIgnoreCase);
    /// Console.WriteLine(headers.ComparisonType); // OrdinalIgnoreCase
    /// </code>
    /// </example>
    public StringComparison ComparisonType => _ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    /// <summary>The number of keys in the dictionary.</summary>
    public int Count => _count - _freeCount;

    /// <summary>True once the dictionary has switched to its randomized hash. For tests.</summary>
    internal bool IsRandomized => _randomized;

    /// <summary>The keys, in enumeration order.</summary>
    public KeyCollection Keys => _keys ??= new KeyCollection(this);

    /// <summary>The values, in enumeration order.</summary>
    public ValueCollection Values => _values ??= new ValueCollection(this);

    ICollection<Stringlet> IDictionary<Stringlet, TValue>.Keys => Keys;

    ICollection<TValue> IDictionary<Stringlet, TValue>.Values => Values;

    IEnumerable<Stringlet> IReadOnlyDictionary<Stringlet, TValue>.Keys => Keys;

    IEnumerable<TValue> IReadOnlyDictionary<Stringlet, TValue>.Values => Values;

    bool ICollection<KeyValuePair<Stringlet, TValue>>.IsReadOnly => false;

    /// <summary>Gets or sets the value of <paramref name="key"/>. Setting adds the key when it is not present.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is the null state.</exception>
    /// <exception cref="KeyNotFoundException">Getting a key that is not present.</exception>
    public TValue this[Stringlet key]
    {
        get
        {
            ThrowIfNull(key);
            int i = FindEntry(key);
            if (i < 0) throw new KeyNotFoundException($"The given key '{key.ToString()}' was not present in the dictionary.");
            return _entries![i].Value;
        }
        set
        {
            ThrowIfNull(key);
            TryInsert(key, value, InsertionBehavior.OverwriteExisting);
        }
    }

    /// <summary>Adds <paramref name="key"/> with <paramref name="value"/>.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is the null state.</exception>
    /// <exception cref="ArgumentException">The dictionary already holds the key.</exception>
    public void Add(Stringlet key, TValue value)
    {
        ThrowIfNull(key);
        TryInsert(key, value, InsertionBehavior.ThrowOnExisting);
    }

    /// <summary>Adds <paramref name="key"/> with <paramref name="value"/> unless the key is already present.</summary>
    /// <returns>True when the key was added; false when it was already present, in which case nothing changes.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is the null state.</exception>
    public bool TryAdd(Stringlet key, TValue value)
    {
        ThrowIfNull(key);
        return TryInsert(key, value, InsertionBehavior.None);
    }

    /// <summary>Looks up <paramref name="key"/> without allocating.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is the null state.</exception>
#if !NETCOREAPP
    // netstandard2.0's IDictionary and IReadOnlyDictionary lack the [MaybeNullWhen(false)] annotation.
#pragma warning disable CS8767
#endif
    public bool TryGetValue(Stringlet key, [MaybeNullWhen(false)] out TValue value)
#if !NETCOREAPP
#pragma warning restore CS8767
#endif
    {
        ThrowIfNull(key);
        int i = FindEntry(key);
        if (i >= 0)
        {
            value = _entries![i].Value;
            return true;
        }
        value = default;
        return false;
    }

    /// <summary>Looks up the key with the characters of <paramref name="key"/> without allocating.</summary>
    public bool TryGetValue(ReadOnlySpan<char> key, [MaybeNullWhen(false)] out TValue value)
    {
        int i = FindEntry(key);
        if (i >= 0)
        {
            value = _entries![i].Value;
            return true;
        }
        value = default;
        return false;
    }

    /// <summary>
    /// Looks up <paramref name="key"/> and returns the key as the dictionary stores it, which is a detached copy when
    /// the dictionary was constructed with a <c>retainedThreshold</c> and the key was copied on adding.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is the null state.</exception>
    /// <example>
    /// <code>
    /// var headers = new StringletDictionary&lt;int&gt;(StringComparison.OrdinalIgnoreCase) { ["Content-Type"] = 1 };
    /// Console.WriteLine(headers.TryGetKey("content-type", out Stringlet key)); // True
    /// Console.WriteLine(key); // Content-Type
    /// </code>
    /// </example>
    public bool TryGetKey(Stringlet key, out Stringlet actualKey)
    {
        ThrowIfNull(key);
        int i = FindEntry(key);
        if (i >= 0)
        {
            actualKey = _entries![i].Key;
            return true;
        }
        actualKey = default;
        return false;
    }

    /// <summary>True when the dictionary holds <paramref name="key"/>.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is the null state.</exception>
    public bool ContainsKey(Stringlet key)
    {
        ThrowIfNull(key);
        return FindEntry(key) >= 0;
    }

    /// <summary>True when the dictionary holds the key with the characters of <paramref name="key"/>.</summary>
    public bool ContainsKey(ReadOnlySpan<char> key) => FindEntry(key) >= 0;

    /// <summary>True when some key has <paramref name="value"/>, compared with <see cref="EqualityComparer{T}.Default"/>.</summary>
    public bool ContainsValue(TValue value)
    {
        Entry[]? entries = _entries;
        EqualityComparer<TValue> comparer = EqualityComparer<TValue>.Default;
        for (int i = 0; i < _count; i++)
        {
            if (entries![i].Next >= -1 && comparer.Equals(entries[i].Value, value)) return true;
        }
        return false;
    }

    /// <summary>Removes <paramref name="key"/>.</summary>
    /// <returns>True when the key was present.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is the null state.</exception>
    public bool Remove(Stringlet key) => Remove(key, out _);

    /// <summary>Removes <paramref name="key"/> and returns its value.</summary>
    /// <returns>True when the key was present.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is the null state.</exception>
    public bool Remove(Stringlet key, [MaybeNullWhen(false)] out TValue value)
    {
        ThrowIfNull(key);
        if (_buckets is not null)
        {
            Entry[] entries = _entries!;
            uint hashCode = Hash(key);
            uint collisionCount = 0;
            ref int bucket = ref GetBucket(hashCode);
            int last = -1;
            int i = bucket - 1;
            while (i >= 0)
            {
                ref Entry entry = ref entries[i];
                if (entry.HashCode == hashCode && KeyEquals(entry.Key, key))
                {
                    if (last < 0) bucket = entry.Next + 1;
                    else entries[last].Next = entry.Next;
                    value = entry.Value;
                    entry.Next = StartOfFreeList - _freeList;
                    entry.Key = default;
                    entry.Value = default!;
                    _freeList = i;
                    _freeCount++;
                    return true;
                }
                last = i;
                i = entry.Next;
                collisionCount++;
                if (collisionCount > (uint)entries.Length) ThrowConcurrentOperations();
            }
        }
        value = default;
        return false;
    }

    /// <summary>Removes every key. The capacity stays.</summary>
    public void Clear()
    {
        int count = _count;
        if (count > 0)
        {
            Array.Clear(_buckets!, 0, _buckets!.Length);
            _count = 0;
            _freeList = -1;
            _freeCount = 0;
            Array.Clear(_entries!, 0, count);
        }
        _version++;
    }

    /// <summary>Makes room for at least <paramref name="capacity"/> keys without growing again.</summary>
    /// <returns>The new capacity.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="capacity"/> is negative.</exception>
    public int EnsureCapacity(int capacity)
    {
        if (capacity < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(capacity));
        int currentCapacity = _entries is null ? 0 : _entries.Length;
        if (currentCapacity >= capacity) return currentCapacity;
        _version++;
        if (_buckets is null) return Initialize(capacity);
        int newSize = HashHelpers.GetPrime(capacity);
        Resize(newSize, forceNewHashCodes: false);
        return newSize;
    }

    /// <summary>Shrinks the capacity to what <see cref="Count"/> keys need.</summary>
    public void TrimExcess() => TrimExcess(Count);

    /// <summary>Shrinks the capacity to what <paramref name="capacity"/> keys need.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="capacity"/> is less than <see cref="Count"/>.</exception>
    public void TrimExcess(int capacity)
    {
        if (capacity < Count) ThrowHelper.ThrowArgumentOutOfRange(nameof(capacity));
        int newSize = HashHelpers.GetPrime(capacity);
        Entry[]? oldEntries = _entries;
        int currentCapacity = oldEntries is null ? 0 : oldEntries.Length;
        if (newSize >= currentCapacity) return;

        int oldCount = _count;
        _version++;
        Initialize(newSize);
        Entry[] entries = _entries!;
        int newCount = 0;
        for (int i = 0; i < oldCount; i++)
        {
            uint hashCode = oldEntries![i].HashCode;
            if (oldEntries[i].Next >= -1)
            {
                ref Entry entry = ref entries[newCount];
                entry = oldEntries[i];
                ref int bucket = ref GetBucket(hashCode);
                entry.Next = bucket - 1;
                bucket = newCount + 1;
                newCount++;
            }
        }
        _count = newCount;
        _freeCount = 0;
    }

    /// <summary>Returns a non-allocating enumerator over the entries.</summary>
    public Enumerator GetEnumerator() => new(this);

    IEnumerator<KeyValuePair<Stringlet, TValue>> IEnumerable<KeyValuePair<Stringlet, TValue>>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    void ICollection<KeyValuePair<Stringlet, TValue>>.Add(KeyValuePair<Stringlet, TValue> item) => Add(item.Key, item.Value);

    bool ICollection<KeyValuePair<Stringlet, TValue>>.Contains(KeyValuePair<Stringlet, TValue> item)
    {
        ThrowIfNull(item.Key);
        int i = FindEntry(item.Key);
        return i >= 0 && EqualityComparer<TValue>.Default.Equals(_entries![i].Value, item.Value);
    }

    bool ICollection<KeyValuePair<Stringlet, TValue>>.Remove(KeyValuePair<Stringlet, TValue> item)
    {
        ThrowIfNull(item.Key);
        int i = FindEntry(item.Key);
        if (i >= 0 && EqualityComparer<TValue>.Default.Equals(_entries![i].Value, item.Value))
        {
            Remove(item.Key);
            return true;
        }
        return false;
    }

    void ICollection<KeyValuePair<Stringlet, TValue>>.CopyTo(KeyValuePair<Stringlet, TValue>[] array, int arrayIndex)
    {
        CheckCopyTo(array, arrayIndex);
        Entry[]? entries = _entries;
        for (int i = 0; i < _count; i++)
        {
            if (entries![i].Next >= -1) array[arrayIndex++] = new KeyValuePair<Stringlet, TValue>(entries[i].Key, entries[i].Value);
        }
    }

    private void CheckCopyTo(Array? array, int index)
    {
        if (array is null) ThrowHelper.ThrowArgumentNull(nameof(array));
        if ((uint)index > (uint)array!.Length) ThrowHelper.ThrowArgumentOutOfRange(nameof(index));
        if (array.Length - index < Count) ThrowHelper.ThrowArgument("Destination array is not long enough to copy all the items in the collection.", nameof(array));
    }

    private int Initialize(int capacity)
    {
        int size = HashHelpers.GetPrime(capacity);
        _freeList = -1;
        _buckets = new int[size];
        _entries = new Entry[size];
        if (IntPtr.Size == 8) _fastModMultiplier = HashHelpers.GetFastModMultiplier((uint)size);
        return size;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private uint Hash(ReadOnlySpan<char> key)
    {
        if (_randomized) return (uint)DictionaryHashing.Randomized(key, _ignoreCase);
        if (FastHashOverride is not null) return (uint)FastHashOverride(key);
        return (uint)(_ignoreCase ? DictionaryHashing.FastIgnoreCase(key) : DictionaryHashing.FastOrdinal(key));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ref int GetBucket(uint hashCode)
    {
        int[] buckets = _buckets!;
        if (IntPtr.Size == 8) return ref buckets[HashHelpers.FastMod(hashCode, (uint)buckets.Length, _fastModMultiplier)];
        return ref buckets[hashCode % (uint)buckets.Length];
    }

    private int FindEntry(ReadOnlySpan<char> key)
    {
        if (_buckets is null) return -1;
        Entry[] entries = _entries!;
        uint hashCode = Hash(key);
        int i = GetBucket(hashCode) - 1;
        uint collisionCount = 0;
        do
        {
            if ((uint)i >= (uint)entries.Length) return -1;
            ref Entry entry = ref entries[i];
            if (entry.HashCode == hashCode && DictionaryHashing.Equal(entry.Key.AsSpan(), key, _ignoreCase)) return i;
            i = entry.Next;
            collisionCount++;
        }
        while (collisionCount <= (uint)entries.Length);
        ThrowConcurrentOperations();
        return -1;
    }

#if NET6_0_OR_GREATER
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int FindEntry(Stringlet key) => FindEntry(key.AsSpan());

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private uint Hash(Stringlet key) => Hash(key.AsSpan());

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool KeyEquals(Stringlet stored, Stringlet key) => DictionaryHashing.Equal(stored.AsSpan(), key.AsSpan(), _ignoreCase);
#else
    // On .NET Framework, Stringlet keys are hashed and compared by reading their strings, not portable spans, which cost
    // about twice as much per char (change netframework-fast-path). Both ways give the same hash for the same chars, so
    // the span overloads find keys added as Stringlets and the reverse.
    private int FindEntry(Stringlet key)
    {
        if (DictionaryHashing.RuntimeHashes) return FindEntry(key.AsSpan());
        if (_buckets is null) return -1;
        Entry[] entries = _entries!;
        uint hashCode = Hash(key);
        int i = GetBucket(hashCode) - 1;
        uint collisionCount = 0;
        do
        {
            if ((uint)i >= (uint)entries.Length) return -1;
            ref Entry entry = ref entries[i];
            if (entry.HashCode == hashCode && KeyEquals(entry.Key, key)) return i;
            i = entry.Next;
            collisionCount++;
        }
        while (collisionCount <= (uint)entries.Length);
        ThrowConcurrentOperations();
        return -1;
    }

    private uint Hash(Stringlet key)
    {
        if (DictionaryHashing.RuntimeHashes || _randomized || FastHashOverride is not null) return Hash(key.AsSpan());
        string value = key.OriginalString!;
        return (uint)(_ignoreCase
            ? DictionaryHashing.FastIgnoreCase(value, key.Start, key.Length)
            : DictionaryHashing.FastOrdinal(value, key.Start, key.Length));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool KeyEquals(Stringlet stored, Stringlet key)
    {
        if (DictionaryHashing.RuntimeHashes) return DictionaryHashing.Equal(stored.AsSpan(), key.AsSpan(), _ignoreCase);
        int length = key.Length;
        return stored.Length == length
            && DictionaryHashing.Equal(stored.OriginalString!, stored.Start, key.OriginalString!, key.Start, length, _ignoreCase);
    }
#endif

    private bool TryInsert(Stringlet key, TValue value, InsertionBehavior behavior)
    {
        if (_buckets is null) Initialize(0);
        Entry[] entries = _entries!;
        uint hashCode = Hash(key);
        uint collisionCount = 0;
        ref int bucket = ref GetBucket(hashCode);
        int i = bucket - 1;
        while ((uint)i < (uint)entries.Length)
        {
            ref Entry existing = ref entries[i];
            if (existing.HashCode == hashCode && KeyEquals(existing.Key, key))
            {
                if (behavior == InsertionBehavior.OverwriteExisting)
                {
                    existing.Value = value;
                    return true;
                }
                if (behavior == InsertionBehavior.ThrowOnExisting)
                {
                    ThrowHelper.ThrowArgument($"An item with the same key has already been added. Key: {key.ToString()}");
                }
                return false;
            }
            i = existing.Next;
            collisionCount++;
            if (collisionCount > (uint)entries.Length) ThrowConcurrentOperations();
        }

        int index;
        if (_freeCount > 0)
        {
            index = _freeList;
            _freeList = StartOfFreeList - entries[_freeList].Next;
            _freeCount--;
        }
        else
        {
            int count = _count;
            if (count == entries.Length)
            {
                Resize(HashHelpers.ExpandPrime(count), forceNewHashCodes: false);
                bucket = ref GetBucket(hashCode);
            }
            index = count;
            _count = count + 1;
            entries = _entries!;
        }

        ref Entry entry = ref entries[index];
        entry.HashCode = hashCode;
        entry.Next = bucket - 1;
        entry.Key = _retainedThreshold >= 0 ? key.Detach(_retainedThreshold) : key;
        entry.Value = value;
        bucket = index + 1;
        _version++;

        // Hash flooding: one chain is too long for the fast hash, so switch to the randomized one for good.
        if (collisionCount > HashCollisionThreshold && !_randomized)
        {
            _randomized = true;
            Resize(entries.Length, forceNewHashCodes: true);
        }
        return true;
    }

    private void Resize(int newSize, bool forceNewHashCodes)
    {
        var entries = new Entry[newSize];
        int count = _count;
        Array.Copy(_entries!, entries, count);

        if (forceNewHashCodes)
        {
            for (int i = 0; i < count; i++)
            {
                if (entries[i].Next >= -1) entries[i].HashCode = Hash(entries[i].Key.AsSpan());
            }
        }

        _buckets = new int[newSize];
        if (IntPtr.Size == 8) _fastModMultiplier = HashHelpers.GetFastModMultiplier((uint)newSize);
        for (int i = 0; i < count; i++)
        {
            if (entries[i].Next >= -1)
            {
                ref int bucket = ref GetBucket(entries[i].HashCode);
                entries[i].Next = bucket - 1;
                bucket = i + 1;
            }
        }
        _entries = entries;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void ThrowIfNull(Stringlet key)
    {
        if (key.IsNull) ThrowHelper.ThrowArgumentNull(nameof(key));
    }

    [DoesNotReturn]
    private static void ThrowConcurrentOperations() =>
        throw new InvalidOperationException("Operations that change non-concurrent collections must have exclusive access. A concurrent update was performed on this collection and corrupted its state. The collection's state is no longer correct.");

    [DoesNotReturn]
    private static void ThrowVersionChanged() =>
        throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");

    [DoesNotReturn]
    private static void ThrowEnumerationNotStarted() =>
        throw new InvalidOperationException("Enumeration has either not started or has already finished.");

    /// <summary>Enumerates the entries of a <see cref="StringletDictionary{TValue}"/> without allocating.</summary>
    public struct Enumerator : IEnumerator<KeyValuePair<Stringlet, TValue>>
    {
        private readonly StringletDictionary<TValue> _dictionary;
        private readonly int _version;
        private int _index;
        private KeyValuePair<Stringlet, TValue> _current;

        internal Enumerator(StringletDictionary<TValue> dictionary)
        {
            _dictionary = dictionary;
            _version = dictionary._version;
            _index = 0;
            _current = default;
        }

        /// <summary>The current entry.</summary>
        public readonly KeyValuePair<Stringlet, TValue> Current => _current;

        readonly object IEnumerator.Current
        {
            get
            {
                if (_index == 0 || _index == _dictionary._count + 1) ThrowEnumerationNotStarted();
                return _current;
            }
        }

        /// <summary>Moves to the next entry.</summary>
        /// <exception cref="InvalidOperationException">A key was added or the dictionary was cleared or resized since enumeration began.</exception>
        public bool MoveNext()
        {
            if (_version != _dictionary._version) ThrowVersionChanged();
            while ((uint)_index < (uint)_dictionary._count)
            {
                ref Entry entry = ref _dictionary._entries![_index++];
                if (entry.Next >= -1)
                {
                    _current = new KeyValuePair<Stringlet, TValue>(entry.Key, entry.Value);
                    return true;
                }
            }
            _index = _dictionary._count + 1;
            _current = default;
            return false;
        }

        void IEnumerator.Reset()
        {
            if (_version != _dictionary._version) ThrowVersionChanged();
            _index = 0;
            _current = default;
        }

        /// <summary>Does nothing.</summary>
        public readonly void Dispose()
        {
        }
    }

    /// <summary>The keys of a <see cref="StringletDictionary{TValue}"/>, a read-only view.</summary>
    [DebuggerDisplay("Count = {Count}")]
    public sealed class KeyCollection : ICollection<Stringlet>, IReadOnlyCollection<Stringlet>
    {
        private readonly StringletDictionary<TValue> _dictionary;

        internal KeyCollection(StringletDictionary<TValue> dictionary) => _dictionary = dictionary;

        /// <summary>The number of keys.</summary>
        public int Count => _dictionary.Count;

        bool ICollection<Stringlet>.IsReadOnly => true;

        /// <summary>Returns a non-allocating enumerator over the keys.</summary>
        public Enumerator GetEnumerator() => new(_dictionary);

        IEnumerator<Stringlet> IEnumerable<Stringlet>.GetEnumerator() => GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        /// <summary>Copies the keys to <paramref name="array"/> starting at <paramref name="index"/>.</summary>
        public void CopyTo(Stringlet[] array, int index)
        {
            _dictionary.CheckCopyTo(array, index);
            Entry[]? entries = _dictionary._entries;
            for (int i = 0; i < _dictionary._count; i++)
            {
                if (entries![i].Next >= -1) array[index++] = entries[i].Key;
            }
        }

        bool ICollection<Stringlet>.Contains(Stringlet item) => _dictionary.ContainsKey(item);

        void ICollection<Stringlet>.Add(Stringlet item) => throw new NotSupportedException("Mutating a key collection derived from a dictionary is not allowed.");

        bool ICollection<Stringlet>.Remove(Stringlet item) => throw new NotSupportedException("Mutating a key collection derived from a dictionary is not allowed.");

        void ICollection<Stringlet>.Clear() => throw new NotSupportedException("Mutating a key collection derived from a dictionary is not allowed.");

        /// <summary>Enumerates the keys without allocating.</summary>
        public struct Enumerator : IEnumerator<Stringlet>
        {
            private StringletDictionary<TValue>.Enumerator _inner;

            internal Enumerator(StringletDictionary<TValue> dictionary) => _inner = new StringletDictionary<TValue>.Enumerator(dictionary);

            /// <summary>The current key.</summary>
            public readonly Stringlet Current => _inner.Current.Key;

            readonly object IEnumerator.Current => ((IEnumerator)_inner).Current is KeyValuePair<Stringlet, TValue> pair ? pair.Key : default(Stringlet);

            /// <summary>Moves to the next key.</summary>
            public bool MoveNext() => _inner.MoveNext();

            void IEnumerator.Reset() => ((IEnumerator)_inner).Reset();

            /// <summary>Does nothing.</summary>
            public readonly void Dispose()
            {
            }
        }
    }

    /// <summary>The values of a <see cref="StringletDictionary{TValue}"/>, a read-only view.</summary>
    [DebuggerDisplay("Count = {Count}")]
    public sealed class ValueCollection : ICollection<TValue>, IReadOnlyCollection<TValue>
    {
        private readonly StringletDictionary<TValue> _dictionary;

        internal ValueCollection(StringletDictionary<TValue> dictionary) => _dictionary = dictionary;

        /// <summary>The number of values.</summary>
        public int Count => _dictionary.Count;

        bool ICollection<TValue>.IsReadOnly => true;

        /// <summary>Returns a non-allocating enumerator over the values.</summary>
        public Enumerator GetEnumerator() => new(_dictionary);

        IEnumerator<TValue> IEnumerable<TValue>.GetEnumerator() => GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        /// <summary>Copies the values to <paramref name="array"/> starting at <paramref name="index"/>.</summary>
        public void CopyTo(TValue[] array, int index)
        {
            _dictionary.CheckCopyTo(array, index);
            Entry[]? entries = _dictionary._entries;
            for (int i = 0; i < _dictionary._count; i++)
            {
                if (entries![i].Next >= -1) array[index++] = entries[i].Value;
            }
        }

        bool ICollection<TValue>.Contains(TValue item) => _dictionary.ContainsValue(item);

        void ICollection<TValue>.Add(TValue item) => throw new NotSupportedException("Mutating a value collection derived from a dictionary is not allowed.");

        bool ICollection<TValue>.Remove(TValue item) => throw new NotSupportedException("Mutating a value collection derived from a dictionary is not allowed.");

        void ICollection<TValue>.Clear() => throw new NotSupportedException("Mutating a value collection derived from a dictionary is not allowed.");

        /// <summary>Enumerates the values without allocating.</summary>
        public struct Enumerator : IEnumerator<TValue>
        {
            private StringletDictionary<TValue>.Enumerator _inner;

            internal Enumerator(StringletDictionary<TValue> dictionary) => _inner = new StringletDictionary<TValue>.Enumerator(dictionary);

            /// <summary>The current value.</summary>
            public readonly TValue Current => _inner.Current.Value;

            readonly object? IEnumerator.Current => ((IEnumerator)_inner).Current is KeyValuePair<Stringlet, TValue> pair ? pair.Value : default;

            /// <summary>Moves to the next value.</summary>
            public bool MoveNext() => _inner.MoveNext();

            void IEnumerator.Reset() => ((IEnumerator)_inner).Reset();

            /// <summary>Does nothing.</summary>
            public readonly void Dispose()
            {
            }
        }
    }
}

/// <summary>Test seam for <see cref="StringletDictionary{TValue}"/>'s fast hash.</summary>
internal delegate int DictionaryHashOverride(ReadOnlySpan<char> key);

internal sealed class StringletDictionaryDebugView<TValue>
{
    private readonly StringletDictionary<TValue> _dictionary;

    public StringletDictionaryDebugView(StringletDictionary<TValue> dictionary) => _dictionary = dictionary;

    [DebuggerBrowsable(DebuggerBrowsableState.RootHidden)]
    public KeyValuePair<Stringlet, TValue>[] Items
    {
        get
        {
            var items = new KeyValuePair<Stringlet, TValue>[_dictionary.Count];
            ((ICollection<KeyValuePair<Stringlet, TValue>>)_dictionary).CopyTo(items, 0);
            return items;
        }
    }
}

/// <summary>Prime sizes and fast modulo for <see cref="StringletDictionary{TValue}"/>; ported from dotnet/runtime's HashHelpers (MIT).</summary>
internal static class HashHelpers
{
    private const int HashPrime = 101;
    private const int MaxPrimeArrayLength = 0x7FFFFFC3;

    private static readonly int[] s_primes =
    {
        3, 7, 11, 17, 23, 29, 37, 47, 59, 71, 89, 107, 131, 163, 197, 239, 293, 353, 431, 521, 631, 761, 919,
        1103, 1327, 1597, 1931, 2333, 2801, 3371, 4049, 4861, 5839, 7013, 8419, 10103, 12143, 14591,
        17519, 21023, 25229, 30293, 36353, 43627, 52361, 62851, 75431, 90523, 108631, 130363, 156437,
        187751, 225307, 270371, 324449, 389357, 467237, 560689, 672827, 807403, 968897, 1162687, 1395263,
        1674319, 2009191, 2411033, 2893249, 3471899, 4166287, 4999559, 5999471, 7199369,
    };

    internal static bool IsPrime(int candidate)
    {
        if ((candidate & 1) != 0)
        {
            int limit = (int)Math.Sqrt(candidate);
            for (int divisor = 3; divisor <= limit; divisor += 2)
            {
                if (candidate % divisor == 0) return false;
            }
            return true;
        }
        return candidate == 2;
    }

    internal static int GetPrime(int min)
    {
        foreach (int prime in s_primes)
        {
            if (prime >= min) return prime;
        }
        for (int i = min | 1; i < int.MaxValue; i += 2)
        {
            if (IsPrime(i) && (i - 1) % HashPrime != 0) return i;
        }
        return min;
    }

    internal static int ExpandPrime(int oldSize)
    {
        int newSize = 2 * oldSize;
        if ((uint)newSize > MaxPrimeArrayLength && MaxPrimeArrayLength > oldSize) return MaxPrimeArrayLength;
        return GetPrime(newSize);
    }

    internal static ulong GetFastModMultiplier(uint divisor) => ulong.MaxValue / divisor + 1;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static uint FastMod(uint value, uint divisor, ulong multiplier) =>
        (uint)(((((multiplier * value) >> 32) + 1) * divisor) >> 32);
}
