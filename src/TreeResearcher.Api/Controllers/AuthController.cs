using Microsoft.AspNetCore.Mvc;
using TreeResearcher.Domain.Services;

namespace TreeResearcher.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController(IFamilySearchService familySearchService, ILogger<AuthController> logger) : ControllerBase
{
    /// <summary>Get the FamilySearch OAuth2 authorization URL and PKCE code verifier.</summary>
    [HttpGet("familysearch/authorize")]
    public IActionResult GetAuthorizationUrl(
        [FromQuery] string redirectUri,
        [FromQuery] string state)
    {
        if (string.IsNullOrWhiteSpace(redirectUri))
            return BadRequest(new { Error = "redirectUri is required" });

        var (authorizationUrl, codeVerifier) = familySearchService.GetAuthorizationUrl(
            state ?? Guid.NewGuid().ToString("N"), redirectUri);

        return Ok(new { AuthorizationUrl = authorizationUrl, CodeVerifier = codeVerifier });
    }

    /// <summary>Exchange authorization code for access token using PKCE.</summary>
    [HttpPost("familysearch/token")]
    public async Task<IActionResult> ExchangeToken(
        [FromBody] TokenExchangeRequest request,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Code))
            return BadRequest(new { Error = "code is required" });
        if (string.IsNullOrWhiteSpace(request.CodeVerifier))
            return BadRequest(new { Error = "codeVerifier is required" });

        try
        {
            logger.LogInformation("Exchanging authorization code for token");
            var token = await familySearchService.ExchangeCodeForTokenAsync(
                request.Code, request.RedirectUri, request.CodeVerifier, ct);
            return Ok(new { AccessToken = token });
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "Token exchange failed");
            return BadRequest(new { Error = "Failed to exchange code for token", Detail = ex.Message });
        }
    }
}

public record TokenExchangeRequest(string Code, string RedirectUri, string CodeVerifier);
