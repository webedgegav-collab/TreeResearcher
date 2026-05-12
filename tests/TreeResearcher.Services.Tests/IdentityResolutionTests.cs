using FluentAssertions;
using TreeResearcher.Domain.Models;
using TreeResearcher.Domain.Services;
using TreeResearcher.Services.IdentityResolution;
using Xunit;

namespace TreeResearcher.Services.Tests;

public class IdentityResolutionTests
{
    private readonly IdentityResolutionService _service = new();

    private static Person MakePerson(string name, string? birth = null, string? birthPlace = null)
        => new()
        {
            FullName = name,
            GivenName = name.Split(' ').FirstOrDefault(),
            Surname = name.Split(' ').LastOrDefault(),
            BirthDate = birth,
            BirthPlace = birthPlace,
            Gender = GenderType.Male
        };

    private static MatchCandidate MakeCandidate(string name, string? birth = null, string? birthPlace = null)
        => new(
            ExternalId: "test-001",
            ExternalSource: "TestSource",
            Name: name,
            BirthDate: birth,
            BirthPlace: birthPlace,
            DeathDate: null,
            DeathPlace: null,
            SharedFamilyIds: []
        );

    [Fact]
    public void Score_ExactNameAndDate_ReturnsHighScore()
    {
        var person = MakePerson("John Smith", "1 Jan 1850", "Springfield, Illinois");
        var candidate = MakeCandidate("John Smith", "1 Jan 1850", "Springfield, Illinois");

        var result = _service.Score(person, candidate);

        // OverallScore weights: Name(0.30) + Date(0.25) + Place(0.20) + Family(0.15) + Source(0.10)
        // No shared family IDs → FamilyScore=0, defaultSourceTrust=0.6 → floor ~0.81
        result.OverallScore.Should().BeGreaterThan(0.78);
        result.NameScore.Should().BeGreaterThan(0.95);
    }

    [Fact]
    public void Score_DifferentName_ReturnsLowerScore()
    {
        var person = MakePerson("John Smith", "1 Jan 1850");
        var candidate = MakeCandidate("Michael Johnson", "1 Jan 1850");

        var result = _service.Score(person, candidate);

        // FuzzySharp partial match on "John"/"Johnson" gives moderate similarity
        result.NameScore.Should().BeLessThan(0.70);
    }

    [Fact]
    public void Score_NicknameEquivalent_BoostsScore()
    {
        var person = MakePerson("William Smith", "1850");
        var candidate = MakeCandidate("Bill Smith", "1850");

        var result = _service.Score(person, candidate);

        // Nickname boost should result in higher score than simple fuzzy match
        result.NameScore.Should().BeGreaterThan(0.70);
    }

    [Fact]
    public void Score_DateWithinRange_GivesPartialDateScore()
    {
        var person = MakePerson("John Smith", "1850");
        var candidate = MakeCandidate("John Smith", "1855");

        var result = _service.Score(person, candidate);

        result.DateScore.Should().BeGreaterThan(0.5);
        result.DateScore.Should().BeLessThan(1.0);
    }

    [Fact]
    public void Score_DateTooFarOff_GivesZeroDateScore()
    {
        var person = MakePerson("John Smith", "1800");
        var candidate = MakeCandidate("John Smith", "1900");

        var result = _service.Score(person, candidate);

        result.DateScore.Should().Be(0.0);
    }

    [Fact]
    public void Score_MissingDates_GivesNeutralDateScore()
    {
        var person = MakePerson("John Smith");
        var candidate = MakeCandidate("John Smith");

        var result = _service.Score(person, candidate);

        // When no dates available, should not zero out the score
        result.OverallScore.Should().BeGreaterThan(0.0);
    }

    [Fact]
    public void Score_SameStatePlace_GivesPartialPlaceScore()
    {
        var person = MakePerson("John Smith", "1850", "Springfield, Cook County, Illinois, USA");
        var candidate = MakeCandidate("John Smith", "1850", "Chicago, Illinois, USA");

        var result = _service.Score(person, candidate);

        result.PlaceScore.Should().BeGreaterThan(0.0);
        result.PlaceScore.Should().BeLessThan(1.0);
    }

    [Theory]
    [InlineData("John Smith", "John Smith", 0.95)]
    [InlineData("Smith, John", "John Smith", 0.85)]
    [InlineData("John A. Smith", "John Smith", 0.80)]
    [InlineData("Robert Jones", "John Smith", 0.20)]
    public void NameSimilarity_VariousInputs(string name1, string name2, double minExpected)
    {
        var score = NameSimilarityCalculator.Calculate(name1, name2);
        score.Should().BeGreaterThanOrEqualTo(minExpected - 0.1,
            $"'{name1}' vs '{name2}' should have similarity >= {minExpected - 0.1}");
    }

    [Theory]
    [InlineData("1 Jan 1850", "+1850-01-01", 1.0)]
    [InlineData("1850", "1855", 0.75)]
    [InlineData("1800", "1900", 0.0)]
    [InlineData(null, "1850", null)]
    public void DateScore_VariousInputs(string? date1, string? date2, double? expected)
    {
        var score = DateScoreCalculator.Calculate(date1, date2);

        if (expected is null)
            score.Should().BeNull();
        else
            score.Should().BeApproximately(expected.Value, 0.1);
    }

    [Fact]
    public void RankCandidates_FiltersOutLowScores()
    {
        var person = MakePerson("John Smith", "1850", "Illinois");
        var candidates = new List<MatchCandidate>
        {
            MakeCandidate("John Smith", "1850", "Illinois"),    // Should score high
            MakeCandidate("Michael Brown", "1920", "Texas"),    // Should score low
            MakeCandidate("Johann Schmidt", "1855", "Illinois") // Medium score
        };

        var results = _service.RankCandidates(person, candidates, minScore: 0.5);

        results.Should().NotContain(r => r.Candidate.Name == "Michael Brown");
        results.First().Candidate.Name.Should().Be("John Smith");
    }

    [Fact]
    public void Score_ReturnsExplanation()
    {
        var person = MakePerson("John Smith", "1850");
        var candidate = MakeCandidate("John Smith", "1850");

        var result = _service.Score(person, candidate);

        result.Explanation.Should().Contain("Name similarity");
        result.Explanation.Should().Contain("Date proximity");
        result.Explanation.Should().Contain("Place match");
    }

    [Fact]
    public void RankCandidates_EmptyList_ReturnsEmpty()
    {
        var person = MakePerson("John Smith", "1850");
        var result = _service.RankCandidates(person, [], minScore: 0.5);
        result.Should().BeEmpty();
    }

    [Fact]
    public void Score_ShortInitialVsFullName_DoesNotCrash()
    {
        var person = MakePerson("J. Smith", "1850");
        var candidate = MakeCandidate("John Smith", "1850");

        var result = _service.Score(person, candidate);

        result.Should().NotBeNull();
        result.OverallScore.Should().BeGreaterThan(0.0);
    }

    [Fact]
    public void Score_BothNamesEmpty_DoesNotCrash()
    {
        var person = MakePerson("", "1850");
        var candidate = MakeCandidate("", "1850");

        var act = () => _service.Score(person, candidate);
        act.Should().NotThrow();
    }
}
