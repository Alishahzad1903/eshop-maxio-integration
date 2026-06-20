using System.Diagnostics.CodeAnalysis;

namespace eShop.Subscriptions.API.Model;

public sealed class ReportUsageRequest
{
    public long Quantity { get; set; }
    public string? Memo { get; set; }

    /// <summary>
    /// Caller-supplied key for deduplicating retries / event-bus redeliveries.
    /// If omitted, the request is treated as non-idempotent.
    /// </summary>
    public string? IdempotencyKey { get; set; }

    public bool IsValid([NotNullWhen(false)] out string? error)
    {
        if (Quantity == 0)
        {
            error = "quantity must be non-zero. Use a negative quantity to deduct previously-reported usage.";
            return false;
        }
        error = null;
        return true;
    }
}

public sealed record UsageDto(
    long Id,
    long Quantity,
    string? Memo,
    int ComponentId,
    string ComponentHandle,
    int SubscriptionId,
    DateTimeOffset? CreatedAt,
    long PeriodToDateUnitBalance);

public sealed record UsageSummaryDto(
    int SubscriptionId,
    int ComponentId,
    string ComponentHandle,
    string ComponentName,
    string Kind,
    long PeriodToDateUnitBalance,
    decimal PeriodToDateChargeUsd,
    decimal UnitPriceUsd);
