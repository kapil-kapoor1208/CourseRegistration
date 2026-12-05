// Composition root of the Course Registration API (DESIGN.md §3).
// Onion wiring: Api → Service → Core ← Infrastructure. Infrastructure is referenced here only to register it.

using System.Text.Json.Serialization;
using CourseRegistration.Api.Authentication;
using CourseRegistration.Api.Authorization;
using CourseRegistration.Api.ErrorHandling;
using CourseRegistration.Api.OpenApi;
using CourseRegistration.Api.Seeding;
using CourseRegistration.Infrastructure.DependencyInjection;
using CourseRegistration.Service.DependencyInjection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

var builder = WebApplication.CreateBuilder(args);
var isLocalEnvironment = AuthenticationSetup.UsesDevTokens(builder.Environment);

// --- MVC, JSON and the error model -------------------------------------------------------------
builder.Services
    .AddControllers(options =>
    {
        // Validation error keys use the JSON (camelCase) property names, matching the contract.
        options.ModelMetadataDetailsProviders.Add(new SystemTextJsonValidationMetadataProvider());

        // A malformed body is reported once, as the JSON error, rather than also as "request is required".
        // An empty body is still rejected by the input formatter.
        options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
    })
    .AddJsonOptions(options =>
    {
        // Unknown properties are rejected, as the contract's additionalProperties: false requires (§13).
        options.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    })
    .ConfigureApiBehaviorOptions(options =>
    {
        // Model-binding and validation failures (including malformed route ids) → 400 VALIDATION_FAILED.
        options.InvalidModelStateResponseFactory = context =>
            ProblemFactory.ToActionResult(ProblemFactory.FromModelState(context.ModelState, context.HttpContext));
    });

// Problem details written outside MVC (authentication, 404 for unknown routes, 500) use the same JSON settings.
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<UnhandledExceptionHandler>();

// --- Security ---------------------------------------------------------------------------------
builder.Services.AddCourseRegistrationAuthentication(builder.Configuration, builder.Environment);
builder.Services.AddCourseRegistrationAuthorization();

// --- Application layers -----------------------------------------------------------------------
builder.Services.AddServices();
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment);

// --- OpenAPI ----------------------------------------------------------------------------------
// On in Development and Testing, off elsewhere; "Swagger:Enabled" overrides either way.
var swaggerEnabled = builder.Configuration.GetValue("Swagger:Enabled", isLocalEnvironment);
if (swaggerEnabled)
{
    builder.Services.AddCourseRegistrationSwagger();
}

var app = builder.Build();

// --- HTTP pipeline ----------------------------------------------------------------------------
app.UseExceptionHandler();
app.UseStatusCodePages();

if (!isLocalEnvironment)
{
    // Production: HTTPS only (DESIGN.md §8.3).
    app.UseHsts();
    app.UseHttpsRedirection();
}

if (swaggerEnabled)
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint($"/swagger/{SwaggerSetup.DocumentName}/swagger.json", "Course Registration API v1");
        options.DocumentTitle = "Course Registration API";
    });
}

app.UseAuthentication();
app.UseAuthorization();

// Every controller endpoint requires authentication (fallback policy). Swagger is served by middleware
// above, not by endpoints, so the contract can be read before choosing a token.
app.MapControllers();

if (app.Environment.IsDevelopment())
{
    await DevelopmentDataSeeder.SeedAsync(app.Services).ConfigureAwait(false);
}

await app.RunAsync().ConfigureAwait(false);

/// <summary>Entry point. Declared partial and public so integration tests can host the API in memory.</summary>
public partial class Program
{
    /// <summary>Not instantiable: the class only anchors the top-level statements for <c>WebApplicationFactory</c>.</summary>
    protected Program()
    {
    }
}
