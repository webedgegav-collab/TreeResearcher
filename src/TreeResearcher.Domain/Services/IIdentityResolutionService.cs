using TreeResearcher.Domain.Models;

namespace TreeResearcher.Domain.Services;

public record MatchCandidate(
    string ExternalId,
    string ExternalSource,
    string Name,
    string? BirthDate,
    string? BirthPlace,
    string? DeathDate,
    string? DeathPlace,
    IReadOnlyList<string> SharedFamilyIds,
    double SourceTrustLevel = 0.6
);

public record IdentityMatchResult(
    MatchCandidate Candidate,
    double OverallScore,
    double NameScore,
    double DateScore,
    double PlaceScore,
    double FamilyScore,
    double SourceScore,
    string Explanation
);

public interface IIdentityResolutionService
{
    IdentityMatchResult Score(Person person, MatchCandidate candidate);
    IReadOnlyList<IdentityMatchResult> RankCandidates(Person person, IReadOnlyList<MatchCandidate> candidates, double minScore = 0.4);
}
