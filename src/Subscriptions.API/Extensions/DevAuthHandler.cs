using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace eShop.Subscriptions.API.Extensions;

/// <summary>
/// Development-only authentication scheme that lets a standalone <c>Subscriptions.API</c>
/// process (no Identity Server) accept a synthetic <c>sub</c> claim via the
/// <c>X-Dev-Sub</c> header. It is registered only when no <c>Identity:Url</c> is
/// configured, so production paths via the AppHost (which always set
/// <c>Identity__Url</c>) are unaffected.
/// </summary>
internal sealed class DevAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "DevAuth";
    public const string DevSubHeader = "X-Dev-Sub";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Context.Request.Headers.TryGetValue(DevSubHeader, out var sub) || string.IsNullOrWhiteSpace(sub))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var claims = new[]
        {
            new Claim("sub", sub!),
            new Claim(ClaimTypes.NameIdentifier, sub!),
            new Claim("name", $"DevUser-{sub}"),
            new Claim("email", $"{sub}@dev.local"),
        };
        var identity = new ClaimsIdentity(claims, SchemeName, "name", ClaimTypes.Role);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
