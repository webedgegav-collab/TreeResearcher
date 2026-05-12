using System.Text.Json;
using FluentAssertions;
using TreeResearcher.Services.WikiTree;
using Xunit;

namespace TreeResearcher.Services.Tests;

/// <summary>
/// Tests for the custom JSON converters that handle WikiTree's non-standard empty-collection format:
///   - Parents/Children/Siblings: returned as [] (array) when empty instead of {} (object)
///   - Spouses: returned as {} (object) when empty instead of [] (array)
///
/// Converters are tested via full WikiTreeApiResult deserialization (as production uses them via
/// [JsonConverter] property attributes rather than explicit converter options registration).
/// </summary>
public class WikiTreeJsonConverterTests
{
    // Production uses PropertyNameCaseInsensitive without the converter in options —
    // the converter is attached via [JsonConverter] on each property.
    private static readonly JsonSerializerOptions JsonOpts =
        new() { PropertyNameCaseInsensitive = true };

    private static WikiTreeApiPerson? ParsePerson(string personJson)
    {
        var json = "[{\"status\": 0, \"person\": " + personJson + "}]";
        var results = JsonSerializer.Deserialize<List<WikiTreeApiResult>>(json, JsonOpts);
        return results?[0].Person;
    }

    // ── FamilyMemberDictConverter ─────────────────────────────────────────────

    [Fact]
    public void FamilyMemberDictConverter_ArrayToken_ReturnsNull()
    {
        // WikiTree sends [] for empty Parents/Children/Siblings
        var person = ParsePerson("""{"Name": "Dixon-1", "Parents": [], "Children": [], "Siblings": [], "Spouses": []}""");

        person.Should().NotBeNull();
        person!.Parents.Should().BeNull("empty array [] should map to null");
        person.Children.Should().BeNull("empty array [] should map to null");
        person.Siblings.Should().BeNull("empty array [] should map to null");
    }

    [Fact]
    public void FamilyMemberDictConverter_ObjectToken_ReturnsDictionary()
    {
        var person = ParsePerson("""{"Name": "Dixon-1", "Parents": {"100": {"Name": "Dixon-50", "FirstName": "William", "LastNameAtBirth": "Dixon", "Gender": "Male"}}, "Children": {}, "Siblings": {}, "Spouses": []}""");

        person.Should().NotBeNull();
        person!.Parents.Should().NotBeNull();
        person.Parents.Should().ContainKey("100");
        person.Parents!["100"].Name.Should().Be("Dixon-50");
    }

    [Fact]
    public void FamilyMemberDictConverter_NullToken_ReturnsNull()
    {
        var person = ParsePerson("""{"Name": "Dixon-1", "Parents": null, "Children": null, "Siblings": null, "Spouses": []}""");

        person.Should().NotBeNull();
        person!.Parents.Should().BeNull();
        person.Children.Should().BeNull();
    }

    // ── SpouseListConverter ───────────────────────────────────────────────────

    [Fact]
    public void SpouseListConverter_ObjectToken_ReturnsNull()
    {
        // WikiTree sends {} for empty Spouses
        var person = ParsePerson("""{"Name": "Dixon-1", "Parents": {}, "Children": {}, "Siblings": {}, "Spouses": {}}""");

        person.Should().NotBeNull();
        person!.Spouses.Should().BeNull("empty object {} should map to null");
    }

    [Fact]
    public void SpouseListConverter_ArrayToken_ReturnsList()
    {
        var person = ParsePerson("""{"Name": "Dixon-1", "Parents": {}, "Children": {}, "Siblings": {}, "Spouses": [{"Name": "Smith-2", "FirstName": "Jane", "LastNameAtBirth": "Smith", "Gender": "Female"}]}""");

        person.Should().NotBeNull();
        person!.Spouses.Should().NotBeNull();
        person.Spouses.Should().HaveCount(1);
        person.Spouses![0].Name.Should().Be("Smith-2");
    }

    [Fact]
    public void SpouseListConverter_NullToken_ReturnsNull()
    {
        var person = ParsePerson("""{"Name": "Dixon-1", "Parents": {}, "Children": {}, "Siblings": {}, "Spouses": null}""");

        person.Should().NotBeNull();
        person!.Spouses.Should().BeNull();
    }
}
