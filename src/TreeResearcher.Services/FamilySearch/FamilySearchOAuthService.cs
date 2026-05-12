using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TreeResearcher.Services.FamilySearch.Models;

namespace TreeResearcher.Services.FamilySearch;

public class FamilySearchOptions
{
    public string ClientId { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://api.familysearch.org";
    public string IdentityBaseUrl { get; set; } = "https://identbeta.familysearch.org";
}

public class FamilySearchOAuthService(
    HttpClient httpClient,
    IOptions<FamilySearchOptions> options,
    ILogger<FamilySearchOAuthService> logger)
{
    private readonly FamilySearchOptions _opts = options.Value;

    public (string AuthorizationUrl, string CodeVerifier) GetAuthorizationUrl(string state, string redirectUri)
    {
        var (verifier, challenge) = GeneratePkce();

        var queryParams = new Dictionary<string, string>
        {
            ["response_type"] = "code",
            ["client_id"] = _opts.ClientId,
            ["redirect_uri"] = redirectUri,
            ["state"] = state,
            ["code_challenge"] = challenge,
            ["code_challenge_method"] = "S256"
        };
        var qs = string.Join("&", queryParams.Select(kv => $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(kv.Value)}"));
        var url = $"{_opts.IdentityBaseUrl}/cis-web/oauth2/v3/authorization?{qs}";

        return (url, verifier);
    }

    public async Task<string> ExchangeCodeForTokenAsync(string code, string redirectUri, string codeVerifier, CancellationToken ct = default)
    {
        var body = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = redirectUri,
            ["client_id"] = _opts.ClientId,
            ["code_verifier"] = codeVerifier
        });

        var request = new HttpRequestMessage(HttpMethod.Post, $"{_opts.IdentityBaseUrl}/cis-web/oauth2/v3/token")
        {
            Content = body
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        logger.LogInformation("Exchanging authorization code for FamilySearch access token");
        var response = await httpClient.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadAsStringAsync(ct);
        var tokenResponse = JsonSerializer.Deserialize<FsTokenResponse>(json)
            ?? throw new InvalidOperationException("Failed to deserialize token response");

        return tokenResponse.AccessToken;
    }

    private static (string Verifier, string Challenge) GeneratePkce()
    {
        var verifierBytes = RandomNumberGenerator.GetBytes(32);
        var verifier = Base64UrlEncode(verifierBytes);
        var challengeBytes = SHA256.HashData(Encoding.ASCII.GetBytes(verifier));
        var challenge = Base64UrlEncode(challengeBytes);
        return (verifier, challenge);
    }

    private static string Base64UrlEncode(byte[] bytes)
        => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
