namespace eShop.Subscriptions.API.Services;

public interface IIdentityService
{
    string? GetUserIdentity();
    string? GetUserName();
    string? GetUserEmail();
}
