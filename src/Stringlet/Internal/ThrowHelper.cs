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

    // Through, Until and Between: the parameter is always "other", and the message points to the Try form.
    [DoesNotReturn]
    internal static void ThrowRange(Stringlet.RangeStatus status, string method)
    {
        const string paramName = "other";
        switch (status)
        {
            case Stringlet.RangeStatus.NullOther:
                throw new ArgumentNullException(paramName);
            case Stringlet.RangeStatus.DifferentSource:
                throw new ArgumentException(
                    $"{paramName} is not a slice of the same string as this Stringlet. Use Try{method}, or check SharesSourceWith first.",
                    paramName);
            default:
                throw new ArgumentOutOfRangeException(paramName,
                    method switch
                    {
                        "Through" => $"{paramName} ends before this Stringlet starts. Use Try{method} when the order is not known.",
                        "Until" => $"{paramName} starts before this Stringlet starts. Use Try{method} when the order is not known.",
                        _ => $"{paramName} starts before this Stringlet ends. Use Try{method} when the order is not known.",
                    });
        }
    }

    [DoesNotReturn]
    internal static void ThrowOutOfMemory() => throw new OutOfMemoryException();
}
