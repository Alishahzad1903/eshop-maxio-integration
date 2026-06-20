using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace eShop.Subscriptions.API.Maxio;

public sealed class MaxioClient(HttpClient httpClient, ILogger<MaxioClient> logger) : IMaxioClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    public async Task<IReadOnlyList<MaxioProduct>> ListProductsForFamilyAsync(int productFamilyId, CancellationToken ct = default)
    {
        var path = $"/product_families/{productFamilyId}/products.json";
        using var response = await httpClient.GetAsync(path, ct);
        await EnsureSuccessAsync(response, path, ct);

        var wrappers = await response.Content.ReadFromJsonAsync<List<MaxioProductResponse>>(JsonOptions, ct);
        if (wrappers is null)
        {
            return Array.Empty<MaxioProduct>();
        }

        return wrappers
            .Select(w => w.Product)
            .Where(p => p is not null && p.ArchivedAt is null)
            .ToList();
    }

    public async Task<MaxioCustomer?> LookupCustomerByReferenceAsync(string reference, CancellationToken ct = default)
    {
        var path = $"/customers/lookup.json?reference={Uri.EscapeDataString(reference)}";
        using var response = await httpClient.GetAsync(path, ct);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
        await EnsureSuccessAsync(response, path, ct);

        var wrapper = await response.Content.ReadFromJsonAsync<MaxioCustomerResponse>(JsonOptions, ct);
        return wrapper?.Customer;
    }

    public async Task<MaxioCustomer> CreateCustomerAsync(CreateMaxioCustomerBody body, CancellationToken ct = default)
    {
        const string path = "/customers.json";
        var request = new CreateMaxioCustomerRequest { Customer = body };
        using var response = await httpClient.PostAsJsonAsync(path, request, JsonOptions, ct);
        await EnsureSuccessAsync(response, path, ct);

        var wrapper = await response.Content.ReadFromJsonAsync<MaxioCustomerResponse>(JsonOptions, ct);
        return wrapper?.Customer
            ?? throw new MaxioApiException("Maxio createCustomer returned an empty body.", response.StatusCode, string.Empty);
    }

    public async Task<MaxioSubscription> CreateSubscriptionAsync(CreateMaxioSubscriptionBody body, CancellationToken ct = default)
    {
        const string path = "/subscriptions.json";
        var request = new CreateMaxioSubscriptionRequest { Subscription = body };
        using var response = await httpClient.PostAsJsonAsync(path, request, JsonOptions, ct);
        await EnsureSuccessAsync(response, path, ct);

        var wrapper = await response.Content.ReadFromJsonAsync<MaxioSubscriptionResponse>(JsonOptions, ct);
        return wrapper?.Subscription
            ?? throw new MaxioApiException("Maxio createSubscription returned an empty body.", response.StatusCode, string.Empty);
    }

    public async Task<IReadOnlyList<MaxioSubscription>> ListSubscriptionsForCustomerAsync(int customerId, CancellationToken ct = default)
    {
        var path = $"/customers/{customerId}/subscriptions.json";
        using var response = await httpClient.GetAsync(path, ct);
        await EnsureSuccessAsync(response, path, ct);

        var wrappers = await response.Content.ReadFromJsonAsync<List<MaxioSubscriptionResponse>>(JsonOptions, ct);
        if (wrappers is null)
        {
            return Array.Empty<MaxioSubscription>();
        }

        return wrappers.Select(w => w.Subscription).ToList();
    }

    public async Task<MaxioSubscription?> ReadSubscriptionAsync(int subscriptionId, CancellationToken ct = default)
    {
        var path = $"/subscriptions/{subscriptionId}.json";
        using var response = await httpClient.GetAsync(path, ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
        await EnsureSuccessAsync(response, path, ct);

        var wrapper = await response.Content.ReadFromJsonAsync<MaxioSubscriptionResponse>(JsonOptions, ct);
        return wrapper?.Subscription;
    }

    public async Task<MaxioComponent?> GetComponentAsync(int componentId, CancellationToken ct = default)
    {
        var path = $"/components/{componentId}.json";
        using var response = await httpClient.GetAsync(path, ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
        await EnsureSuccessAsync(response, path, ct);

        var wrapper = await response.Content.ReadFromJsonAsync<MaxioComponentResponse>(JsonOptions, ct);
        return wrapper?.Component;
    }

    public async Task<MaxioSubscriptionComponent?> ReadSubscriptionComponentAsync(int subscriptionId, int componentId, CancellationToken ct = default)
    {
        var path = $"/subscriptions/{subscriptionId}/components/{componentId}.json";
        using var response = await httpClient.GetAsync(path, ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
        await EnsureSuccessAsync(response, path, ct);

        var wrapper = await response.Content.ReadFromJsonAsync<MaxioSubscriptionComponentResponse>(JsonOptions, ct);
        return wrapper?.Component;
    }

    public async Task<MaxioUsage> CreateUsageAsync(int subscriptionId, int componentId, CreateMaxioUsageBody body, CancellationToken ct = default)
    {
        var path = $"/subscriptions/{subscriptionId}/components/{componentId}/usages.json";
        var request = new CreateMaxioUsageRequest { Usage = body };
        using var response = await httpClient.PostAsJsonAsync(path, request, JsonOptions, ct);
        await EnsureSuccessAsync(response, path, ct);

        var wrapper = await response.Content.ReadFromJsonAsync<MaxioUsageResponse>(JsonOptions, ct);
        return wrapper?.Usage
            ?? throw new MaxioApiException("Maxio createUsage returned an empty body.", response.StatusCode, string.Empty);
    }

    public async Task<MaxioMigrationPreview> PreviewMigrationAsync(int subscriptionId, MaxioMigrationBody body, CancellationToken ct = default)
    {
        var path = $"/subscriptions/{subscriptionId}/migrations/preview.json";
        var request = new MaxioMigrationRequest { Migration = body };
        using var response = await httpClient.PostAsJsonAsync(path, request, JsonOptions, ct);
        await EnsureSuccessAsync(response, path, ct);

        var wrapper = await response.Content.ReadFromJsonAsync<MaxioMigrationPreviewResponse>(JsonOptions, ct);
        return wrapper?.Migration
            ?? throw new MaxioApiException("Maxio previewMigration returned an empty body.", response.StatusCode, string.Empty);
    }

    public async Task<MaxioSubscription> MigrateSubscriptionAsync(int subscriptionId, MaxioMigrationBody body, CancellationToken ct = default)
    {
        var path = $"/subscriptions/{subscriptionId}/migrations.json";
        var request = new MaxioMigrationRequest { Migration = body };
        using var response = await httpClient.PostAsJsonAsync(path, request, JsonOptions, ct);
        await EnsureSuccessAsync(response, path, ct);

        var wrapper = await response.Content.ReadFromJsonAsync<MaxioSubscriptionResponse>(JsonOptions, ct);
        return wrapper?.Subscription
            ?? throw new MaxioApiException("Maxio migrateSubscription returned an empty body.", response.StatusCode, string.Empty);
    }

    public async Task<MaxioSubscription> UpdateSubscriptionAsync(int subscriptionId, MaxioUpdateSubscriptionBody body, CancellationToken ct = default)
    {
        var path = $"/subscriptions/{subscriptionId}.json";
        var request = new MaxioUpdateSubscriptionRequest { Subscription = body };
        using var content = JsonContent.Create(request, options: JsonOptions);
        using var response = await httpClient.PutAsync(path, content, ct);
        await EnsureSuccessAsync(response, path, ct);

        var wrapper = await response.Content.ReadFromJsonAsync<MaxioSubscriptionResponse>(JsonOptions, ct);
        return wrapper?.Subscription
            ?? throw new MaxioApiException("Maxio updateSubscription returned an empty body.", response.StatusCode, string.Empty);
    }

    public async Task<MaxioSubscription> PauseSubscriptionAsync(int subscriptionId, MaxioPauseBody? body, CancellationToken ct = default)
    {
        var path = $"/subscriptions/{subscriptionId}/hold.json";
        var request = new MaxioPauseRequest { Hold = body ?? new MaxioPauseBody() };
        using var response = await httpClient.PostAsJsonAsync(path, request, JsonOptions, ct);
        await EnsureSuccessAsync(response, path, ct);

        var wrapper = await response.Content.ReadFromJsonAsync<MaxioSubscriptionResponse>(JsonOptions, ct);
        return wrapper?.Subscription
            ?? throw new MaxioApiException("Maxio pauseSubscription returned an empty body.", response.StatusCode, string.Empty);
    }

    public async Task<MaxioSubscription> ResumeSubscriptionAsync(int subscriptionId, CancellationToken ct = default)
    {
        var path = $"/subscriptions/{subscriptionId}/resume.json";
        using var response = await httpClient.PostAsync(path, content: null, ct);
        await EnsureSuccessAsync(response, path, ct);

        var wrapper = await response.Content.ReadFromJsonAsync<MaxioSubscriptionResponse>(JsonOptions, ct);
        return wrapper?.Subscription
            ?? throw new MaxioApiException("Maxio resumeSubscription returned an empty body.", response.StatusCode, string.Empty);
    }

    public async Task<MaxioSubscription> CancelSubscriptionAsync(int subscriptionId, MaxioCancellationBody? body, CancellationToken ct = default)
    {
        var path = $"/subscriptions/{subscriptionId}.json";
        using var request = new HttpRequestMessage(HttpMethod.Delete, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(new MaxioCancellationRequest { Subscription = body }, options: JsonOptions);
        }
        using var response = await httpClient.SendAsync(request, ct);
        await EnsureSuccessAsync(response, path, ct);

        var wrapper = await response.Content.ReadFromJsonAsync<MaxioSubscriptionResponse>(JsonOptions, ct);
        return wrapper?.Subscription
            ?? throw new MaxioApiException("Maxio cancelSubscription returned an empty body.", response.StatusCode, string.Empty);
    }

    public async Task<MaxioSubscription> InitiateDelayedCancellationAsync(int subscriptionId, MaxioCancellationBody? body, CancellationToken ct = default)
    {
        var path = $"/subscriptions/{subscriptionId}/delayed_cancel.json";
        using var content = body is null
            ? null
            : JsonContent.Create(new MaxioCancellationRequest { Subscription = body }, options: JsonOptions);
        using var response = await httpClient.PostAsync(path, content, ct);
        await EnsureSuccessAsync(response, path, ct);
        // The Maxio response for delayed_cancel is just `{message}`. Re-read the
        // subscription to surface the updated state (cancel_at_end_of_period=true).
        return await ReadSubscriptionAsync(subscriptionId, ct)
            ?? throw new MaxioApiException(
                "Subscription disappeared after delayed cancellation.",
                System.Net.HttpStatusCode.NotFound,
                string.Empty);
    }

    public async Task<MaxioSubscription> ReactivateSubscriptionAsync(int subscriptionId, CancellationToken ct = default)
    {
        var path = $"/subscriptions/{subscriptionId}/reactivate.json";
        using var response = await httpClient.PutAsync(path, content: null, ct);
        await EnsureSuccessAsync(response, path, ct);

        var wrapper = await response.Content.ReadFromJsonAsync<MaxioSubscriptionResponse>(JsonOptions, ct);
        return wrapper?.Subscription
            ?? throw new MaxioApiException("Maxio reactivateSubscription returned an empty body.", response.StatusCode, string.Empty);
    }

    private async Task EnsureSuccessAsync(HttpResponseMessage response, string path, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var body = await response.Content.ReadAsStringAsync(ct);
        logger.LogWarning("Maxio call '{Path}' returned {Status}: {Body}", path, (int)response.StatusCode, body);

        throw new MaxioApiException(
            $"Maxio call '{path}' failed with status {(int)response.StatusCode} {response.StatusCode}. Body: {body}",
            response.StatusCode,
            body);
    }
}
