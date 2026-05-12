using System.Text.RegularExpressions;

namespace TreeResearcher.Services.IdentityResolution;

/// <summary>
/// Extracts years from date strings and computes similarity scores.
/// Handles both formal (ISO-like "+1850-01-01") and natural language dates.
/// </summary>
public static partial class DateScoreCalculator
{
    [GeneratedRegex(@"\b(1[0-9]{3}|20[0-2][0-9])\b")]
    private static partial Regex YearPattern();

    /// <summary>
    /// Computes a date similarity score 0.0–1.0 given two date strings.
    /// Returns null if either date is missing or unparseable.
    /// </summary>
    public static double? Calculate(string? date1, string? date2, int maxYearDiff = 20)
    {
        if (string.IsNullOrWhiteSpace(date1) || string.IsNullOrWhiteSpace(date2))
            return null;

        var year1 = ExtractYear(date1);
        var year2 = ExtractYear(date2);

        if (year1 is null || year2 is null)
            return null;

        var diff = Math.Abs(year1.Value - year2.Value);

        if (diff == 0) return 1.0;
        if (diff >= maxYearDiff) return 0.0;

        // Linear decay from 1.0 (same year) to 0.0 (maxYearDiff)
        return 1.0 - (double)diff / maxYearDiff;
    }

    private static int? ExtractYear(string date)
    {
        // Try formal format first: +1850-01-01 or +1850
        if (date.StartsWith('+') || date.StartsWith('-'))
        {
            var formalMatch = YearPattern().Match(date);
            if (formalMatch.Success && int.TryParse(formalMatch.Value, out var formalYear))
                return formalYear;
        }

        // Try natural language: "1 Jan 1850", "January 1850", "1850", "about 1850", "circa 1850"
        var match = YearPattern().Match(date);
        if (match.Success && int.TryParse(match.Value, out var year))
            return year;

        return null;
    }
}
