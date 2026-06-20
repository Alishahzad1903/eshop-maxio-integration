namespace eShop.Subscriptions.API.Model;

public sealed record PlanDto(
    int Id,
    string Handle,
    string Name,
    string? Description,
    decimal PriceUsd,
    int Interval,
    string IntervalUnit,
    bool RequiresPaymentMethod);
