using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
#if NET8_0_OR_GREATER
using System.Collections.Frozen;
#endif

namespace Stringlets;

/// <summary>
/// Looks up string-keyed dictionaries and string sets by a <see cref="Stringlet"/> key, and gets a set's own string
/// instance with <c>TryGetValue</c> (net6.0 and later builds). Each result equals the lookup
/// with <c>key.ToString()</c> under the collection's own comparer. A key that covers its whole string never allocates;
/// in .NET 10 and later builds, a slice doesn't allocate either when the comparer supports <see cref="ReadOnlySpan{T}"/>
/// alternate lookup. Otherwise the key is converted to a string first. The null state is looked up as a null string,
/// so dictionaries throw <see cref="ArgumentNullException"/> for it and sets answer as they would for null.
/// </summary>
/// <example>
/// <code>
/// var ages = new Dictionary&lt;string, int&gt; { ["ada"] = 36 };
/// Stringlet key = "name=ada".AsStringlet().After('=');
/// Console.WriteLine(ages.TryGetValue(key, out int age)); // True (no string allocated for the lookup)
/// Console.WriteLine(age); // 36
/// </code>
/// </example>
public static class StringletCollectionExtensions
{
    // Dictionary<string, TValue>

    /// <summary>Gets the value for <paramref name="key"/>, like <see cref="Dictionary{TKey, TValue}.TryGetValue"/>.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="dictionary"/> is null, or <paramref name="key"/> is the null state.</exception>
    public static bool TryGetValue<TValue>(this Dictionary<string, TValue> dictionary, Stringlet key, [MaybeNullWhen(false)] out TValue value)
    {
        if (dictionary is null) ThrowHelper.ThrowArgumentNull(nameof(dictionary));
        if (key.IsWholeString || key.IsNull) return dictionary.TryGetValue(key.OriginalString!, out value);
#if NET9_0_OR_GREATER
        if (dictionary.TryGetAlternateLookup<ReadOnlySpan<char>>(out var lookup)) return lookup.TryGetValue(key.AsSpan(), out value);
#endif
        return dictionary.TryGetValue(key.ToString(), out value);
    }

    /// <summary>Determines whether the dictionary contains <paramref name="key"/>.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="dictionary"/> is null, or <paramref name="key"/> is the null state.</exception>
    public static bool ContainsKey<TValue>(this Dictionary<string, TValue> dictionary, Stringlet key) => dictionary.TryGetValue(key, out _);

    /// <summary>Gets the value for <paramref name="key"/>, or <see langword="default"/> if it is not found.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="dictionary"/> is null, or <paramref name="key"/> is the null state.</exception>
    public static TValue? GetValueOrDefault<TValue>(this Dictionary<string, TValue> dictionary, Stringlet key) =>
        dictionary.TryGetValue(key, out TValue? value) ? value : default;

    /// <summary>Gets the value for <paramref name="key"/>, or <paramref name="defaultValue"/> if it is not found.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="dictionary"/> is null, or <paramref name="key"/> is the null state.</exception>
    public static TValue GetValueOrDefault<TValue>(this Dictionary<string, TValue> dictionary, Stringlet key, TValue defaultValue) =>
        dictionary.TryGetValue(key, out TValue? value) ? value : defaultValue;

    // ConcurrentDictionary<string, TValue>

    /// <summary>Gets the value for <paramref name="key"/>, like <see cref="ConcurrentDictionary{TKey, TValue}.TryGetValue"/>.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="dictionary"/> is null, or <paramref name="key"/> is the null state.</exception>
    public static bool TryGetValue<TValue>(this ConcurrentDictionary<string, TValue> dictionary, Stringlet key, [MaybeNullWhen(false)] out TValue value)
    {
        if (dictionary is null) ThrowHelper.ThrowArgumentNull(nameof(dictionary));
        if (key.IsWholeString || key.IsNull) return dictionary.TryGetValue(key.OriginalString!, out value);
#if NET9_0_OR_GREATER
        if (dictionary.TryGetAlternateLookup<ReadOnlySpan<char>>(out var lookup)) return lookup.TryGetValue(key.AsSpan(), out value);
#endif
        return dictionary.TryGetValue(key.ToString(), out value);
    }

    /// <summary>Determines whether the dictionary contains <paramref name="key"/>.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="dictionary"/> is null, or <paramref name="key"/> is the null state.</exception>
    public static bool ContainsKey<TValue>(this ConcurrentDictionary<string, TValue> dictionary, Stringlet key) => dictionary.TryGetValue(key, out _);

