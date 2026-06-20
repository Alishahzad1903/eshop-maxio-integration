using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using eShop.Subscriptions.API.Services;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace eShop.Subscriptions.API.Extensions;

internal static class Extensions
{
    public static void AddApplicationServices(this IHostApplicationBuilder builder)
    {
        // Build-time OpenAPI generation runs Program.cs without the full configuration
        // (no secrets, no Identity). Mirror Catalog.API: skip everything that would
        // require live config in that mode.
        var optionsBuilder = builder.Services
            .AddOptions<MaxioOptions>()
            .BindConfiguration("Maxio");

        if (builder.Environment.IsBuild())
        {
            return;
        }

        optionsBuilder
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // Identity / JWT auth. Only wire it when Identity:Url is configured —
        // AppHost injects this at runtime; standalone smoke tests of anonymous
        // endpoints (plan.md bottleneck #7) skip auth so the middleware doesn't
        // try to validate against a missing authority.
        if (!string.IsNullOrWhiteSpace(builder.Configuration["Identity:Url"]))
        {
            builder.AddDefaultAuthentication();
        }
        else if (builder.Environment.IsDevelopment())
        {
            // Standalone dev mode (no Identity server). Accept a synthetic `sub`
            // via the X-Dev-Sub header so authenticated endpoints can be smoke
            // tested without standing up the full AppHost. Never registered in
            // non-development environments.
            builder.Services.AddAuthentication(DevAuthHandler.SchemeName)
                .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, DevAuthHandler>(
                    DevAuthHandler.SchemeName, _ => { });
            builder.Services.AddAuthorization();
        }

        builder.Services.AddHttpContextAccessor();
        builder.Services.AddTransient<IIdentityService, IdentityService>();
        builder.Services.AddSingleton<IMeteredComponentValidator, MeteredComponentValidator>();
        builder.Services.AddSingleton<IUsageIdempotencyStore, UsageIdempotencyStore>();

        // Accept JSON enums as strings (e.g. "Immediate") to keep the public
        // API ergonomic and self-describing rather than forcing integer indices.
        builder.Services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        });

        builder.Services.TryAddTransient<MaxioAuthHandler>();

        // Typed HttpClient for Maxio. BaseAddress is resolved per-request from
        // MaxioOptions so configuration is the single source of truth.
        builder.Services.AddHttpClient<IMaxioClient, MaxioClient>((sp, http) =>
        {
            var options = sp.GetRequiredService<IOptions<MaxioOptions>>().Value;
            http.BaseAddress = options.GetBaseAddress();
            http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            http.DefaultRequestHeaders.UserAgent.ParseAdd("eShopSubscribe/1.0");
        })
        .AddHttpMessageHandler<MaxioAuthHandler>();
    }
}

internal sealed class MaxioAuthHandler(IOptions<MaxioOptions> options) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var apiKey = options.Value.ApiKey;
        var credentials = Convert.ToBase64String(Encoding.ASCII.GetBytes($"{apiKey}:x"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);
        return base.SendAsync(request, cancellationToken);
    }
}
