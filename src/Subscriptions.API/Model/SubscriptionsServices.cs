using eShop.Subscriptions.API.Services;
using Microsoft.AspNetCore.Mvc;

namespace eShop.Subscriptions.API.Model;

public sealed class SubscriptionsServices(
    [FromServices] IMaxioClient maxio,
    [FromServices] IOptions<MaxioOptions> options,
    [FromServices] IIdentityService identity,
    [FromServices] IMeteredComponentValidator meteredValidator,
    [FromServices] IUsageIdempotencyStore idempotencyStore,
    [FromServices] ILogger<SubscriptionsServices> logger)
{
    public IMaxioClient Maxio { get; } = maxio;
    public IOptions<MaxioOptions> Options { get; } = options;
    public IIdentityService Identity { get; } = identity;
    public IMeteredComponentValidator MeteredValidator { get; } = meteredValidator;
    public IUsageIdempotencyStore IdempotencyStore { get; } = idempotencyStore;
    public ILogger<SubscriptionsServices> Logger { get; } = logger;
}
