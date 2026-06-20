using System.Text.Json.Serialization;

namespace eShop.Subscriptions.API.Maxio.Models;

public sealed class MaxioMigrationPreviewResponse
{
    [JsonPropertyName("migration")]
    public MaxioMigrationPreview Migration { get; set; } = default!;
}

public sealed class MaxioMigrationPreview
{
    [JsonPropertyName("prorated_adjustment_in_cents")]
    public long ProratedAdjustmentInCents { get; set; }

    [JsonPropertyName("charge_in_cents")]
    public long ChargeInCents { get; set; }

    [JsonPropertyName("payment_due_in_cents")]
    public long PaymentDueInCents { get; set; }

    [JsonPropertyName("credit_applied_in_cents")]
    public long CreditAppliedInCents { get; set; }
}

public sealed class MaxioMigrationRequest
{
    [JsonPropertyName("migration")]
    public MaxioMigrationBody Migration { get; set; } = new();
}

public sealed class MaxioMigrationBody
{
    [JsonPropertyName("product_id")]
    public int? ProductId { get; set; }

    [JsonPropertyName("product_handle")]
    public string? ProductHandle { get; set; }

    /// <summary>
    /// <c>true</c> = keep the current billing period and apply a prorated
    /// adjustment for the new plan. <c>false</c> = restart billing today and
    /// charge full price for the new plan.
    /// </summary>
    [JsonPropertyName("preserve_period")]
    public bool PreservePeriod { get; set; } = true;

    [JsonPropertyName("include_trial")]
    public bool IncludeTrial { get; set; }

    [JsonPropertyName("include_initial_charge")]
    public bool IncludeInitialCharge { get; set; }

    [JsonPropertyName("include_coupons")]
    public bool IncludeCoupons { get; set; } = true;
}

public sealed class MaxioUpdateSubscriptionRequest
{
    [JsonPropertyName("subscription")]
    public MaxioUpdateSubscriptionBody Subscription { get; set; } = new();
}

public sealed class MaxioUpdateSubscriptionBody
{
    [JsonPropertyName("product_id")]
    public int? ProductId { get; set; }

    [JsonPropertyName("product_handle")]
    public string? ProductHandle { get; set; }

    [JsonPropertyName("product_change_delayed")]
    public bool? ProductChangeDelayed { get; set; }
}

public sealed class MaxioCancellationRequest
{
    [JsonPropertyName("subscription")]
    public MaxioCancellationBody Subscription { get; set; } = new();
}

public sealed class MaxioCancellationBody
{
    [JsonPropertyName("cancellation_message")]
    public string? CancellationMessage { get; set; }

    [JsonPropertyName("reason_code")]
    public string? ReasonCode { get; set; }
}

public sealed class MaxioPauseRequest
{
    [JsonPropertyName("hold")]
    public MaxioPauseBody Hold { get; set; } = new();
}

public sealed class MaxioPauseBody
{
    [JsonPropertyName("automatically_resume_at")]
    public DateTimeOffset? AutomaticallyResumeAt { get; set; }
}
