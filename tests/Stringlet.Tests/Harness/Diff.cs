using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Stringlets.Tests;

/// <summary>Differential testing: runs an operation on a string and on a Stringlet, and requires identical outcomes.</summary>
public static class Diff
{
    public static readonly string[] CultureNames = { "", "en-US", "tr-TR" };

    /// <summary>
    /// How many times a mismatch is re-evaluated before it counts. Culture-sensitive LastIndexOf in the BCL (ICU on Windows,
    /// observed on .NET 8, 10 and 11) occasionally returns a wrong result that depends on the previous call and is not repeated
    /// when the identical call is made again (it can even alternate call by call); a genuine fidelity bug is deterministic and
    /// survives the retries.
    /// </summary>
    public const int Retries = 3;

    /// <summary>Runs <paramref name="check"/> once under each test culture (invariant, en-US, tr-TR).</summary>
    public static void InCultures(Action check)
    {
        CultureInfo old = CultureInfo.CurrentCulture;
        try
        {
            foreach (string name in CultureNames)
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(name);
                check();
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = old;
        }
    }

    /// <summary>Asserts the string oracle and the Stringlet produce the same value, or throw the same exception type.</summary>
    public static void Same(Func<object?> onString, Func<object?> onStringlet, Func<string> describe)
    {
        Outcome expected = Run(onString);
        Outcome actual = Run(onStringlet);
        if (!expected.Matches(actual) && !AgreeOnRetry(onString, onStringlet, expected, actual))
        {
            throw new DiffException($"{describe()} [culture '{CultureInfo.CurrentCulture.Name}']{Environment.NewLine}  string:    {expected}{Environment.NewLine}  Stringlet: {actual}");
        }
    }

    /// <summary>
    /// Re-evaluates both sides a few times (in varying order, since the BCL glitch can alternate call by call) and accepts the
    /// pair if any string outcome equals any Stringlet outcome. A deterministic mismatch never produces a shared outcome.
    /// </summary>
    private static bool AgreeOnRetry(Func<object?> onString, Func<object?> onStringlet, Outcome firstExpected, Outcome firstActual)
    {
        var expected = new List<Outcome> { firstExpected };
        var actual = new List<Outcome> { firstActual };
        for (int retry = 0; retry < Retries; retry++)
        {
            if (retry % 2 == 0)
            {
                actual.Add(Run(onStringlet));
                expected.Add(Run(onString));
            }
            else
            {
                expected.Add(Run(onString));
                expected.Add(Run(onString));
                actual.Add(Run(onStringlet));
                actual.Add(Run(onStringlet));
            }
        }
        return expected.Any(e => actual.Any(e.Matches));
    }

    private static Outcome Run(Func<object?> f)
    {
        try
        {
            return new Outcome(Normalize(f()), null);
        }
        catch (Exception ex)
        {
            return new Outcome(null, ex.GetType());
        }
    }

    /// <summary>Maps Stringlet results to strings so they compare with string results.</summary>
    public static object? Normalize(object? value) => value switch
    {
        Stringlet s => s.IsNull ? null : s.ToString(),
        Stringlet[] arr => arr.Select(x => (string?)Normalize(x)).ToArray(),
        IEnumerable<Stringlet> seq => seq.Select(x => (string?)Normalize(x)).ToArray(),
        _ => value,
    };

    private sealed class Outcome
    {
        private readonly object? _value;
        private readonly Type? _exception;

        public Outcome(object? value, Type? exception)
        {
            _value = value;
            _exception = exception;
        }

        public bool Matches(Outcome other)
        {
            if (_exception is not null || other._exception is not null) return _exception == other._exception;
            if (_value is string[] a && other._value is string?[] b) return a.SequenceEqual(b);
            if (_value is char[] ca && other._value is char[] cb) return ca.SequenceEqual(cb);
            return Equals(_value, other._value);
        }

        public override string ToString()
        {
            if (_exception is not null) return "throws " + _exception.Name;
            return _value switch
            {
                null => "null",
                string s => Slice.Escape(s),
                string?[] arr => "[" + string.Join(", ", arr.Select(Slice.Escape)) + "]",
                char[] chars => "char[] " + Slice.Escape(new string(chars)),
                _ => _value.ToString() ?? "",
            };
        }
    }
}

public sealed class DiffException : Exception
{
    public DiffException(string message) : base(message)
    {
    }
}
