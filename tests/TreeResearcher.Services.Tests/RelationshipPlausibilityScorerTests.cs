using FluentAssertions;
using TreeResearcher.Domain.Models;
using TreeResearcher.Services.IdentityResolution;
using Xunit;

namespace TreeResearcher.Services.Tests;

public class RelationshipPlausibilityScorerTests
{
    // ── Score (family relationship) ───────────────────────────────────────────

    [Fact]
    public void Score_Parent_NormalGap_ReturnsOne()
    {
        // parent 1820, child 1850 → 30 yr gap, well within 15–65 yr normal range
        var result = RelationshipPlausibilityScorer.Score(RelationshipType.Parent, "1850", "1820");
        result.Should().Be(1.0);
    }

    [Fact]
    public void Score_Parent_ChildBornBeforeParent_ReturnsNearZero()
    {
        // child 1840, parent (related) 1850 → child born 10yr before "parent" → impossible
        var result = RelationshipPlausibilityScorer.Score(RelationshipType.Parent, "1840", "1850");
        result.Should().BeLessOrEqualTo(0.05);
    }

    [Fact]
    public void Score_Parent_ImpossiblyYoungParent_ReturnsNearZero()
    {
        // person (child) 1848, related (parent) 1840 → 8 yr gap — biologically impossible
        var result = RelationshipPlausibilityScorer.Score(RelationshipType.Parent, "1848", "1840");
        result.Should().BeLessOrEqualTo(0.05);
    }

    [Fact]
    public void Score_Child_IsSymmetricWithParent()
    {
        // Child(parent=person, child=related) should equal Parent(child=person, parent=related)
        // with inverted perspective: person=1820(parent), related=1850(child)
        var childScore = RelationshipPlausibilityScorer.Score(RelationshipType.Child, "1820", "1850");
        var parentScore = RelationshipPlausibilityScorer.Score(RelationshipType.Parent, "1850", "1820");
        childScore.Should().BeApproximately(parentScore, 0.001);
    }

    [Fact]
    public void Score_Spouse_SameGeneration_ReturnsOne()
    {
        // 5yr difference — well within 20yr penalty-free range
        var result = RelationshipPlausibilityScorer.Score(RelationshipType.Spouse, "1850", "1855");
        result.Should().Be(1.0);
    }

    [Fact]
    public void Score_Spouse_200YearGap_ReturnsNearZero()
    {
        var result = RelationshipPlausibilityScorer.Score(RelationshipType.Spouse, "1650", "1850");
        result.Should().BeLessOrEqualTo(0.05);
    }

    [Fact]
    public void Score_Sibling_Within25Years_ReturnsOne()
    {
        var result = RelationshipPlausibilityScorer.Score(RelationshipType.Sibling, "1848", "1860");
        result.Should().Be(1.0);
    }

    [Fact]
    public void Score_EitherDateNull_ReturnsOne()
    {
        RelationshipPlausibilityScorer.Score(RelationshipType.Parent, null, "1820").Should().Be(1.0);
        RelationshipPlausibilityScorer.Score(RelationshipType.Parent, "1850", null).Should().Be(1.0);
        RelationshipPlausibilityScorer.Score(RelationshipType.Parent, null, null).Should().Be(1.0);
    }

    // ── ScoreSamePerson ───────────────────────────────────────────────────────

    [Fact]
    public void ScoreSamePerson_Within5Years_ReturnsOne()
    {
        RelationshipPlausibilityScorer.ScoreSamePerson("1848", "1850").Should().Be(1.0);
        RelationshipPlausibilityScorer.ScoreSamePerson("1850", "1850").Should().Be(1.0);
    }

    [Fact]
    public void ScoreSamePerson_50YearGap_ReturnsLow()
    {
        var result = RelationshipPlausibilityScorer.ScoreSamePerson("1800", "1850");
        result.Should().BeLessOrEqualTo(0.30);
        result.Should().BeGreaterThan(0.0);
    }

    [Fact]
    public void ScoreSamePerson_BothNull_ReturnsOne()
    {
        RelationshipPlausibilityScorer.ScoreSamePerson(null, null).Should().Be(1.0);
        RelationshipPlausibilityScorer.ScoreSamePerson("1850", null).Should().Be(1.0);
        RelationshipPlausibilityScorer.ScoreSamePerson(null, "1850").Should().Be(1.0);
    }
}
