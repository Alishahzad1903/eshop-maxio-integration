namespace eShop.Subscriptions.API.Services;

public class IdentityService(IHttpContextAccessor context) : IIdentityService
{
    public string? GetUserIdentity()
        => context.HttpContext?.User.FindFirst("sub")?.Value;

    public string? GetUserName()
        => context.HttpContext?.User.Identity?.Name
           ?? context.HttpContext?.User.FindFirst("name")?.Value;

    public string? GetUserEmail()
        => context.HttpContext?.User.FindFirst("email")?.Value;
}
