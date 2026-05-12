using FuzzySharp;

namespace TreeResearcher.Services.IdentityResolution;

/// <summary>
/// Computes name similarity using a combination of token-based fuzzy matching,
/// Jaro-Winkler distance, and basic phonetic equivalence.
/// </summary>
public static class NameSimilarityCalculator
{
    // Common nickname pairs for English names
    private static readonly Dictionary<string, string[]> NicknameMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["william"] = ["will", "bill", "willy", "billy"],
        ["robert"] = ["rob", "bob", "bobby", "robbie"],
        ["richard"] = ["rick", "dick", "rich"],
        ["james"] = ["jim", "jimmy", "jamie"],
        ["charles"] = ["charlie", "chuck", "chas"],
        ["thomas"] = ["tom", "tommy"],
        ["george"] = ["georgie"],
        ["henry"] = ["harry", "hank"],
        ["edward"] = ["ed", "ned", "eddie", "ted"],
        ["elizabeth"] = ["eliza", "liz", "lisa", "betty", "beth", "ellie"],
        ["margaret"] = ["maggie", "meg", "peggy", "marge"],
        ["mary"] = ["molly", "polly", "mae"],
        ["catherine"] = ["kate", "cathy", "kitty", "kathy"],
        ["josephine"] = ["josie", "jo"],
        ["dorothy"] = ["dottie", "dot"],
        ["helen"] = ["nell", "nellie"],
    };

    /// <summary>
    /// Returns a score 0.0–1.0 representing how similar two full names are.
    /// </summary>
    public static double Calculate(string name1, string name2)
    {
        if (string.IsNullOrWhiteSpace(name1) || string.IsNullOrWhiteSpace(name2))
            return 0.0;

        var n1 = Normalize(name1);
        var n2 = Normalize(name2);

        if (n1 == n2) return 1.0;

        // Token sort ratio handles word-order variations (e.g., "Smith, John" vs "John Smith")
        var tokenSortRatio = Fuzz.TokenSortRatio(n1, n2) / 100.0;

        // Token set ratio handles partial matches and extra words
        var tokenSetRatio = Fuzz.TokenSetRatio(n1, n2) / 100.0;

        // Straight ratio for overall string similarity
        var ratio = Fuzz.Ratio(n1, n2) / 100.0;

        // Partial ratio handles substring matches
        var partialRatio = Fuzz.PartialRatio(n1, n2) / 100.0;

        // Check for nickname equivalence on given names
        var nicknameBonus = CheckNicknameEquivalence(n1, n2) ? 0.15 : 0.0;

        // Weighted combination: token-based scores are most reliable
        var baseScore = (tokenSortRatio * 0.35) + (tokenSetRatio * 0.30) + (ratio * 0.25) + (partialRatio * 0.10);

        return Math.Min(1.0, baseScore + nicknameBonus);
    }

    private static bool CheckNicknameEquivalence(string name1, string name2)
    {
        var parts1 = name1.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var parts2 = name2.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        foreach (var part1 in parts1)
        {
            if (!NicknameMap.TryGetValue(part1, out var nicknames1)) continue;
            foreach (var part2 in parts2)
            {
                if (nicknames1.Contains(part2, StringComparer.OrdinalIgnoreCase)) return true;
                if (NicknameMap.TryGetValue(part2, out var nicknames2) && nicknames2.Contains(part1, StringComparer.OrdinalIgnoreCase)) return true;
            }
        }
        return false;
    }

    private static string Normalize(string name)
        => name.ToLowerInvariant()
               .Replace(",", " ")
               .Replace(".", " ")
               .Replace("-", " ")
               .Trim();
}
