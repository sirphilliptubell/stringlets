using System;
using System.Runtime.CompilerServices;
using System.Text;

namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary>Formats like <see cref="string.Format(string, object)"/>.</summary>
    public static Stringlet Format(Stringlet format, object? arg0)
    {
#if NET8_0_OR_GREATER
        if (format._length >= LongFormat) return new(FormatLong(null, format, 1, arg0, null, null));
#endif
        return new(string.Format(FormatString(format), Arg(arg0)));
    }

    /// <summary>Formats like <see cref="string.Format(string, object, object)"/>.</summary>
    public static Stringlet Format(Stringlet format, object? arg0, object? arg1)
    {
#if NET8_0_OR_GREATER
        if (format._length >= LongFormat) return new(FormatLong(null, format, 2, arg0, arg1, null));
#endif
        return new(string.Format(FormatString(format), Arg(arg0), Arg(arg1)));
    }

    /// <summary>Formats like <see cref="string.Format(string, object, object, object)"/>.</summary>
    public static Stringlet Format(Stringlet format, object? arg0, object? arg1, object? arg2)
    {
#if NET8_0_OR_GREATER
        if (format._length >= LongFormat) return new(FormatLong(null, format, 3, arg0, arg1, arg2));
#endif
        return new(string.Format(FormatString(format), Arg(arg0), Arg(arg1), Arg(arg2)));
    }

    /// <summary>Formats like <see cref="string.Format(string, object[])"/>.</summary>
    public static Stringlet Format(Stringlet format, params object?[] args)
    {
        if (args is null) throw new ArgumentNullException(format.IsNull ? nameof(format) : nameof(args));
#if NET8_0_OR_GREATER
        if (format._length >= LongFormat) return new(FormatLong(null, format, args));
#endif
        return new(string.Format(FormatString(format), Args(args)));
    }

    /// <summary>Formats like <c>string.Format(string, ReadOnlySpan&lt;object?&gt;)</c>.</summary>
    public static Stringlet Format(Stringlet format, params ReadOnlySpan<object?> args)
    {
#if NET8_0_OR_GREATER
        if (format._length >= LongFormat) return new(FormatLong(null, format, args));
#endif
        return new(string.Format(FormatString(format), Args(args)));
    }

    /// <summary>Formats like <see cref="string.Format(IFormatProvider, string, object)"/>.</summary>
    public static Stringlet Format(IFormatProvider? provider, Stringlet format, object? arg0)
    {
#if NET8_0_OR_GREATER
        if (format._length >= LongFormat) return new(FormatLong(provider, format, 1, arg0, null, null));
#endif
        return new(string.Format(provider, FormatString(format), Arg(arg0)));
    }

    /// <summary>Formats like <see cref="string.Format(IFormatProvider, string, object, object)"/>.</summary>
    public static Stringlet Format(IFormatProvider? provider, Stringlet format, object? arg0, object? arg1)
    {
#if NET8_0_OR_GREATER
        if (format._length >= LongFormat) return new(FormatLong(provider, format, 2, arg0, arg1, null));
#endif
        return new(string.Format(provider, FormatString(format), Arg(arg0), Arg(arg1)));
    }

    /// <summary>Formats like <see cref="string.Format(IFormatProvider, string, object, object, object)"/>.</summary>
    public static Stringlet Format(IFormatProvider? provider, Stringlet format, object? arg0, object? arg1, object? arg2)
    {
#if NET8_0_OR_GREATER
        if (format._length >= LongFormat) return new(FormatLong(provider, format, 3, arg0, arg1, arg2));
#endif
        return new(string.Format(provider, FormatString(format), Arg(arg0), Arg(arg1), Arg(arg2)));
    }

    /// <summary>Formats like <see cref="string.Format(IFormatProvider, string, object[])"/>.</summary>
    public static Stringlet Format(IFormatProvider? provider, Stringlet format, params object?[] args)
    {
        if (args is null) throw new ArgumentNullException(format.IsNull ? nameof(format) : nameof(args));
#if NET8_0_OR_GREATER
        if (format._length >= LongFormat) return new(FormatLong(provider, format, args));
#endif
        return new(string.Format(provider, FormatString(format), Args(args)));
    }

    /// <summary>Formats like <c>string.Format(IFormatProvider, string, ReadOnlySpan&lt;object?&gt;)</c>.</summary>
    public static Stringlet Format(IFormatProvider? provider, Stringlet format, params ReadOnlySpan<object?> args)
    {
#if NET8_0_OR_GREATER
        if (format._length >= LongFormat) return new(FormatLong(provider, format, args));
#endif
        return new(string.Format(provider, FormatString(format), Args(args)));
    }

#if NET8_0_OR_GREATER
    /// <summary>Formats like <see cref="string.Format{TArg0}(IFormatProvider, CompositeFormat, TArg0)"/>.</summary>
    public static Stringlet Format<TArg0>(IFormatProvider? provider, CompositeFormat format, TArg0 arg0) => new(string.Format(provider, format, arg0));

    /// <summary>Formats like <see cref="string.Format{TArg0, TArg1}(IFormatProvider, CompositeFormat, TArg0, TArg1)"/>.</summary>
    public static Stringlet Format<TArg0, TArg1>(IFormatProvider? provider, CompositeFormat format, TArg0 arg0, TArg1 arg1) => new(string.Format(provider, format, arg0, arg1));

    /// <summary>Formats like <see cref="string.Format{TArg0, TArg1, TArg2}(IFormatProvider, CompositeFormat, TArg0, TArg1, TArg2)"/>.</summary>
    public static Stringlet Format<TArg0, TArg1, TArg2>(IFormatProvider? provider, CompositeFormat format, TArg0 arg0, TArg1 arg1, TArg2 arg2) => new(string.Format(provider, format, arg0, arg1, arg2));

    /// <summary>Formats like <see cref="string.Format(IFormatProvider, CompositeFormat, object[])"/>.</summary>
    public static Stringlet Format(IFormatProvider? provider, CompositeFormat format, params object?[] args) => new(string.Format(provider, format, args));

    /// <summary>Formats like <c>string.Format(IFormatProvider, CompositeFormat, ReadOnlySpan&lt;object?&gt;)</c>.</summary>
#if NET9_0_OR_GREATER
    public static Stringlet Format(IFormatProvider? provider, CompositeFormat format, params ReadOnlySpan<object?> args) =>
        new(string.Format(provider, format, args));
#else
    public static Stringlet Format(IFormatProvider? provider, CompositeFormat format, params ReadOnlySpan<object?> args) =>
        new(string.Format(provider, format, args.ToArray()));
#endif
#endif

    private static string FormatString(Stringlet format)
    {
        if (format._value is null) ThrowHelper.ThrowArgumentNull(nameof(format));
        return format.ToString();
    }

    // Stringlet arguments format through ISpanFormattable (net6+) or ToString(), both of which give the view's characters.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static object? Arg(object? arg) => arg;

    private static object?[] Args(object?[] args) => args;

#if NET9_0_OR_GREATER
    private static ReadOnlySpan<object?> Args(ReadOnlySpan<object?> args) => args;
#else
    private static object?[] Args(ReadOnlySpan<object?> args) => args.ToArray();
#endif
}
