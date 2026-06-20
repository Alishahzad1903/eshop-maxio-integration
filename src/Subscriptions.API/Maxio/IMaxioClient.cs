namespace eShop.Subscriptions.API.Maxio;

public interface IMaxioClient
{
    Task<IReadOnlyList<MaxioProduct>> ListProductsForFamilyAsync(int productFamilyId, CancellationToken ct = default);

    /// <summary>Returns the customer or <c>null</c> if no customer with that reference exists.</summary>
    Task<MaxioCustomer?> LookupCustomerByReferenceAsync(string reference, CancellationToken ct = default);

    Task<MaxioCustomer> CreateCustomerAsync(CreateMaxioCustomerBody body, CancellationToken ct = default);

    Task<MaxioSubscription> CreateSubscriptionAsync(CreateMaxioSubscriptionBody body, CancellationToken ct = default);

    /// <summary>Returns the subscription or <c>null</c> if not found.</summary>
    Task<MaxioSubscription?> ReadSubscriptionAsync(int subscriptionId, CancellationToken ct = default);

    Task<IReadOnlyList<MaxioSubscription>> ListSubscriptionsForCustomerAsync(int customerId, CancellationToken ct = default);

    Task<MaxioComponent?> GetComponentAsync(int componentId, CancellationToken ct = default);

    Task<MaxioSubscriptionComponent?> ReadSubscriptionComponentAsync(int subscriptionId, int componentId, CancellationToken ct = default);

    Task<MaxioUsage> CreateUsageAsync(int subscriptionId, int componentId, CreateMaxioUsageBody body, CancellationToken ct = default);

    Task<MaxioMigrationPreview> PreviewMigrationAsync(int subscriptionId, MaxioMigrationBody body, CancellationToken ct = default);

    Task<MaxioSubscription> MigrateSubscriptionAsync(int subscriptionId, MaxioMigrationBody body, CancellationToken ct = default);

    Task<MaxioSubscription> UpdateSubscriptionAsync(int subscriptionId, MaxioUpdateSubscriptionBody body, CancellationToken ct = default);

    Task<MaxioSubscription> PauseSubscriptionAsync(int subscriptionId, MaxioPauseBody? body, CancellationToken ct = default);

    Task<MaxioSubscription> ResumeSubscriptionAsync(int subscriptionId, CancellationToken ct = default);

    Task<MaxioSubscription> CancelSubscriptionAsync(int subscriptionId, MaxioCancellationBody? body, CancellationToken ct = default);

    /// <summary>Schedules cancellation at the end of the current billing period; returns the updated subscription (re-read).</summary>
    Task<MaxioSubscription> InitiateDelayedCancellationAsync(int subscriptionId, MaxioCancellationBody? body, CancellationToken ct = default);

    Task<MaxioSubscription> ReactivateSubscriptionAsync(int subscriptionId, CancellationToken ct = default);
}
