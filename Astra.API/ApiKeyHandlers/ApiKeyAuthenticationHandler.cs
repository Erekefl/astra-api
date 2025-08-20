using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Astra.Application.Services;

public class ApiKeyAuthenticationHandler : AuthenticationHandler<ApiKeyAuthenticationOptions>
{
    private const string ApiKeyHeaderName = "x-api-key";
    private readonly IConfiguration _configuration;
    private readonly IProjectService _projectService;

    public ApiKeyAuthenticationHandler(
        IOptionsMonitor<ApiKeyAuthenticationOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        ISystemClock clock,
        IConfiguration configuration,
        IProjectService projectService)
        : base(options, logger, encoder, clock)
    {
        _configuration = configuration;
        _projectService = projectService;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(ApiKeyHeaderName, out var apiKeyHeaderValues))
        {
            return AuthenticateResult.Fail("API Key header not found.");
        }

        var providedApiKey = apiKeyHeaderValues.ToString();
        
        var pathSegments = Request.Path.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (pathSegments == null || pathSegments.Length < 3)
        {
            return AuthenticateResult.Fail("Project ID is missing in URL path.");
        }

        if (!Guid.TryParse(pathSegments[2], out var projectId))
        {
            return AuthenticateResult.Fail("Invalid Project ID in URL path.");
        }
        
        bool isValid = await _projectService.IsValidApiKeyForProjectAsync(projectId, providedApiKey);
        if (!isValid)
        {
            return AuthenticateResult.Fail("Invalid API key for the specified project.");
        }

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "ApiKeyUser"),
            new Claim(ClaimTypes.Name, "ApiKeyUser")
        };
        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, Scheme.Name);

        return AuthenticateResult.Success(ticket);
    }
}