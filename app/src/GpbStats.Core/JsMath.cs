using System.Globalization;

namespace GpbStats.Core;

/// <summary>
/// Number handling as the web viewer does it in JavaScript, so results match it to the bit.
/// </summary>
internal static class JsMath
{
    /// <summary>JavaScript's Math.round: halves go up, unlike Math.Round's banker's rounding.</summary>
    public static double Round(double value) => Math.Floor(value + 0.5);

    /// <summary>JavaScript's Number(text): blank is 0, anything unparsable is NaN.</summary>
    public static double ParseNumber(string text)
    {
        var trimmed = text.AsSpan().Trim();
        if (trimmed.IsEmpty)
        {
            return 0;
        }

        return double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? value
            : double.NaN;
    }

    /// <summary>
    /// JavaScript's +x.toFixed(digits): rounded to that many decimals from the exact stored
    /// value. An exact tie goes to the larger number, where .NET's formatting goes to even.
    /// </summary>
    public static double RoundToDecimals(double value, int digits)
    {
        if (!double.IsFinite(value))
        {
            return value;
        }

        // Every finite double has a finite decimal expansion; 1100 digits hold any of them
        var exact = value.ToString("F1100", CultureInfo.InvariantCulture);
        var cut = exact.IndexOf('.', StringComparison.Ordinal) + 1 + digits;
        var isTie = exact[cut..].TrimEnd('0') == "5";
        if (!isTie)
        {
            return double.Parse(value.ToString("F" + digits, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        }

        // Truncated digits, then one unit up for positive values (the larger of the two)
        var truncated = decimal.Parse(exact[..cut], CultureInfo.InvariantCulture);
        var unit = value > 0 ? 1m / (decimal)Math.Pow(10, digits) : 0m;
        return (double)(truncated + unit);
    }

    /// <summary>The middle element of a list sorted ascending (the upper one for even counts).</summary>
    public static double UpperMedian(IEnumerable<double> values)
    {
        var sorted = values.Order().ToArray();
        return sorted.Length == 0 ? double.NaN : sorted[sorted.Length >> 1];
    }
}
