using System.Diagnostics.CodeAnalysis;

namespace eShop.Subscriptions.API.Model;

public enum LifecycleAction
{
    Pause = 0,
    Resume = 1,
    Cancel = 2,
    Reactivate = 3,
}

public enum CancelTiming
{
    Immediate = 0,
    EndOfPeriod = 1,
}

public sealed class LifecycleRequest
{
    public LifecycleAction Action { get; set; }

    /// <summary>Only meaningful when <see cref="Action"/> is <c>Cancel</c>.</summary>
    public CancelTiming? CancelTiming { get; set; }

    public string? Message { get; set; }

    public bool IsValid([NotNullWhen(false)] out string? error)
    {
        if (Action == LifecycleAction.Cancel && CancelTiming is null)
        {
            error = "cancelTiming is required when action=Cancel (Immediate or EndOfPeriod).";
            return false;
        }
        error = null;
        return true;
    }
}

public sealed record LifecycleTransitionDto(
    int SubscriptionId,
    string PreviousState,
    string NewState,
    bool CancelAtEndOfPeriod,
    DateTimeOffset? CanceledAt,
    DateTimeOffset? DelayedCancelAt,
    DateTimeOffset? CurrentPeriodEndsAt);
