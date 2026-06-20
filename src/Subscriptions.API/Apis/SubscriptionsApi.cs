using System.Globalization;
using System.Net;
using eShop.Subscriptions.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace eShop.Subscriptions.API.Apis;

public static class SubscriptionsApi
{
    public static IEndpointRouteBuilder MapSubscriptionsApi(this IEndpointRouteBuilder app)
    {
        var vApi = app.NewVersionedApi("Subscriptions");
        var v1 = vApi.MapGroup("api/subscriptions").HasApiVersion(1, 0);

        v1.MapGet("/plans", GetPlans)
            .AllowAnonymous()
            .WithName("ListPlans")
            .WithSummary("List subscription plans")
            .WithDescription("Returns the recurring plans available in the configured Maxio product family.")
            .WithTags("Plans");

        v1.MapPost("/", Subscribe)
            .RequireAuthorization()
            .WithName("Subscribe")
            .WithSummary("Subscribe to a plan")
            .WithDescription("Ensures a Maxio customer exists for the authenticated user, then enrolls them in the chosen plan.")
            .WithTags("Subscriptions");

        v1.MapGet("/mine", GetMySubscriptions)
            .RequireAuthorization()
            .WithName("MySubscriptions")
            .WithSummary("List my subscriptions")
            .WithDescription("Returns the authenticated user's Maxio subscriptions.")
            .WithTags("Subscriptions");

        v1.MapPost("/{subscriptionId:int}/usage", ReportUsage)
            .RequireAuthorization()
            .WithName("ReportUsage")
            .WithSummary("Report metered usage")
            .WithDescription("Records consumption against the configured metered component for one of the caller's subscriptions. Idempotent on IdempotencyKey.")
            .WithTags("Usage");

        v1.MapGet("/{subscriptionId:int}/usage", GetUsageSummary)
            .RequireAuthorization()
            .WithName("UsageSummary")
            .WithSummary("Period-to-date usage")
            .WithDescription("Returns the current unit balance accumulated against the metered component for the given subscription.")
            .WithTags("Usage");

        v1.MapPost("/{subscriptionId:int}/plan-change/preview", PreviewPlanChange)
            .RequireAuthorization()
            .WithName("PreviewPlanChange")
            .WithSummary("Preview a plan change")
            .WithDescription("Returns the prorated adjustment if the subscription is moved to a different plan now. Read-only.")
            .WithTags("PlanChange");

        v1.MapPost("/{subscriptionId:int}/plan-change", CommitPlanChange)
            .RequireAuthorization()
            .WithName("CommitPlanChange")
            .WithSummary("Commit a plan change")
            .WithDescription("Moves the subscription to a different plan either immediately (with proration) or at the next renewal (no proration).")
            .WithTags("PlanChange");

        v1.MapPost("/{subscriptionId:int}/lifecycle", ApplyLifecycle)
            .RequireAuthorization()
            .WithName("ApplyLifecycle")
            .WithSummary("Apply a lifecycle action")
            .WithDescription("Pause, resume, cancel (immediate or end-of-period), or reactivate the subscription.")
            .WithTags("Lifecycle");

        return app;
    }

