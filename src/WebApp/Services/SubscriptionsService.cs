using System.Net;
using System.Net.Http.Json;

namespace eShop.WebApp.Services;

public sealed class SubscriptionsService(HttpClient httpClient)
{
    private const string BaseUrl = "/api/subscriptions";

    public Task<PlanRecord[]?> GetPlansAsync(CancellationToken ct = default)
        => httpClient.GetFromJsonAsync<PlanRecord[]>($"{BaseUrl}/plans", ct);

    public Task<SubscriptionRecord[]?> GetMyAsync(CancellationToken ct = default)
        => httpClient.GetFromJsonAsync<SubscriptionRecord[]>($"{BaseUrl}/mine", ct);

    public async Task<SubscriptionRecord> SubscribeAsync(string productHandle, CancellationToken ct = default)
    {
        var response = await httpClient.PostAsJsonAsync(BaseUrl + "/", new { productHandle }, ct);
        await EnsureSuccessAsync(response, ct);
        return (await response.Content.ReadFromJsonAsync<SubscriptionRecord>(ct))!;
    }

    public Task<UsageSummaryRecord?> GetUsageAsync(int subscriptionId, CancellationToken ct = default)
        => httpClient.GetFromJsonAsync<UsageSummaryRecord>($"{BaseUrl}/{subscriptionId}/usage", ct);

    public async Task<UsageRecord> ReportUsageAsync(int subscriptionId, long quantity, string? memo, string? idempotencyKey, CancellationToken ct = default)
    {
        var response = await httpClient.PostAsJsonAsync(
            $"{BaseUrl}/{subscriptionId}/usage",
            new { quantity, memo, idempotencyKey },
            ct);
        await EnsureSuccessAsync(response, ct);
        return (await response.Content.ReadFromJsonAsync<UsageRecord>(ct))!;
    }

    public async Task<PlanChangePreviewRecord> PreviewPlanChangeAsync(int subscriptionId, string targetProductHandle, CancellationToken ct = default)
    {
        var response = await httpClient.PostAsJsonAsync(
            $"{BaseUrl}/{subscriptionId}/plan-change/preview",
            new { targetProductHandle },
            ct);
        await EnsureSuccessAsync(response, ct);
        return (await response.Content.ReadFromJsonAsync<PlanChangePreviewRecord>(ct))!;
    }

    public async Task<SubscriptionRecord> CommitPlanChangeAsync(
        int subscriptionId,
        string targetProductHandle,
        string timing,
        long? expectedProratedChargeInCents,
        CancellationToken ct = default)
    {
        var response = await httpClient.PostAsJsonAsync(
            $"{BaseUrl}/{subscriptionId}/plan-change",
            new { targetProductHandle, timing, expectedProratedChargeInCents },
            ct);
        await EnsureSuccessAsync(response, ct);
        return (await response.Content.ReadFromJsonAsync<SubscriptionRecord>(ct))!;
    }

    public async Task<LifecycleTransitionRecord> ApplyLifecycleAsync(
        int subscriptionId,
        string action,
        string? cancelTiming,
        string? message,
        CancellationToken ct = default)
    {
        var response = await httpClient.PostAsJsonAsync(
            $"{BaseUrl}/{subscriptionId}/lifecycle",
            new { action, cancelTiming, message },
            ct);
        await EnsureSuccessAsync(response, ct);
        return (await response.Content.ReadFromJsonAsync<LifecycleTransitionRecord>(ct))!;
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var body = await response.Content.ReadAsStringAsync(ct);
        throw new SubscriptionsServiceException(
            $"Subscriptions API call failed: {(int)response.StatusCode} {response.StatusCode}. {body}",
            response.StatusCode,
            body);
    }
}

public sealed class SubscriptionsServiceException(string message, HttpStatusCode statusCode, string responseBody)
    : Exception(message)
{
    public HttpStatusCode StatusCode { get; } = statusCode;
    public string ResponseBody { get; } = responseBody;
}

public sealed record PlanRecord(
    int Id,
    string Handle,
    string Name,
    string? Description,
    decimal PriceUsd,
    int Interval,
    string IntervalUnit,
    bool RequiresPaymentMethod);

public sealed record SubscriptionRecord(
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

public sealed record UsageSummaryRecord(
    int SubscriptionId,
    int ComponentId,
    string ComponentHandle,
    string ComponentName,
    string Kind,
    long PeriodToDateUnitBalance,
    decimal PeriodToDateChargeUsd,
    decimal UnitPriceUsd);

public sealed record UsageRecord(
    long Id,
    long Quantity,
    string? Memo,
    int ComponentId,
    string ComponentHandle,
    int SubscriptionId,
    DateTimeOffset? CreatedAt,
    long PeriodToDateUnitBalance);

public sealed record PlanChangePreviewRecord(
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

public sealed record LifecycleTransitionRecord(
    int SubscriptionId,
    string PreviousState,
    string NewState,
    bool CancelAtEndOfPeriod,
    DateTimeOffset? CanceledAt,
    DateTimeOffset? DelayedCancelAt,
    DateTimeOffset? CurrentPeriodEndsAt);
