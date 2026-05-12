using System.Net;
using System.Net.Http.Headers;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Moq.Protected;
using TreeResearcher.Domain.Models;
using TreeResearcher.Services.WikiTree;
using Xunit;

namespace TreeResearcher.Services.Tests;

public class WikiTreeApiClientTests
{
    private static WikiTreeApiClient CreateClient(HttpResponseMessage response)
    {
        var handler = new Mock<HttpMessageHandler>();
        handler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(response);

        var http = new HttpClient(handler.Object) { BaseAddress = new Uri("https://api.wikitree.com") };
        return new WikiTreeApiClient(http, NullLogger<WikiTreeApiClient>.Instance);
    }

    private static WikiTreeApiClient CreateClientSequence(params HttpResponseMessage[] responses)
    {
        var handler = new Mock<HttpMessageHandler>();
        var seq = handler.Protected()
            .SetupSequence<Task<HttpResponseMessage>>("SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>());
        foreach (var r in responses)
            seq = seq.ReturnsAsync(r);

        var http = new HttpClient(handler.Object) { BaseAddress = new Uri("https://api.wikitree.com") };
        return new WikiTreeApiClient(http, NullLogger<WikiTreeApiClient>.Instance);
    }

    private static HttpResponseMessage OkResponse(string json)
        => new(HttpStatusCode.OK) { Content = new StringContent(json) };

    private static HttpResponseMessage RateLimitResponse()
    {
        var r = new HttpResponseMessage((HttpStatusCode)429);
        r.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.Zero);
        return r;
    }

    private const string FullPersonJson = """
        [{
          "status": 0,
          "person": {
            "Name": "Dixon-123",
            "FirstName": "Thomas",
            "LastNameAtBirth": "Dixon",
            "BirthDate": "1840-06-15",
            "BirthLocation": "County Cork, Ireland",
            "DeathDate": "1910-00-00",
            "DeathLocation": "New York, USA",
            "Gender": "Male",
            "Parents": {
              "100": {"Name": "Dixon-50", "FirstName": "William", "LastNameAtBirth": "Dixon", "Gender": "Male"}
            },
            "Children": {
              "200": {"Name": "Dixon-200", "FirstName": "Mary", "LastNameAtBirth": "Dixon", "Gender": "Female"}
            },
            "Siblings": [],
            "Spouses": [
              {"Name": "Smith-99", "FirstName": "Anne", "LastNameAtBirth": "Smith", "Gender": "Female", "BirthDate": "1842-00-00"}
            ]
          }
        }]
        """;

    [Fact]
    public async Task GetPersonAsync_ParsesFullPersonWithRelatives()
    {
        var client = CreateClient(OkResponse(FullPersonJson));
        var person = await client.GetPersonAsync("Dixon-123");

        person.Should().NotBeNull();
        person!.WikiTreeId.Should().Be("Dixon-123");
        person.FullName.Should().Be("Thomas Dixon");
        person.GivenName.Should().Be("Thomas");
        person.Surname.Should().Be("Dixon");
        person.Gender.Should().Be(GenderType.Male);
        person.BirthDate.Should().Be("1840-06-15");
        person.BirthPlace.Should().Be("County Cork, Ireland");
        person.DeathDate.Should().Be("1910"); // 00 month stripped
        person.Relatives.Should().HaveCount(3); // 1 parent + 1 child + 1 spouse (0 siblings — empty array)
    }

    [Fact]
    public async Task GetPersonAsync_EmptyParentsAsArray_Succeeds()
    {
        var json = """
            [{"status": 0, "person": {
              "Name": "Dixon-123", "FirstName": "Thomas", "LastNameAtBirth": "Dixon",
              "Gender": "Male",
              "Parents": [], "Children": [], "Siblings": [], "Spouses": {}
            }}]
            """;
        var client = CreateClient(OkResponse(json));
        var person = await client.GetPersonAsync("Dixon-123");

        person.Should().NotBeNull();
        person!.Relatives.Should().BeEmpty();
    }