    /// <summary>Gets the value for <paramref name="key"/>, or <see langword="default"/> if it is not found.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="dictionary"/> is null, or <paramref name="key"/> is the null state.</exception>
    public static TValue? GetValueOrDefault<TValue>(this ConcurrentDictionary<string, TValue> dictionary, Stringlet key) =>
        dictionary.TryGetValue(key, out TValue? value) ? value : default;

    /// <summary>Gets the value for <paramref name="key"/>, or <paramref name="defaultValue"/> if it is not found.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="dictionary"/> is null, or <paramref name="key"/> is the null state.</exception>
    public static TValue GetValueOrDefault<TValue>(this ConcurrentDictionary<string, TValue> dictionary, Stringlet key, TValue defaultValue) =>
        dictionary.TryGetValue(key, out TValue? value) ? value : defaultValue;

#if NET8_0_OR_GREATER
    // FrozenDictionary<string, TValue>

    /// <summary>Gets the value for <paramref name="key"/>, like <see cref="FrozenDictionary{TKey, TValue}.TryGetValue"/>.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="dictionary"/> is null, or <paramref name="key"/> is the null state.</exception>
    public static bool TryGetValue<TValue>(this FrozenDictionary<string, TValue> dictionary, Stringlet key, [MaybeNullWhen(false)] out TValue value)
    {
        if (dictionary is null) ThrowHelper.ThrowArgumentNull(nameof(dictionary));
        if (key.IsWholeString || key.IsNull) return dictionary.TryGetValue(key.OriginalString!, out value);
#if NET9_0_OR_GREATER
        if (dictionary.TryGetAlternateLookup<ReadOnlySpan<char>>(out var lookup)) return lookup.TryGetValue(key.AsSpan(), out value);
#endif
        return dictionary.TryGetValue(key.ToString(), out value);
    }

    /// <summary>Determines whether the dictionary contains <paramref name="key"/>.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="dictionary"/> is null, or <paramref name="key"/> is the null state.</exception>
    public static bool ContainsKey<TValue>(this FrozenDictionary<string, TValue> dictionary, Stringlet key) => dictionary.TryGetValue(key, out _);

    /// <summary>Gets the value for <paramref name="key"/>, or <see langword="default"/> if it is not found.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="dictionary"/> is null, or <paramref name="key"/> is the null state.</exception>
    public static TValue? GetValueOrDefault<TValue>(this FrozenDictionary<string, TValue> dictionary, Stringlet key) =>
        dictionary.TryGetValue(key, out TValue? value) ? value : default;

    /// <summary>Gets the value for <paramref name="key"/>, or <paramref name="defaultValue"/> if it is not found.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="dictionary"/> is null, or <paramref name="key"/> is the null state.</exception>
    public static TValue GetValueOrDefault<TValue>(this FrozenDictionary<string, TValue> dictionary, Stringlet key, TValue defaultValue) =>
        dictionary.TryGetValue(key, out TValue? value) ? value : defaultValue;
#endif

    // IReadOnlyDictionary<string, TValue>

    /// <summary>
    /// Gets the value for <paramref name="key"/>, like <see cref="IReadOnlyDictionary{TKey, TValue}.TryGetValue"/>.
    /// A <see cref="Dictionary{TKey, TValue}"/>, <see cref="ConcurrentDictionary{TKey, TValue}"/> or frozen dictionary
    /// behind the interface is looked up as through its own overload.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="dictionary"/> is null, or <paramref name="key"/> is the null state.</exception>
    public static bool TryGetValue<TValue>(this IReadOnlyDictionary<string, TValue> dictionary, Stringlet key, [MaybeNullWhen(false)] out TValue value)
    {
        switch (dictionary)
        {
            case null:
                ThrowHelper.ThrowArgumentNull(nameof(dictionary));
                break;
            case Dictionary<string, TValue> d:
                return d.TryGetValue(key, out value);
            case ConcurrentDictionary<string, TValue> c:
                return c.TryGetValue(key, out value);
#if NET8_0_OR_GREATER
            case FrozenDictionary<string, TValue> f:
                return f.TryGetValue(key, out value);
#endif
        }

        return dictionary.TryGetValue(AsString(key)!, out value);
    }

    /// <summary>Determines whether the dictionary contains <paramref name="key"/>.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="dictionary"/> is null, or <paramref name="key"/> is the null state.</exception>
    public static bool ContainsKey<TValue>(this IReadOnlyDictionary<string, TValue> dictionary, Stringlet key) => dictionary.TryGetValue(key, out _);

    /// <summary>Gets the value for <paramref name="key"/>, or <see langword="default"/> if it is not found.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="dictionary"/> is null, or <paramref name="key"/> is the null state.</exception>
    public static TValue? GetValueOrDefault<TValue>(this IReadOnlyDictionary<string, TValue> dictionary, Stringlet key) =>
        dictionary.TryGetValue(key, out TValue? value) ? value : default;

