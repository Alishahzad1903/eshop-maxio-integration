using System.Diagnostics.CodeAnalysis;

namespace eShop.Subscriptions.API.Model;

public sealed class SubscribeRequest
{
    /// <summary>
    /// Either the product handle (e.g. "eshop-pro") or the product id (e.g. 7111477).
    /// One of <see cref="ProductHandle"/> or <see cref="ProductId"/> must be set.
    /// </summary>
    public string? ProductHandle { get; set; }

    public int? ProductId { get; set; }

    public bool IsValid([NotNullWhen(false)] out string? error)
    {
        if (string.IsNullOrWhiteSpace(ProductHandle) && ProductId is null or <= 0)
        {
            error = "Either productHandle or productId is required.";
            return false;
        }
        error = null;
        return true;
    }
}