    [Fact]
    public async Task GetPersonAsync_EmptySpousesAsObject_Succeeds()
    {
        var json = """
            [{"status": 0, "person": {
              "Name": "Plantagenet-1", "FirstName": "Edward", "LastNameAtBirth": "Plantagenet",
              "Gender": "Male",
              "Parents": {}, "Children": {}, "Siblings": {}, "Spouses": {}
            }}]
            """;
        var client = CreateClient(OkResponse(json));
        var person = await client.GetPersonAsync("Plantagenet-1");

        person.Should().NotBeNull();
        person!.Relatives.Should().BeEmpty();
    }

    [Fact]
    public async Task GetPersonAsync_StatusNonZero_ReturnsNull()
    {
        var json = """[{"status": 2, "person": null}]""";
        var client = CreateClient(OkResponse(json));
        var person = await client.GetPersonAsync("Dixon-999");
        person.Should().BeNull();
    }

    [Fact]
    public async Task GetPersonAsync_EmptyResultArray_ReturnsNull()
    {
        var client = CreateClient(OkResponse("[]"));
        var person = await client.GetPersonAsync("Dixon-999");
        person.Should().BeNull();
    }

    [Fact]
    public async Task GetPersonAsync_Http404_ReturnsNull()
    {
        var client = CreateClient(new HttpResponseMessage(HttpStatusCode.NotFound));
        var person = await client.GetPersonAsync("Dixon-999");
        person.Should().BeNull();
    }

    [Fact]
    public async Task GetPersonAsync_Http429ThenSuccess_ReturnsPersonOnSecondAttempt()
    {
        // First call → 429 with Retry-After: 0 (instant retry); second → success
        var client = CreateClientSequence(RateLimitResponse(), OkResponse(FullPersonJson));
        var person = await client.GetPersonAsync("Dixon-123");
        person.Should().NotBeNull();
        person!.WikiTreeId.Should().Be("Dixon-123");
    }

    [Fact]
    public async Task GetPersonAsync_Http429ThreeTimes_ReturnsNull()
    {
        // All 3 attempts return 429 — the outer catch block swallows the
        // InvalidOperationException and returns null instead of re-throwing.
        var client = CreateClientSequence(
            RateLimitResponse(), RateLimitResponse(), RateLimitResponse());

        var person = await client.GetPersonAsync("Dixon-123");
        person.Should().BeNull();
    }

    [Fact]
    public async Task GetPersonAsync_NormalisesPartialDate()
    {
        var json = """
            [{"status": 0, "person": {
              "Name": "Dixon-123", "FirstName": "Thomas", "LastNameAtBirth": "Dixon",
              "BirthDate": "1840-00-00",
              "DeathDate": "1910-05-00",
              "Gender": "Male",
              "Parents": {}, "Children": {}, "Siblings": {}, "Spouses": {}
            }}]
            """;
        var client = CreateClient(OkResponse(json));
        var person = await client.GetPersonAsync("Dixon-123");

        person!.BirthDate.Should().Be("1840");    // year only — month/day zeroes stripped
        person.DeathDate.Should().Be("1910-05");   // month kept, day zero stripped
    }

    [Fact]
    public async Task GetPersonAsync_MapsGenderMale()
    {
        var json = """
            [{"status": 0, "person": {
              "Name": "Dixon-1", "Gender": "Male",
              "Parents": {}, "Children": {}, "Siblings": {}, "Spouses": {}
            }}]
            """;
        var client = CreateClient(OkResponse(json));
        var person = await client.GetPersonAsync("Dixon-1");
        person!.Gender.Should().Be(GenderType.Male);
    }

    [Fact]
    public async Task GetPersonAsync_MapsGenderFemale()
    {
        var json = """
            [{"status": 0, "person": {
              "Name": "Smith-2", "Gender": "Female",
              "Parents": {}, "Children": {}, "Siblings": {}, "Spouses": {}
            }}]
            """;
        var client = CreateClient(OkResponse(json));
        var person = await client.GetPersonAsync("Smith-2");
        person!.Gender.Should().Be(GenderType.Female);
    }
}
