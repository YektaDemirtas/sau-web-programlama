using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using VTS.Models;
using VTS.Services;

namespace VTS.Authentication;

public static class McpTokenAuthenticationDefaults
{
    public const string AuthenticationScheme = "McpToken";
}

public class McpTokenAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    private readonly IMcpTokenService _mcpTokenService;
    private readonly UserManager<ApplicationUser> _userManager;

    public McpTokenAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IMcpTokenService mcpTokenService,
        UserManager<ApplicationUser> userManager)
        : base(options, logger, encoder)
    {
        _mcpTokenService = mcpTokenService;
        _userManager = userManager;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var rawToken = ExtractToken();
        if (string.IsNullOrEmpty(rawToken))
        {
            return AuthenticateResult.NoResult();
        }

        var user = await _mcpTokenService.ValidateTokenAsync(rawToken);
        if (user is null)
        {
            return AuthenticateResult.Fail("Geçersiz MCP erişim anahtarı.");
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Name, user.UserName ?? user.Email ?? user.Id),
            new(ClaimTypes.Email, user.Email ?? string.Empty)
        };

        var roles = await _userManager.GetRolesAsync(user);
        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, Scheme.Name);

        return AuthenticateResult.Success(ticket);
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = "Bearer realm=\"VTS MCP\"";
        return Task.CompletedTask;
    }

    private string? ExtractToken()
    {
        if (Request.Headers.TryGetValue("Authorization", out var authHeader))
        {
            var value = authHeader.ToString();
            if (value.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                return value["Bearer ".Length..].Trim();
            }
        }

        if (Request.Headers.TryGetValue("X-MCP-Token", out var customHeader))
        {
            var token = customHeader.ToString().Trim();
            if (!string.IsNullOrEmpty(token))
            {
                return token;
            }
        }

        return null;
    }
}
