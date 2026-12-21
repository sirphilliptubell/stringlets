namespace Stringlets;

/// <summary>Creates a <see cref="Stringlet"/> from a <see cref="string"/> in a method chain, like <c>AsSpan</c>.</summary>
/// <example>
/// <code>
/// Stringlet world = "hello world".AsStringlet(6);
/// Console.WriteLine(world); // world
/// Console.WriteLine(world.Start); // 6
/// </code>
/// </example>
public static class StringletStringExtensions
{
    /// <summary>
    /// Returns a view of the whole of <paramref name="value"/> without copying: <c>text.AsStringlet().Left(2)</c>.
    /// A <see langword="null"/> string gives the null state, as the implicit conversion does.
    /// </summary>
    public static Stringlet AsStringlet(this string? value) => new(value);

    /// <summary>Returns a view of <paramref name="value"/> from <paramref name="startIndex"/> to its end, without copying.</summary>
    /// <exception cref="System.ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    /// <exception cref="System.ArgumentOutOfRangeException"><paramref name="startIndex"/> is outside <paramref name="value"/>.</exception>
    public static Stringlet AsStringlet(this string value, int startIndex) => new(value, startIndex);

    /// <summary>Returns a view of a region of <paramref name="value"/>, without copying.</summary>
    /// <exception cref="System.ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    /// <exception cref="System.ArgumentOutOfRangeException">The region falls outside <paramref name="value"/>.</exception>
    public static Stringlet AsStringlet(this string value, int startIndex, int length) => new(value, startIndex, length);
}
