using TreeResearcher.Domain.Models;

namespace TreeResearcher.Services.IdentityResolution;

/// <summary>
/// Scores how temporally plausible a relationship or identity match is.
/// Returns a multiplier [0.0–1.0] applied to the base source-trust score.
///
/// Relationship rules:
///   Spouse  — birth years within 20 yrs: no penalty; 200+ yrs apart: 0.05
///   Parent  — person=parent, related=child: child born 15–65 yrs after parent = no penalty
///   Child   — person=child, related=parent: inverse of Parent
///   Sibling — within 25 yrs: no penalty; >45 yrs: 0.10
///
/// Suggestion (same-person match) rules:
///   Birth years within 5 yrs: no penalty; 50+ yrs apart: 0.05
///   One or both dates unknown: no penalty (returns 1.0)
/// </summary>
public static class RelationshipPlausibilityScorer
{
    /// <summary>
    /// Plausibility multiplier for a stored family relationship.
    /// </summary>
    public static double Score(RelationshipType type, string? personBirthDate, string? relatedBirthDate)
    {
        var personYear = ParseYear(personBirthDate);
        var relatedYear = ParseYear(relatedBirthDate);

        if (personYear is null || relatedYear is null) return 1.0;

        return type switch
        {
            // "Parent": related person IS the parent; person is the child
            RelationshipType.Parent  => ParentChildPlausibility(parentYear: relatedYear.Value, childYear: personYear.Value),
            // "Child": related person IS the child; person is the parent
            RelationshipType.Child   => ParentChildPlausibility(parentYear: personYear.Value, childYear: relatedYear.Value),
            RelationshipType.Spouse  => SpousePlausibility(personYear.Value, relatedYear.Value),
            RelationshipType.Sibling => SiblingPlausibility(personYear.Value, relatedYear.Value),
            _                        => 1.0
        };
    }

    /// <summary>
    /// Plausibility multiplier for an external-source suggestion being the same person.
    /// Penalises suggestions whose known birth year is far from the subject's.
    /// </summary>
    public static double ScoreSamePerson(string? personBirthDate, string? candidateBirthDate)
    {
        var personYear = ParseYear(personBirthDate);
        var candidateYear = ParseYear(candidateBirthDate);

        if (personYear is null || candidateYear is null) return 1.0;

        var diff = Math.Abs(personYear.Value - candidateYear.Value);
        return diff switch
        {
            <= 5   => 1.0,
            <= 20  => Lerp(1.0, 0.75, (diff - 5) / 15.0),
            <= 50  => Lerp(0.75, 0.30, (diff - 20) / 30.0),
            <= 100 => Lerp(0.30, 0.10, (diff - 50) / 50.0),
            _      => 0.05
        };
    }

    // ── component scorers ────────────────────────────────────────────────────

    private static double SpousePlausibility(int year1, int year2)
    {
        var diff = Math.Abs(year1 - year2);
        return diff switch
        {
            <= 20  => 1.0,
            <= 40  => Lerp(1.00, 0.80, (diff - 20) /  20.0),
            <= 60  => Lerp(0.80, 0.50, (diff - 40) /  20.0),
            <= 100 => Lerp(0.50, 0.20, (diff - 60) /  40.0),
            <= 200 => Lerp(0.20, 0.05, (diff - 100) / 100.0),
            _      => 0.05
        };
    }

    private static double ParentChildPlausibility(int parentYear, int childYear)
    {
        var gap = childYear - parentYear;
        if (gap < 0)    return 0.05;                                          // child born before parent
        if (gap < 13)   return 0.05;                                          // biologically impossible
        if (gap < 18)   return 0.25;                                          // very young parent
        if (gap <= 65)  return 1.0;                                           // normal range
        if (gap <= 90)  return Lerp(1.00, 0.35, (gap -  65) / 25.0);         // elderly parent
        if (gap <= 120) return Lerp(0.35, 0.10, (gap -  90) / 30.0);         // more likely a grandparent
        return 0.05;
    }

    private static double SiblingPlausibility(int year1, int year2)
    {
        var diff = Math.Abs(year1 - year2);
        return diff switch
        {
            <= 25 => 1.0,
            <= 45 => Lerp(1.0, 0.50, (diff - 25) / 20.0),
            _     => 0.10
        };
    }

    // ── helpers ──────────────────────────────────────────────────────────────

    private static double Lerp(double from, double to, double t) =>
        from + (to - from) * Math.Clamp(t, 0.0, 1.0);

    private static int? ParseYear(string? date)
    {
        if (date is null) return null;
        var m = System.Text.RegularExpressions.Regex.Match(date, @"\b(1[0-9]{3}|20[0-2][0-9])\b");
        return m.Success && int.TryParse(m.Value, out var y) ? y : null;
    }
}
