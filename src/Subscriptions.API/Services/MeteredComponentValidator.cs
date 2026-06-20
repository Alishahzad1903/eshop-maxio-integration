namespace eShop.Subscriptions.API.Services;

public sealed class MeteredComponentMisconfigurationException(string message) : Exception(message);

public interface IMeteredComponentValidator
{
    /// <summary>
    /// Verifies that the configured metered component exists, is of kind
    /// <c>metered_component</c>, lives on the configured product family, and
    /// is not archived. Caches the result so the check runs once per process.
    /// Throws <see cref="MeteredComponentMisconfigurationException"/> on
    /// failure — callers MUST NOT proceed to record usage.
    /// </summary>
    Task<MaxioComponent> EnsureMeteredAsync(CancellationToken ct = default);
}

public sealed class MeteredComponentValidator(
    IMaxioClient client,
    IOptions<MaxioOptions> options,
    ILogger<MeteredComponentValidator> logger) : IMeteredComponentValidator
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private MaxioComponent? _validated;

    public async Task<MaxioComponent> EnsureMeteredAsync(CancellationToken ct = default)
    {
        if (_validated is not null)
        {
            return _validated;
        }

        await _gate.WaitAsync(ct);
        try
        {
            if (_validated is not null)
            {
                return _validated;
            }

            var opts = options.Value;
            var component = await client.GetComponentAsync(opts.MeteredComponentId, ct);
            if (component is null)
            {
                throw new MeteredComponentMisconfigurationException(
                    $"Configured metered component id {opts.MeteredComponentId} was not found in Maxio.");
            }
            if (component.Archived)
            {
                throw new MeteredComponentMisconfigurationException(
                    $"Configured metered component {component.Handle} (id {component.Id}) is archived.");
            }
            if (!string.Equals(component.Kind, "metered_component", StringComparison.OrdinalIgnoreCase))
            {
                throw new MeteredComponentMisconfigurationException(
                    $"Configured component {component.Handle} (id {component.Id}) has kind '{component.Kind}', expected 'metered_component'.");
            }
            if (component.ProductFamilyId != opts.ProductFamilyId)
            {
                throw new MeteredComponentMisconfigurationException(
                    $"Configured component {component.Handle} (id {component.Id}) belongs to product family {component.ProductFamilyId}, but the subscriptions service is configured for family {opts.ProductFamilyId}.");
            }

            logger.LogInformation(
                "Metered component validated: handle={Handle} id={Id} family={FamilyId} unitPrice={UnitPrice}",
                component.Handle, component.Id, component.ProductFamilyId, component.UnitPrice);

            _validated = component;
            return component;
        }
        finally
        {
            _gate.Release();
        }
    }
}
