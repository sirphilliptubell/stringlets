using System;
using System.Diagnostics.CodeAnalysis;

namespace Stringlets;

internal static class ThrowHelper
{
    [DoesNotReturn]
    internal static void ThrowArgumentNull(string paramName) => throw new ArgumentNullException(paramName);

    [DoesNotReturn]
    internal static void ThrowArgumentOutOfRange(string paramName) => throw new ArgumentOutOfRangeException(paramName);

    [DoesNotReturn]
    internal static void ThrowArgumentOutOfRange(string paramName, string message) => throw new ArgumentOutOfRangeException(paramName, message);

    [DoesNotReturn]
    internal static void ThrowArgument(string message, string? paramName = null) => throw new ArgumentException(message, paramName);

    [DoesNotReturn]
    internal static void ThrowIndexOutOfRange() => throw new IndexOutOfRangeException();

    [DoesNotReturn]
    internal static void ThrowStringComparison(string paramName = "comparisonType") =>
        throw new ArgumentException("The string comparison type passed in is currently not supported.", paramName);

    [DoesNotReturn]
    internal static void ThrowOutOfMemory() => throw new OutOfMemoryException();
}
