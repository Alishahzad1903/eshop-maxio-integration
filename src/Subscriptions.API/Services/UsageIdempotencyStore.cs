using System.Collections.Concurrent;

namespace eShop.Subscriptions.API.Services;

/// <summary>
/// Process-lifetime cache of usage reports keyed by the caller-supplied
/// idempotency key. Plan.md §11.2 — persistence is optional, so this stays
/// in memory and resets on restart. That is the documented limit for the
/// demo path; a production deployment would back this with the SubscriptionsContext outbox.
/// </summary>
public interface IUsageIdempotencyStore
{
    bool TryGet(string key, out UsageDto value);
    void Set(string key, UsageDto value);
}

public sealed class UsageIdempotencyStore : IUsageIdempotencyStore
{
    private readonly ConcurrentDictionary<string, UsageDto> _cache = new(StringComparer.Ordinal);

    public bool TryGet(string key, out UsageDto value) => _cache.TryGetValue(key, out value!);

    public void Set(string key, UsageDto value) => _cache[key] = value;
}