    [ProducesResponseType<PlanDto[]>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway, "application/problem+json")]
    public static async Task<Results<Ok<PlanDto[]>, ProblemHttpResult>> GetPlans(
        [AsParameters] SubscriptionsServices services,
        CancellationToken cancellationToken)
    {
        try
        {
            var products = await services.Maxio.ListProductsForFamilyAsync(
                services.Options.Value.ProductFamilyId,
                cancellationToken);

            var plans = products
                .Select(p => new PlanDto(
                    p.Id,
                    p.Handle ?? string.Empty,
                    p.Name,
                    p.Description,
                    PriceUsd: p.PriceInCents / 100m,
                    p.Interval,
                    p.IntervalUnit,
                    RequiresPaymentMethod: p.RequireCreditCard))
                .ToArray();

            return TypedResults.Ok(plans);
        }
        catch (MaxioApiException ex)
        {
            services.Logger.LogError(ex, "Maxio rejected ListProductsForFamily");
            return TypedResults.Problem(
                title: "Billing provider error",
                detail: ex.Message,
                statusCode: StatusCodes.Status502BadGateway);
        }
    }

    [ProducesResponseType<SubscriptionDto>(StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway, "application/problem+json")]
    public static async Task<Results<Created<SubscriptionDto>, BadRequest<ProblemDetails>, UnauthorizedHttpResult, ProblemHttpResult>> Subscribe(
        [AsParameters] SubscriptionsServices services,
        [FromBody] SubscribeRequest request,
        CancellationToken cancellationToken)
    {
        if (!request.IsValid(out var validationError))
        {
            return TypedResults.BadRequest(new ProblemDetails { Title = "Invalid request", Detail = validationError });
        }

        var userId = services.Identity.GetUserIdentity();
        if (string.IsNullOrWhiteSpace(userId))
        {
            return TypedResults.Unauthorized();
        }

        var options = services.Options.Value;

        try
        {
            // Idempotency: look up the Maxio customer by the eShop user id (JWT sub claim).
            // Plan.md §4.4 — the sub claim is the stable customer reference.
            var customer = await services.Maxio.LookupCustomerByReferenceAsync(userId, cancellationToken);
            if (customer is null)
            {
                var (firstName, lastName) = SplitName(services.Identity.GetUserName());
                var email = services.Identity.GetUserEmail() ?? $"{userId}@eshop.local";

                customer = await services.Maxio.CreateCustomerAsync(new CreateMaxioCustomerBody
                {
                    FirstName = firstName,
                    LastName = lastName,
                    Email = email,
                    Reference = userId,
                    Organization = "eShop",
                }, cancellationToken);

                services.Logger.LogInformation(
                    "Created Maxio customer {CustomerId} for eShop user {UserId}", customer.Id, userId);
            }

            // Enroll the customer in the chosen product. Both demo plans have
            // requires_payment_method=off, so payment_collection_method=remittance
            // skips card capture (plan.md UC1 success path).
            var subscription = await services.Maxio.CreateSubscriptionAsync(new CreateMaxioSubscriptionBody
            {
                ProductHandle = request.ProductHandle,
                ProductId = request.ProductId,
                CustomerId = customer.Id,
                PaymentCollectionMethod = "remittance",
            }, cancellationToken);

            services.Logger.LogInformation(
                "Activated Maxio subscription {SubscriptionId} (state={State}) for eShop user {UserId} on product {Product}",
                subscription.Id, subscription.State, userId,
                subscription.Product?.Handle ?? request.ProductHandle ?? request.ProductId?.ToString());

            return TypedResults.Created($"/api/subscriptions/{subscription.Id}", ToDto(subscription));
        }
        catch (MaxioApiException ex) when (ex.StatusCode == HttpStatusCode.UnprocessableEntity)
        {
            services.Logger.LogWarning(ex, "Maxio rejected subscribe with 422 — plan may require payment details");
            return TypedResults.Problem(
                title: "Billing validation failed",
                detail: ex.ResponseBody,
                statusCode: StatusCodes.Status422UnprocessableEntity);
        }
        catch (MaxioApiException ex)
        {
            services.Logger.LogError(ex, "Maxio rejected subscribe");
            return TypedResults.Problem(
                title: "Billing provider error",
                detail: ex.Message,
                statusCode: StatusCodes.Status502BadGateway);
        }
    }

    [ProducesResponseType<SubscriptionDto[]>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway, "application/problem+json")]
    public static async Task<Results<Ok<SubscriptionDto[]>, UnauthorizedHttpResult, ProblemHttpResult>> GetMySubscriptions(
        [AsParameters] SubscriptionsServices services,
        CancellationToken cancellationToken)
    {
        var userId = services.Identity.GetUserIdentity();
        if (string.IsNullOrWhiteSpace(userId))
        {
            return TypedResults.Unauthorized();
        }

        try
        {
            var customer = await services.Maxio.LookupCustomerByReferenceAsync(userId, cancellationToken);
            if (customer is null)
            {
                return TypedResults.Ok(Array.Empty<SubscriptionDto>());
            }

            var subscriptions = await services.Maxio.ListSubscriptionsForCustomerAsync(customer.Id, cancellationToken);
            return TypedResults.Ok(subscriptions.Select(ToDto).ToArray());
        }
        catch (MaxioApiException ex)
        {
            services.Logger.LogError(ex, "Maxio rejected ListSubscriptionsForCustomer");
            return TypedResults.Problem(
                title: "Billing provider error",
                detail: ex.Message,
                statusCode: StatusCodes.Status502BadGateway);
        }
    }

    [ProducesResponseType<UsageDto>(StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway, "application/problem+json")]
    public static async Task<Results<Created<UsageDto>, Ok<UsageDto>, BadRequest<ProblemDetails>, UnauthorizedHttpResult, NotFound<ProblemDetails>, ProblemHttpResult>> ReportUsage(
        [AsParameters] SubscriptionsServices services,
        int subscriptionId,
        [FromBody] ReportUsageRequest request,
        CancellationToken cancellationToken)
    {
        if (!request.IsValid(out var validationError))
        {
            return TypedResults.BadRequest(new ProblemDetails { Title = "Invalid request", Detail = validationError });
        }

        var userId = services.Identity.GetUserIdentity();
        if (string.IsNullOrWhiteSpace(userId))
        {
            return TypedResults.Unauthorized();
        }

        // Idempotency replay (AC-12).
        var dedupeKey = !string.IsNullOrWhiteSpace(request.IdempotencyKey)
            ? $"{userId}|{subscriptionId}|{request.IdempotencyKey}"
            : null;
        if (dedupeKey is not null && services.IdempotencyStore.TryGet(dedupeKey, out var cached))
        {
            services.Logger.LogInformation(
                "Idempotent replay for usage key={Key} subscription={SubscriptionId} — returning cached result",
                request.IdempotencyKey, subscriptionId);
            return TypedResults.Ok(cached);
        }

        MaxioComponent component;
        try
        {
            // Refuse to send usage to Maxio unless the configured component is
            // truly metered and on the right family (UC2 failure scenario).
            component = await services.MeteredValidator.EnsureMeteredAsync(cancellationToken);
        }
        catch (MeteredComponentMisconfigurationException ex)
        {
            services.Logger.LogError(ex, "Metered component validation failed");
            return TypedResults.Problem(
                title: "Metered component is misconfigured",
                detail: ex.Message,
                statusCode: StatusCodes.Status500InternalServerError);
        }
        catch (MaxioApiException ex)
        {
            services.Logger.LogError(ex, "Maxio component lookup failed during validation");
            return TypedResults.Problem(
                title: "Billing provider error",
                detail: ex.Message,
                statusCode: StatusCodes.Status502BadGateway);
        }

        try
        {
            // Verify subscription ownership: customer.reference must equal the
            // caller's `sub` claim. Treat mismatches as 404 to avoid leaking
            // whether the id exists at all.
            var subscription = await services.Maxio.ReadSubscriptionAsync(subscriptionId, cancellationToken);
            if (subscription is null || !string.Equals(subscription.Customer?.Reference, userId, StringComparison.Ordinal))
            {
                return TypedResults.NotFound(new ProblemDetails
                {
                    Title = "Subscription not found",
                    Detail = $"No subscription with id {subscriptionId} belongs to the authenticated user.",
                });
            }

            var usage = await services.Maxio.CreateUsageAsync(
                subscriptionId,
                component.Id,
                new CreateMaxioUsageBody { Quantity = request.Quantity, Memo = request.Memo },
                cancellationToken);

            var subComponent = await services.Maxio.ReadSubscriptionComponentAsync(subscriptionId, component.Id, cancellationToken);

            var dto = new UsageDto(
                Id: usage.Id,
                Quantity: request.Quantity,
                Memo: usage.Memo ?? request.Memo,
                ComponentId: usage.ComponentId == 0 ? component.Id : usage.ComponentId,
                ComponentHandle: usage.ComponentHandle ?? component.Handle ?? string.Empty,
                SubscriptionId: usage.SubscriptionId == 0 ? subscriptionId : usage.SubscriptionId,
                CreatedAt: usage.CreatedAt,
                PeriodToDateUnitBalance: subComponent?.UnitBalance ?? 0);

            if (dedupeKey is not null)
            {
                services.IdempotencyStore.Set(dedupeKey, dto);
            }

            services.Logger.LogInformation(
                "Recorded usage: subscription={SubscriptionId} component={ComponentHandle} quantity={Quantity} unitBalance={UnitBalance}",
                subscriptionId, component.Handle, request.Quantity, dto.PeriodToDateUnitBalance);

            return TypedResults.Created($"/api/subscriptions/{subscriptionId}/usage/{usage.Id}", dto);
        }
        catch (MaxioApiException ex) when (ex.StatusCode == HttpStatusCode.UnprocessableEntity)
        {
            services.Logger.LogWarning(ex, "Maxio rejected createUsage with 422");
            return TypedResults.Problem(
                title: "Billing validation failed",
                detail: ex.ResponseBody,
                statusCode: StatusCodes.Status422UnprocessableEntity);
        }
        catch (MaxioApiException ex)
        {
            services.Logger.LogError(ex, "Maxio rejected createUsage");
            return TypedResults.Problem(
                title: "Billing provider error",
                detail: ex.Message,
                statusCode: StatusCodes.Status502BadGateway);
        }
    }

    [ProducesResponseType<UsageSummaryDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway, "application/problem+json")]
    public static async Task<Results<Ok<UsageSummaryDto>, UnauthorizedHttpResult, NotFound<ProblemDetails>, ProblemHttpResult>> GetUsageSummary(
        [AsParameters] SubscriptionsServices services,
        int subscriptionId,
        CancellationToken cancellationToken)
    {
        var userId = services.Identity.GetUserIdentity();
        if (string.IsNullOrWhiteSpace(userId))
        {
            return TypedResults.Unauthorized();
        }

        MaxioComponent component;
        try
        {
            component = await services.MeteredValidator.EnsureMeteredAsync(cancellationToken);
        }
        catch (MeteredComponentMisconfigurationException ex)
        {
            services.Logger.LogError(ex, "Metered component validation failed");
            return TypedResults.Problem(
                title: "Metered component is misconfigured",
                detail: ex.Message,
                statusCode: StatusCodes.Status500InternalServerError);
        }
        catch (MaxioApiException ex)
        {
            services.Logger.LogError(ex, "Maxio component lookup failed during validation");
            return TypedResults.Problem(
                title: "Billing provider error",
                detail: ex.Message,
                statusCode: StatusCodes.Status502BadGateway);
        }

        try
        {
            var subscription = await services.Maxio.ReadSubscriptionAsync(subscriptionId, cancellationToken);
            if (subscription is null || !string.Equals(subscription.Customer?.Reference, userId, StringComparison.Ordinal))
            {
                return TypedResults.NotFound(new ProblemDetails
                {
                    Title = "Subscription not found",
                    Detail = $"No subscription with id {subscriptionId} belongs to the authenticated user.",
                });
            }

            var subComponent = await services.Maxio.ReadSubscriptionComponentAsync(subscriptionId, component.Id, cancellationToken);
            var balance = subComponent?.UnitBalance ?? 0;
            var unitPriceUsd = decimal.TryParse(component.UnitPrice, NumberStyles.Number, CultureInfo.InvariantCulture, out var price) ? price : 0m;

            return TypedResults.Ok(new UsageSummaryDto(
                SubscriptionId: subscriptionId,
                ComponentId: component.Id,
                ComponentHandle: component.Handle ?? string.Empty,
                ComponentName: component.Name,
                Kind: component.Kind,
                PeriodToDateUnitBalance: balance,
                PeriodToDateChargeUsd: balance * unitPriceUsd,
                UnitPriceUsd: unitPriceUsd));
        }
        catch (MaxioApiException ex)
        {
            services.Logger.LogError(ex, "Maxio read failed during GetUsageSummary");
            return TypedResults.Problem(
                title: "Billing provider error",
                detail: ex.Message,
                statusCode: StatusCodes.Status502BadGateway);
        }
    }

    [ProducesResponseType<PlanChangePreviewDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway, "application/problem+json")]
    public static async Task<Results<Ok<PlanChangePreviewDto>, BadRequest<ProblemDetails>, UnauthorizedHttpResult, NotFound<ProblemDetails>, ProblemHttpResult>> PreviewPlanChange(
        [AsParameters] SubscriptionsServices services,
        int subscriptionId,
        [FromBody] PlanChangePreviewRequest request,
        CancellationToken cancellationToken)
    {
        if (!request.IsValid(out var validationError))
        {
            return TypedResults.BadRequest(new ProblemDetails { Title = "Invalid request", Detail = validationError });
        }

        var userId = services.Identity.GetUserIdentity();
        if (string.IsNullOrWhiteSpace(userId))
        {
            return TypedResults.Unauthorized();
        }

        var ownership = await ResolveOwnedSubscriptionAsync(services, subscriptionId, userId, cancellationToken);
        if (ownership is not MaxioSubscription subscription)
        {
            return TypedResults.NotFound(NotFoundProblem(subscriptionId));
        }

        try
        {
            var preview = await services.Maxio.PreviewMigrationAsync(subscriptionId, new MaxioMigrationBody
            {
                ProductId = request.TargetProductId,
                ProductHandle = request.TargetProductHandle,
                PreservePeriod = true,
            }, cancellationToken);

            return TypedResults.Ok(BuildPreviewDto(subscription, request.TargetProductHandle, request.TargetProductId, preview));
        }
        catch (MaxioApiException ex) when (ex.StatusCode == HttpStatusCode.UnprocessableEntity)
        {
            services.Logger.LogWarning(ex, "Maxio rejected previewMigration");
            return TypedResults.Problem(
                title: "Billing validation failed",
                detail: ex.ResponseBody,
                statusCode: StatusCodes.Status422UnprocessableEntity);
        }
        catch (MaxioApiException ex)
        {
            services.Logger.LogError(ex, "Maxio previewMigration failed");
            return TypedResults.Problem(
                title: "Billing provider error",
                detail: ex.Message,
                statusCode: StatusCodes.Status502BadGateway);
        }
    }

    [ProducesResponseType<SubscriptionDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway, "application/problem+json")]
    public static async Task<Results<Ok<SubscriptionDto>, BadRequest<ProblemDetails>, UnauthorizedHttpResult, NotFound<ProblemDetails>, Conflict<ProblemDetails>, ProblemHttpResult>> CommitPlanChange(
        [AsParameters] SubscriptionsServices services,
        int subscriptionId,
        [FromBody] PlanChangeCommitRequest request,
        CancellationToken cancellationToken)
    {
        if (!request.IsValid(out var validationError))
        {
            return TypedResults.BadRequest(new ProblemDetails { Title = "Invalid request", Detail = validationError });
        }

        var userId = services.Identity.GetUserIdentity();
        if (string.IsNullOrWhiteSpace(userId))
        {
            return TypedResults.Unauthorized();
        }

        var ownership = await ResolveOwnedSubscriptionAsync(services, subscriptionId, userId, cancellationToken);
        if (ownership is null)
        {
            return TypedResults.NotFound(NotFoundProblem(subscriptionId));
        }

        try
        {
            MaxioSubscription updated;
            if (request.Timing == PlanChangeTiming.Immediate)
            {
                // AC-07b: if the caller passed the previewed proration, re-run
                // preview now and reject if it disagrees (period boundary likely crossed).
                if (request.ExpectedProratedChargeInCents is long expected)
                {
                    var freshPreview = await services.Maxio.PreviewMigrationAsync(subscriptionId, new MaxioMigrationBody
                    {
                        ProductId = request.TargetProductId,
                        ProductHandle = request.TargetProductHandle,
                        PreservePeriod = true,
                    }, cancellationToken);

                    if (freshPreview.ProratedAdjustmentInCents != expected)
                    {
                        return TypedResults.Conflict(new ProblemDetails
                        {
                            Title = "Stale preview",
                            Detail = $"Previewed prorated charge was {expected} cents, current preview is {freshPreview.ProratedAdjustmentInCents} cents. Re-preview before committing.",
                        });
                    }
                }

                updated = await services.Maxio.MigrateSubscriptionAsync(subscriptionId, new MaxioMigrationBody
                {
                    ProductId = request.TargetProductId,
                    ProductHandle = request.TargetProductHandle,
                    PreservePeriod = true,
                }, cancellationToken);
            }
            else
            {
                // AtRenewal — schedule a delayed product change. Maxio applies
                // at next billing date with no proration.
                updated = await services.Maxio.UpdateSubscriptionAsync(subscriptionId, new MaxioUpdateSubscriptionBody
                {
                    ProductId = request.TargetProductId,
                    ProductHandle = request.TargetProductHandle,
                    ProductChangeDelayed = true,
                }, cancellationToken);
            }

            services.Logger.LogInformation(
                "Plan change committed: subscription={SubscriptionId} timing={Timing} newProduct={Product} state={State}",
                subscriptionId, request.Timing, updated.Product?.Handle, updated.State);

            return TypedResults.Ok(ToDto(updated));
        }
        catch (MaxioApiException ex) when (ex.StatusCode == HttpStatusCode.UnprocessableEntity)
        {
            services.Logger.LogWarning(ex, "Maxio rejected plan change with 422");
            return TypedResults.Problem(
                title: "Billing validation failed",
                detail: ex.ResponseBody,
                statusCode: StatusCodes.Status422UnprocessableEntity);
        }
        catch (MaxioApiException ex)
        {
            services.Logger.LogError(ex, "Maxio plan change failed");
            return TypedResults.Problem(
                title: "Billing provider error",
                detail: ex.Message,
                statusCode: StatusCodes.Status502BadGateway);
        }
    }

    [ProducesResponseType<LifecycleTransitionDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway, "application/problem+json")]
    public static async Task<Results<Ok<LifecycleTransitionDto>, BadRequest<ProblemDetails>, UnauthorizedHttpResult, NotFound<ProblemDetails>, ProblemHttpResult>> ApplyLifecycle(
        [AsParameters] SubscriptionsServices services,
        int subscriptionId,
        [FromBody] LifecycleRequest request,
        CancellationToken cancellationToken)
    {
        if (!request.IsValid(out var validationError))
        {
            return TypedResults.BadRequest(new ProblemDetails { Title = "Invalid request", Detail = validationError });
        }

        var userId = services.Identity.GetUserIdentity();
        if (string.IsNullOrWhiteSpace(userId))
        {
            return TypedResults.Unauthorized();
        }

        var ownership = await ResolveOwnedSubscriptionAsync(services, subscriptionId, userId, cancellationToken);
        if (ownership is not MaxioSubscription before)
        {
            return TypedResults.NotFound(NotFoundProblem(subscriptionId));
        }

        try
        {
            MaxioSubscription after;
            switch (request.Action)
            {
                case LifecycleAction.Pause:
                    after = await services.Maxio.PauseSubscriptionAsync(subscriptionId, body: null, cancellationToken);
                    break;
                case LifecycleAction.Resume:
                    after = await services.Maxio.ResumeSubscriptionAsync(subscriptionId, cancellationToken);
                    break;
                case LifecycleAction.Reactivate:
                    after = await services.Maxio.ReactivateSubscriptionAsync(subscriptionId, cancellationToken);
                    break;
                case LifecycleAction.Cancel when request.CancelTiming == Model.CancelTiming.EndOfPeriod:
                    after = await services.Maxio.InitiateDelayedCancellationAsync(subscriptionId,
                        new MaxioCancellationBody { CancellationMessage = request.Message },
                        cancellationToken);
                    break;
                case LifecycleAction.Cancel:
                    after = await services.Maxio.CancelSubscriptionAsync(subscriptionId,
                        new MaxioCancellationBody { CancellationMessage = request.Message },
                        cancellationToken);
                    break;
                default:
                    return TypedResults.BadRequest(new ProblemDetails
                    {
                        Title = "Invalid request",
                        Detail = $"Unsupported lifecycle action: {request.Action}",
                    });
            }

            services.Logger.LogInformation(
                "Lifecycle action applied: subscription={SubscriptionId} action={Action} timing={Timing} before={Before} after={After}",
                subscriptionId, request.Action, request.CancelTiming, before.State, after.State);

            return TypedResults.Ok(new LifecycleTransitionDto(
                SubscriptionId: subscriptionId,
                PreviousState: before.State,
                NewState: after.State,
                CancelAtEndOfPeriod: after.CancelAtEndOfPeriod ?? false,
                CanceledAt: after.CanceledAt,
                DelayedCancelAt: after.DelayedCancelAt,
                CurrentPeriodEndsAt: after.CurrentPeriodEndsAt));
        }
        catch (MaxioApiException ex) when (ex.StatusCode == HttpStatusCode.UnprocessableEntity)
        {
            services.Logger.LogWarning(ex, "Maxio rejected lifecycle action with 422 — likely an illegal transition");
            return TypedResults.Problem(
                title: "Illegal state transition",
                detail: ex.ResponseBody,
                statusCode: StatusCodes.Status422UnprocessableEntity);
        }
        catch (MaxioApiException ex)
        {
            services.Logger.LogError(ex, "Maxio lifecycle call failed");
            return TypedResults.Problem(
                title: "Billing provider error",
                detail: ex.Message,
                statusCode: StatusCodes.Status502BadGateway);
        }
    }

    private static async Task<MaxioSubscription?> ResolveOwnedSubscriptionAsync(
        SubscriptionsServices services,
        int subscriptionId,
        string userId,
        CancellationToken ct)
    {
        var subscription = await services.Maxio.ReadSubscriptionAsync(subscriptionId, ct);
        if (subscription is null || !string.Equals(subscription.Customer?.Reference, userId, StringComparison.Ordinal))
        {
            return null;
        }
        return subscription;
    }

    private static ProblemDetails NotFoundProblem(int subscriptionId) => new()
    {
        Title = "Subscription not found",
        Detail = $"No subscription with id {subscriptionId} belongs to the authenticated user.",
    };

    private static PlanChangePreviewDto BuildPreviewDto(
        MaxioSubscription current,
        string? targetHandle,
        int? targetId,
        MaxioMigrationPreview preview) => new(
            SubscriptionId: current.Id,
            FromProductId: current.Product?.Id ?? 0,
            FromProductHandle: current.Product?.Handle ?? string.Empty,
            ToProductId: targetId,
            ToProductHandle: targetHandle,
            ProratedAdjustmentInCents: preview.ProratedAdjustmentInCents,
            ChargeInCents: preview.ChargeInCents,
            PaymentDueInCents: preview.PaymentDueInCents,
            CreditAppliedInCents: preview.CreditAppliedInCents,
            ProratedAdjustmentUsd: preview.ProratedAdjustmentInCents / 100m,
            PaymentDueUsd: preview.PaymentDueInCents / 100m,
            CurrentPeriodEndsAt: current.CurrentPeriodEndsAt);

    private static SubscriptionDto ToDto(MaxioSubscription s) => new(
        Id: s.Id,
        State: s.State,
        ProductId: s.Product?.Id ?? 0,
        ProductHandle: s.Product?.Handle ?? string.Empty,
        ProductName: s.Product?.Name ?? string.Empty,
        PriceUsd: s.ProductPriceInCents / 100m,
        IntervalUnit: s.Product?.IntervalUnit ?? "month",
        Interval: s.Product?.Interval ?? 1,
        ActivatedAt: s.ActivatedAt,
        CurrentPeriodEndsAt: s.CurrentPeriodEndsAt,
        NextAssessmentAt: s.NextAssessmentAt,
        CancelAtEndOfPeriod: s.CancelAtEndOfPeriod ?? false,
        CanceledAt: s.CanceledAt);

    private static (string FirstName, string LastName) SplitName(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
        {
            return ("eShop", "Customer");
        }

        var parts = fullName.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        return parts.Length switch
        {
            0 => ("eShop", "Customer"),
            1 => (parts[0], "Customer"),
            _ => (parts[0], parts[1]),
        };
    }
}
