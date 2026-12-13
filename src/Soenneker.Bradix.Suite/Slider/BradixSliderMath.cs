using System;
using System.Collections.Generic;
using System.Globalization;

namespace Soenneker.Bradix;

internal static class BradixSliderMath
{
    public static IReadOnlyList<double> NormalizeValues(IEnumerable<double>? values, double min, double max)
    {
        if (values is null) return new[] { min };
        if (values is IReadOnlyList<double> list)
        {
            if (list.Count == 0) return new[] { min };
            var result = new double[list.Count];
            for (int i = 0; i < result.Length; i++) result[i] = Clamp(list[i], min, max);
            if (result.Length > 1) Array.Sort(result);
            return result;
        }

        List<double> normalized = [];
        foreach (double value in values)
            normalized.Add(Clamp(value, min, max));

        if (normalized.Count == 0) normalized.Add(min);
        else if (normalized.Count > 1) normalized.Sort();
        return normalized;
    }

    public static double Clamp(double value, double min, double max)
    {
        if (value < min)
            return min;

        if (value > max)
            return max;

        return value;
    }

    public static double ConvertValueToPercentage(double value, double min, double max)
    {
        double range = max - min;

        if (range <= 0)
            return 0;

        double percentage = ((value - min) / range) * 100;
        return Clamp(percentage, 0, 100);
    }

    public static int GetClosestValueIndex(IReadOnlyList<double> values, double nextValue)
    {
        if (values.Count <= 1)
            return 0;

        var closestDistance = double.MaxValue;
        var closestIndex = 0;

        for (var i = 0; i < values.Count; i++)
        {
            double distance = Math.Abs(values[i] - nextValue);

            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestIndex = i;
            }
        }

        return closestIndex;
    }

    public static List<double> GetNextSortedValues(IReadOnlyList<double> previousValues, double nextValue, int atIndex)
    {
        List<double> nextValues = new(previousValues.Count);

        for (var i = 0; i < previousValues.Count; i++)
        {
            nextValues.Add(previousValues[i]);
        }

        if (atIndex < 0 || atIndex >= nextValues.Count)
            return nextValues;

        nextValues[atIndex] = nextValue;
        nextValues.Sort();
        return nextValues;
    }

    public static bool HasMinStepsBetweenValues(IReadOnlyList<double> values, double minStepsBetweenValues)
    {
        if (minStepsBetweenValues <= 0 || values.Count <= 1)
            return true;

        for (var i = 0; i < values.Count - 1; i++)
        {
            if (IsGapTooSmall(values[i], values[i + 1], minStepsBetweenValues))
                return false;
        }

        return true;
    }

    internal static bool IsGapTooSmall(double lower, double upper, double minimumGap)
    {
        double gap = upper - lower;
        if (!(gap < minimumGap)) return false;
        if (gap <= 0 || !double.IsFinite(minimumGap)) return true;

        // Subtracting adjacent decimal grid points (e.g. 0.3 - 0.2) can lose low bits.
        double scale = Math.Max(Math.Abs(lower), Math.Abs(upper));
        double tolerance = Math.Min(minimumGap * 1e-9, scale * 4.440892098500626e-16);
        return minimumGap - gap > tolerance;
    }

    public static int GetDecimalCount(double value)
    {
        Span<char> formatted = stackalloc char[32];

        if (!value.TryFormat(formatted, out int charsWritten, provider: CultureInfo.InvariantCulture))
            return 0;

        ReadOnlySpan<char> formattedSpan = formatted[..charsWritten];
        int exponentSeparatorIndex = formattedSpan.IndexOfAny('E', 'e');
        ReadOnlySpan<char> significand = exponentSeparatorIndex >= 0 ? formattedSpan[..exponentSeparatorIndex] : formattedSpan;
        int decimalSeparatorIndex = significand.IndexOf('.');
        int decimalCount = decimalSeparatorIndex >= 0 ? significand.Length - decimalSeparatorIndex - 1 : 0;

        if (exponentSeparatorIndex < 0 ||
            !int.TryParse(formattedSpan[(exponentSeparatorIndex + 1)..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int exponent))
        {
            return decimalCount;
        }

        return Math.Max(0, decimalCount - exponent);
    }

    public static double RoundValue(double value, int decimalCount)
    {
        double rounder = Math.Pow(10, decimalCount);

        if (!double.IsFinite(rounder) || rounder == 0)
            return value;

        double scaledValue = value * rounder;

        if (!double.IsFinite(scaledValue))
            return value;

        return RoundToNearest(scaledValue) / rounder;
    }

    public static double RoundToNearest(double value)
    {
        double lower = Math.Floor(value);
        return value - lower >= 0.5 ? lower + 1 : lower;
    }

    public static string? GetThumbLabel(int index, int totalValues)
    {
        if (totalValues > 2)
            return $"Value {index + 1} of {totalValues}";

        if (totalValues == 2)
            return index == 0 ? "Minimum" : "Maximum";

        return null;
    }
}
