using System.Diagnostics.CodeAnalysis;

namespace eShop.Subscriptions.API.Model;

public enum PlanChangeTiming
{
    Immediate = 0,
    AtRenewal = 1,
}

public sealed class PlanChangePreviewRequest
{
    public string? TargetProductHandle { get; set; }
    public int? TargetProductId { get; set; }

    public bool IsValid([NotNullWhen(false)] out string? error)
    {
        if (string.IsNullOrWhiteSpace(TargetProductHandle) && TargetProductId is null or <= 0)
        {
            error = "Either targetProductHandle or targetProductId is required.";
            return false;
        }
        error = null;
        return true;
    }
}

public sealed class PlanChangeCommitRequest
{
    public string? TargetProductHandle { get; set; }
    public int? TargetProductId { get; set; }
    public PlanChangeTiming Timing { get; set; } = PlanChangeTiming.Immediate;

    /// <summary>
    /// Optional. When set on an Immediate commit, the server re-runs the preview
    /// and rejects the commit with 409 if the new prorated charge differs from
    /// this value — guards AC-07b (stale preview).
    /// </summary>
    public long? ExpectedProratedChargeInCents { get; set; }

    public bool IsValid([NotNullWhen(false)] out string? error)
    {
        if (string.IsNullOrWhiteSpace(TargetProductHandle) && TargetProductId is null or <= 0)
        {
            error = "Either targetProductHandle or targetProductId is required.";
            return false;
        }
        error = null;
        return true;
    }
}

public sealed record PlanChangePreviewDto(
    int SubscriptionId,
    int FromProductId,
    string FromProductHandle,
    int? ToProductId,
    string? ToProductHandle,
    long ProratedAdjustmentInCents,
    long ChargeInCents,
    long PaymentDueInCents,
    long CreditAppliedInCents,
    decimal ProratedAdjustmentUsd,
    decimal PaymentDueUsd,
    DateTimeOffset? CurrentPeriodEndsAt);
