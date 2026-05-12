using System.Net;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Moq.Protected;
using TreeResearcher.Services.ExternalSources;
using Xunit;

namespace TreeResearcher.Services.Tests;

public class WikidataServiceTests
{
    private static WikidataService CreateService(
        Func<HttpRequestMessage, HttpResponseMessage> responseSelector)
    {
        var handler = new Mock<HttpMessageHandler>();
        handler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync((HttpRequestMessage req, CancellationToken _) => responseSelector(req));

        return new WikidataService(
            new HttpClient(handler.Object),
            NullLogger<WikidataService>.Instance);
    }

    private static WikidataService CreateServiceWithMock(
        out Mock<HttpMessageHandler> handlerMock,
        Func<HttpRequestMessage, HttpResponseMessage> responseSelector)
    {
        handlerMock = new Mock<HttpMessageHandler>();
        handlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync((HttpRequestMessage req, CancellationToken _) => responseSelector(req));

        return new WikidataService(
            new HttpClient(handlerMock.Object),
            NullLogger<WikidataService>.Instance);
    }

    private static HttpResponseMessage Ok(string json)
        => new(HttpStatusCode.OK) { Content = new StringContent(json) };

    private const string EmptyEntitySearch = """{"search": []}""";

    private static string EntitySearchJson(params string[] qids)
    {
        var items = string.Join(",", qids.Select(q => $"{{\"id\": \"{q}\"}}"));
        return $"{{\"search\": [{items}]}}";
    }

    private static string SparqlJson(params (string qid, string name, string? birth, string? death)[] rows)
    {
        var bindings = rows.Select(r =>
        {
            var parts = new List<string>
            {
                $"\"person\": {{\"type\": \"uri\", \"value\": \"http://www.wikidata.org/entity/{r.qid}\"}}",
                $"\"personLabel\": {{\"type\": \"literal\", \"value\": \"{r.name}\"}}"
            };
            if (r.birth is not null)
                parts.Add($"\"birthDate\": {{\"type\": \"literal\", \"value\": \"{r.birth}\"}}");
            if (r.death is not null)
                parts.Add($"\"deathDate\": {{\"type\": \"literal\", \"value\": \"{r.death}\"}}");
            return "{" + string.Join(",", parts) + "}";
        });
        return $"{{\"results\": {{\"bindings\": [{string.Join(",", bindings)}]}}}}";
    }

    // ── Tests ─────────────────────────────────────────────────────────────────

    [Fact]
    public async Task SearchAsync_EntitySearchReturnsNoResults_ReturnsEmpty()
    {
        var svc = CreateService(_ => Ok(EmptyEntitySearch));
        var results = await svc.SearchAsync("Unknown Person", null, null);
        results.Should().BeEmpty();
    }

    [Fact]
    public async Task SearchAsync_QidsFoundAndSparqlReturnsResults_ReturnsParsedRecords()
    {
        var entityJson = EntitySearchJson("Q111", "Q222");
        var sparqlJson = SparqlJson(
            ("Q111", "John Smith", "1850-01-01T00:00:00Z", "1920-01-01T00:00:00Z"),
            ("Q222", "Jane Jones", "1855-01-01T00:00:00Z", null));

        var svc = CreateService(req =>
            req.RequestUri!.AbsolutePath.Contains("api.php")
                ? Ok(entityJson)
                : Ok(sparqlJson));

        var results = await svc.SearchAsync("John Smith", "1850", null);

        results.Should().HaveCount(2);
        results.Should().Contain(r => r.Name == "John Smith");
        results.Should().Contain(r => r.Name == "Jane Jones");
    }

    [Fact]
    public async Task SearchAsync_SparqlHasDuplicateQids_DeduplicatesCorrectly()
    {
        var entityJson = EntitySearchJson("Q999");
        // Two rows for Q999 with different birth dates (different precision in Wikidata)
        var sparqlJson = SparqlJson(
            ("Q999", "Thomas Dixon", "1848-01-01T00:00:00Z", null),
            ("Q999", "Thomas Dixon", "1848-06-15T00:00:00Z", "1910-01-01T00:00:00Z"));

        var svc = CreateService(req =>
            req.RequestUri!.AbsolutePath.Contains("api.php")
                ? Ok(entityJson)
                : Ok(sparqlJson));

        var results = await svc.SearchAsync("Thomas Dixon", null, null);

        results.Should().HaveCount(1, "duplicate QIDs should be merged into one record");
        results[0].Name.Should().Be("Thomas Dixon");
        results[0].BirthDate.Should().NotBeNull(); // first row's birth date kept
        results[0].DeathDate.Should().NotBeNull(); // second row's death date merged
    }

    [Fact]
    public async Task SearchAsync_SparqlReturnsNoPersonBindings_ReturnsEmpty()
    {
        var entityJson = EntitySearchJson("Q123");
        var sparqlJson = """{"results": {"bindings": []}}""";

        var svc = CreateService(req =>
            req.RequestUri!.AbsolutePath.Contains("api.php")
                ? Ok(entityJson)
                : Ok(sparqlJson));

        var results = await svc.SearchAsync("Nobody", null, null);
        results.Should().BeEmpty();
    }

    [Fact]
    public async Task SearchAsync_SparqlEndpointFails_ReturnsEmpty()
    {
        var entityJson = EntitySearchJson("Q123");

        var svc = CreateService(req =>
            req.RequestUri!.AbsolutePath.Contains("api.php")
                ? Ok(entityJson)
                : new HttpResponseMessage(HttpStatusCode.InternalServerError));

        var act = async () => await svc.SearchAsync("Somebody", null, null);
        var results = await svc.SearchAsync("Somebody", null, null);

        // Should not throw — failure is swallowed and returns empty
        results.Should().BeEmpty();
    }

    [Fact]
    public async Task SearchAsync_DecoratedNameSearchesTwice()
    {
        // "John Arundel, 6th Earl of Arundel" simplifies to "John Arundel" → 2 entity-search calls
        var svc = CreateServiceWithMock(out var handlerMock,
            req => req.RequestUri!.AbsolutePath.Contains("api.php")
                ? Ok(EmptyEntitySearch)
                : Ok("""{"results": {"bindings": []}}"""));

        await svc.SearchAsync("John Arundel, 6th Earl of Arundel", null, null);

        handlerMock.Protected().Verify(
            "SendAsync",
            Times.Exactly(2),
            ItExpr.Is<HttpRequestMessage>(r =>
                r.RequestUri!.AbsolutePath.Contains("api.php") &&
                r.RequestUri.Query.Contains("wbsearchentities")),
            ItExpr.IsAny<CancellationToken>());
    }
}
