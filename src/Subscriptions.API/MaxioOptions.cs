using System.ComponentModel.DataAnnotations;

namespace eShop.Subscriptions.API;

public sealed class MaxioOptions
{
    [Required]
    public string ApiKey { get; set; } = string.Empty;

    [Required]
    public string Subdomain { get; set; } = string.Empty;

    public string Environment { get; set; } = "US";

    [Required]
    public string ProductFamilyHandle { get; set; } = string.Empty;

    public int ProductFamilyId { get; set; }

    [Required]
    public string DefaultProductHandle { get; set; } = string.Empty;

    public int DefaultProductId { get; set; }

    public string AlternateProductHandle { get; set; } = string.Empty;

    public int AlternateProductId { get; set; }

    public string MeteredComponentHandle { get; set; } = string.Empty;

    public int MeteredComponentId { get; set; }

    public Uri GetBaseAddress()
        => Environment.Equals("EU", StringComparison.OrdinalIgnoreCase)
            ? new Uri($"https://{Subdomain}.ebilling.maxio.com")
            : new Uri($"https://{Subdomain}.chargify.com");
}