    /// <summary>Gets the value for <paramref name="key"/>, or <paramref name="defaultValue"/> if it is not found.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="dictionary"/> is null, or <paramref name="key"/> is the null state.</exception>
    public static TValue GetValueOrDefault<TValue>(this IReadOnlyDictionary<string, TValue> dictionary, Stringlet key, TValue defaultValue) =>
        dictionary.TryGetValue(key, out TValue? value) ? value : defaultValue;

    // Sets

    /// <summary>Determines whether the set contains <paramref name="item"/>, like <see cref="HashSet{T}.Contains"/>.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="set"/> is null.</exception>
    public static bool Contains(this HashSet<string> set, Stringlet item)
    {
        if (set is null) ThrowHelper.ThrowArgumentNull(nameof(set));
        if (item.IsWholeString || item.IsNull) return set.Contains(item.OriginalString!);
#if NET9_0_OR_GREATER
        if (set.TryGetAlternateLookup<ReadOnlySpan<char>>(out var lookup)) return lookup.Contains(item.AsSpan());
#endif
        return set.Contains(item.ToString());
    }

#if NET6_0_OR_GREATER
    /// <summary>
    /// Gets the set's own string equal to <paramref name="item"/>, like <see cref="HashSet{T}.TryGetValue"/>. Not in the
    /// netstandard2.0 build, which has no <c>HashSet&lt;T&gt;.TryGetValue</c>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="set"/> is null.</exception>
    public static bool TryGetValue(this HashSet<string> set, Stringlet item, [MaybeNullWhen(false)] out string actualValue)
    {
        if (set is null) ThrowHelper.ThrowArgumentNull(nameof(set));
        if (item.IsWholeString || item.IsNull) return set.TryGetValue(item.OriginalString!, out actualValue);
#if NET9_0_OR_GREATER
        if (set.TryGetAlternateLookup<ReadOnlySpan<char>>(out var lookup)) return lookup.TryGetValue(item.AsSpan(), out actualValue);
#endif
        return set.TryGetValue(item.ToString(), out actualValue);
    }
#endif

#if NET8_0_OR_GREATER
    /// <summary>Determines whether the set contains <paramref name="item"/>, like <see cref="FrozenSet{T}.Contains"/>.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="set"/> is null.</exception>
    public static bool Contains(this FrozenSet<string> set, Stringlet item)
    {
        if (set is null) ThrowHelper.ThrowArgumentNull(nameof(set));
        if (item.IsWholeString || item.IsNull) return set.Contains(item.OriginalString!);
#if NET9_0_OR_GREATER
        if (set.TryGetAlternateLookup<ReadOnlySpan<char>>(out var lookup)) return lookup.Contains(item.AsSpan());
#endif
        return set.Contains(item.ToString());
    }

    /// <summary>Gets the set's own string equal to <paramref name="item"/>, like <see cref="FrozenSet{T}.TryGetValue"/>.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="set"/> is null.</exception>
    public static bool TryGetValue(this FrozenSet<string> set, Stringlet item, [MaybeNullWhen(false)] out string actualValue)
    {
        if (set is null) ThrowHelper.ThrowArgumentNull(nameof(set));
        if (item.IsWholeString || item.IsNull) return set.TryGetValue(item.OriginalString!, out actualValue);
#if NET9_0_OR_GREATER
        if (set.TryGetAlternateLookup<ReadOnlySpan<char>>(out var lookup)) return lookup.TryGetValue(item.AsSpan(), out actualValue);
#endif
        return set.TryGetValue(item.ToString(), out actualValue);
    }
#endif

#if NET6_0_OR_GREATER
    /// <summary>
    /// Determines whether the set contains <paramref name="item"/>, like <see cref="IReadOnlySet{T}.Contains"/>. A
    /// <see cref="HashSet{T}"/> or frozen set behind the interface is looked up as through its own overload.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="set"/> is null.</exception>
    public static bool Contains(this IReadOnlySet<string> set, Stringlet item)
    {
        switch (set)
        {
            case null:
                ThrowHelper.ThrowArgumentNull(nameof(set));
                break;
            case HashSet<string> h:
                return h.Contains(item);
#if NET8_0_OR_GREATER
            case FrozenSet<string> f:
                return f.Contains(item);
#endif
        }

        return set.Contains(AsString(item)!);
    }
#endif

    /// <summary>The key as a string: null for the null state, and no allocation when the view covers its whole string.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string? AsString(Stringlet key) => key.IsWholeString || key.IsNull ? key.OriginalString : key.ToString();
}
