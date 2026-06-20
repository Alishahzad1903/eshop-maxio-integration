using System.Text.Json.Serialization;

namespace eShop.Subscriptions.API.Maxio.Models;

public sealed class MaxioComponentResponse
{
    [JsonPropertyName("component")]
    public MaxioComponent Component { get; set; } = default!;
}

public sealed class MaxioComponent
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("handle")]
    public string? Handle { get; set; }

    [JsonPropertyName("kind")]
    public string Kind { get; set; } = string.Empty;

    [JsonPropertyName("pricing_scheme")]
    public string? PricingScheme { get; set; }

    [JsonPropertyName("unit_price")]
    public string? UnitPrice { get; set; }

    [JsonPropertyName("product_family_id")]
    public int ProductFamilyId { get; set; }

    [JsonPropertyName("archived")]
    public bool Archived { get; set; }
}

public sealed class MaxioSubscriptionComponentResponse
{
    [JsonPropertyName("component")]
    public MaxioSubscriptionComponent Component { get; set; } = default!;
}

public sealed class MaxioSubscriptionComponent
{
    [JsonPropertyName("component_id")]
    public int ComponentId { get; set; }

    [JsonPropertyName("subscription_id")]
    public int SubscriptionId { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("kind")]
    public string? Kind { get; set; }

    [JsonPropertyName("unit_name")]
    public string? UnitName { get; set; }

    [JsonPropertyName("unit_balance")]
    public long UnitBalance { get; set; }

    [JsonPropertyName("component_handle")]
    public string? ComponentHandle { get; set; }

    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }
}
