namespace eShop.Subscriptions.API.Model;

public sealed record SubscriptionDto(
    int Id,
    string State,
    int ProductId,
    string ProductHandle,
    string ProductName,
    decimal PriceUsd,
    string IntervalUnit,
    int Interval,
    DateTimeOffset? ActivatedAt,
    DateTimeOffset? CurrentPeriodEndsAt,
    DateTimeOffset? NextAssessmentAt,
    bool CancelAtEndOfPeriod,
    DateTimeOffset? CanceledAt);
