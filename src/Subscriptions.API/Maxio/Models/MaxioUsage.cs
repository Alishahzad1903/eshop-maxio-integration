using System.Text.Json;
using System.Text.Json.Serialization;

namespace eShop.Subscriptions.API.Maxio.Models;

public sealed class MaxioUsageResponse
{
    [JsonPropertyName("usage")]
    public MaxioUsage Usage { get; set; } = default!;
}

public sealed class MaxioUsage
{
    [JsonPropertyName("id")]
    public long Id { get; set; }

    [JsonPropertyName("memo")]
    public string? Memo { get; set; }

    [JsonPropertyName("created_at")]
    public DateTimeOffset? CreatedAt { get; set; }

    [JsonPropertyName("quantity")]
    public JsonElement Quantity { get; set; }

    [JsonPropertyName("component_id")]
    public int ComponentId { get; set; }

    [JsonPropertyName("component_handle")]
    public string? ComponentHandle { get; set; }

    [JsonPropertyName("subscription_id")]
    public int SubscriptionId { get; set; }
}

public sealed class CreateMaxioUsageRequest
{
    [JsonPropertyName("usage")]
    public CreateMaxioUsageBody Usage { get; set; } = new();
}

public sealed class CreateMaxioUsageBody
{
    [JsonPropertyName("quantity")]
    public long Quantity { get; set; }

    [JsonPropertyName("memo")]
    public string? Memo { get; set; }
}
