using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Moq.Protected;
using TreeResearcher.Domain.Models;
using TreeResearcher.Services.FamilySearch;
using Xunit;

namespace TreeResearcher.Services.Tests;

public class FamilySearchApiClientTests
{
    private readonly FamilySearchOptions _opts = new()
    {
        ClientId = "test-client-id",
        BaseUrl = "https://api.familysearch.org",
        IdentityBaseUrl = "https://identbeta.familysearch.org"
    };

    private FamilySearchApiClient CreateClient(HttpResponseMessage response)
    {
        var handler = new Mock<HttpMessageHandler>();
        handler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(response);

        var httpClient = new HttpClient(handler.Object);
        var opts = Options.Create(_opts);
        var oauthService = new FamilySearchOAuthService(httpClient, opts, NullLogger<FamilySearchOAuthService>.Instance);

        return new FamilySearchApiClient(httpClient, opts, oauthService, NullLogger<FamilySearchApiClient>.Instance);
    }

    [Fact]
    public async Task GetPersonAsync_ParsesFullResponse()
    {
        var json = """
            {
                "persons": [{
                    "id": "KWQM-VCX",
                    "names": [{
                        "preferred": true,
                        "nameForms": [{
                            "fullText": "John Smith",
                            "parts": [
                                {"type": "http://gedcomx.org/Given", "value": "John"},
                                {"type": "http://gedcomx.org/Surname", "value": "Smith"}
                            ]
                        }]
                    }],
                    "gender": {"type": "http://gedcomx.org/Male"},
                    "facts": [
                        {
                            "type": "http://gedcomx.org/Birth",
                            "date": {"original": "1 Jan 1850", "formal": "+1850-01-01"},
                            "place": {"original": "Springfield, Illinois, United States"}
                        },
                        {
                            "type": "http://gedcomx.org/Death",
                            "date": {"original": "15 Mar 1920"},
                            "place": {"original": "Chicago, Illinois"}
                        }
                    ]
                }]
            }
            """;

        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json)
        };

        var client = CreateClient(response);
        var person = await client.GetPersonAsync("KWQM-VCX", "test-token");

        person.Should().NotBeNull();
        person.Id.Should().Be("KWQM-VCX");
        person.FullName.Should().Be("John Smith");
        person.GivenName.Should().Be("John");
        person.Surname.Should().Be("Smith");
        person.Gender.Should().Be(GenderType.Male);
        person.BirthDate.Should().Be("1 Jan 1850");
        person.BirthPlace.Should().Be("Springfield, Illinois, United States");
        person.DeathDate.Should().Be("15 Mar 1920");
        person.Facts.Should().HaveCount(2);
    }

    [Fact]
    public async Task GetPersonAsync_FemaleGender_ParsesCorrectly()
    {
        var json = """
            {
                "persons": [{
                    "id": "AAAA-BBB",
                    "names": [{"preferred": true, "nameForms": [{"fullText": "Mary Jones", "parts": []}]}],
                    "gender": {"type": "http://gedcomx.org/Female"},
                    "facts": []
                }]
            }
            """;

        var client = CreateClient(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json)
        });

        var person = await client.GetPersonAsync("AAAA-BBB", "test-token");
        person.Gender.Should().Be(GenderType.Female);
    }

    [Fact]
    public void GetAuthorizationUrl_ContainsRequiredParams()
    {
        var client = CreateClient(new HttpResponseMessage(HttpStatusCode.OK));
        var (url, codeVerifier) = client.GetAuthorizationUrl("test-state", "https://myapp.com/callback");

        url.Should().Contain("response_type=code");
        url.Should().Contain("client_id=test-client-id");
        url.Should().Contain("redirect_uri=");
        url.Should().Contain("state=test-state");
        url.Should().Contain("code_challenge=");
        url.Should().Contain("code_challenge_method=S256");
        url.Should().StartWith("https://identbeta.familysearch.org");
        codeVerifier.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task GetPersonAsync_ThrowsOnEmptyPersons()
    {
        var json = """{"persons": []}""";
        var client = CreateClient(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json)
        });

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => client.GetPersonAsync("XXXX-XXX", "test-token"));
    }
}
