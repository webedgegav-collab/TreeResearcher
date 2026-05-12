using System.Text;
using TreeResearcher.Domain.Models;
using TreeResearcher.Domain.Services;

namespace TreeResearcher.Services.IdentityResolution;

/// <summary>
/// Scores identity match candidates against a known person using a configurable weighted model.
///
/// Algorithm (Fellegi-Sunter inspired, rule-based):
///   Score = W_name*Name + W_date*Date + W_place*Place + W_family*Family + W_source*Source
///
/// Default weights: Name=0.30, Date=0.25, Place=0.20, Family=0.15, Source=0.10
/// </summary>
public class IdentityResolutionService(ConfidenceWeights? weights = null) : IIdentityResolutionService
{
    private readonly ConfidenceWeights _weights = weights ?? ConfidenceWeights.Default;

    public IdentityMatchResult Score(Person person, MatchCandidate candidate)
    {
        // 1. Name similarity
        var nameScore = NameSimilarityCalculator.Calculate(person.FullName, candidate.Name);

        // 2. Date scoring (use birth year primarily, death year as secondary signal)
        var birthDateScore = DateScoreCalculator.Calculate(person.BirthDate, candidate.BirthDate, _weights.MaxYearDifference);
        var deathDateScore = DateScoreCalculator.Calculate(person.DeathDate, candidate.DeathDate, _weights.MaxYearDifference);

        double dateScore;
        if (birthDateScore.HasValue && deathDateScore.HasValue)
            dateScore = (birthDateScore.Value * 0.6) + (deathDateScore.Value * 0.4);
        else
            dateScore = birthDateScore ?? deathDateScore ?? 0.5; // Neutral when no date data

        // 3. Place scoring (exact substring match heuristic for MVP)
        var placeScore = ScorePlace(person.BirthPlace, candidate.BirthPlace);

        // 4. Family co-occurrence
        var familyScore = ScoreFamily(person, candidate);

        // 5. Source trust (passed from external service metadata)
        var sourceScore = candidate.SourceTrustLevel;

        // Weighted aggregate
        var overall = (_weights.NameWeight * nameScore)
            + (_weights.DateWeight * dateScore)
            + (_weights.PlaceWeight * placeScore)
            + (_weights.FamilyWeight * familyScore)
            + (_weights.SourceWeight * sourceScore);

        var explanation = BuildExplanation(nameScore, dateScore, placeScore, familyScore, sourceScore, _weights);

        return new IdentityMatchResult(candidate, overall, nameScore, dateScore, placeScore, familyScore, sourceScore, explanation);
    }

    public IReadOnlyList<IdentityMatchResult> RankCandidates(Person person, IReadOnlyList<MatchCandidate> candidates, double minScore = 0.4)
        => candidates
            .Select(c => Score(person, c))
            .Where(r => r.OverallScore >= minScore)
            .OrderByDescending(r => r.OverallScore)
            .ToList();

    private static double ScorePlace(string? place1, string? place2)
    {
        if (string.IsNullOrWhiteSpace(place1) || string.IsNullOrWhiteSpace(place2))
            return 0.5; // Neutral when no place data

        var p1 = place1.ToLowerInvariant();
        var p2 = place2.ToLowerInvariant();

        if (p1 == p2) return 1.0;

        // Extract hierarchical components (comma-separated: city, county, state, country)
        var parts1 = p1.Split(',').Select(s => s.Trim()).ToArray();
        var parts2 = p2.Split(',').Select(s => s.Trim()).ToArray();

        // Count matching components at any level
        var matchCount = parts1.Intersect(parts2).Count();
        if (matchCount == 0) return 0.1;

        var maxParts = Math.Max(parts1.Length, parts2.Length);
        return (double)matchCount / maxParts;
    }

    private static double ScoreFamily(Person person, MatchCandidate candidate)
    {
        if (candidate.SharedFamilyIds.Count == 0)
            return 0.0;

        // Shared family members relative to the person's relationship count
        var personRelCount = person.RelationshipsAsSubject?.Count ?? 0;
        if (personRelCount == 0) return 0.0;

        return Math.Min(1.0, (double)candidate.SharedFamilyIds.Count / personRelCount);
    }

    private static string BuildExplanation(double name, double date, double place, double family, double source, ConfidenceWeights w)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Name similarity: {name:P0} (weight {w.NameWeight:P0})");
        sb.AppendLine($"Date proximity: {date:P0} (weight {w.DateWeight:P0})");
        sb.AppendLine($"Place match: {place:P0} (weight {w.PlaceWeight:P0})");
        sb.AppendLine($"Family co-occurrence: {family:P0} (weight {w.FamilyWeight:P0})");
        sb.AppendLine($"Source trust: {source:P0} (weight {w.SourceWeight:P0})");
        return sb.ToString().Trim();
    }
}
