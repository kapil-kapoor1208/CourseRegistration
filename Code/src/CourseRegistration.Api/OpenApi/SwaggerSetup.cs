using System.Reflection;
using System.Text.Json.Nodes;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace CourseRegistration.Api.OpenApi;

/// <summary>
/// Configures the runtime OpenAPI document and Swagger UI (US-0.4). <c>Docs/Design/openapi.yaml</c> is the
/// source of truth; the runtime document is generated from the controllers and their XML comments, and a
/// test checks that the two agree on paths, operations and status codes.
/// </summary>
public static class SwaggerSetup
{
    /// <summary>The name of the bearer security scheme, as in openapi.yaml.</summary>
    public const string SecuritySchemeName = "bearerAuth";

    /// <summary>The document name; the document is served at <c>/swagger/v1/swagger.json</c>.</summary>
    public const string DocumentName = "v1";

    /// <summary>Adds the OpenAPI generator.</summary>
    public static IServiceCollection AddCourseRegistrationSwagger(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc(DocumentName, new OpenApiInfo
            {
                Title = "Course Registration API",
                Version = "1.1.0",
                Description =
                    "Enrollment, drop, and FIFO waitlist promotion for course offerings, with a minimal course catalog " +
                    "and learner registry.\n\n" +
                    "**Authentication:** every endpoint requires `Authorization: Bearer <token>`. In Development use a " +
                    "static token (click **Authorize**): `dev-admin-token` (Admin), or `dev-learner-a-token`, `dev-learner-b-token`, " +
                    "`dev-learner-c-token` or `dev-learner-d-token` (Learner; seeded learners 1 to 4).\n\n" +
                    "All errors are `application/problem+json` (RFC 9457) with a machine-readable `code`. " +
                    "Check order: 401 → 403 (role) → 400 → 403 (ownership) → 404 → 409/422.",
            });

            options.AddSecurityDefinition(SecuritySchemeName, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                Description =
                    "Development: an opaque static token from appsettings.Development.json: `dev-admin-token` (Admin), or " +
                    "`dev-learner-a-token` to `dev-learner-d-token` (Learner). Production: a JWT access token from the organization's " +
                    "OpenID Connect provider with `email` and `roles` claims.",
            });
            options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(SecuritySchemeName, document)] = [],
            });

            // Operation ids match openapi.yaml: the action name in camelCase, for example "listCourses".
            options.CustomOperationIds(api =>
                api.ActionDescriptor.RouteValues.TryGetValue("action", out var action) && !string.IsNullOrEmpty(action)
                    ? char.ToLowerInvariant(action[0]) + action[1..]
                    : null);

            options.OperationFilter<AccessLevelOperationFilter>();
            options.SupportNonNullableReferenceTypes();

            var xmlFile = Path.Combine(AppContext.BaseDirectory, $"{Assembly.GetExecutingAssembly().GetName().Name}.xml");
            if (File.Exists(xmlFile))
            {
                options.IncludeXmlComments(xmlFile, includeControllerXmlComments: true);
            }
        });
        return services;
    }

    /// <summary>Adds the <c>x-access</c> extension from <see cref="AccessAttribute"/>.</summary>
    private sealed class AccessLevelOperationFilter : IOperationFilter
    {
        public void Apply(OpenApiOperation operation, OperationFilterContext context)
        {
            var access = context.MethodInfo.GetCustomAttribute<AccessAttribute>();
            if (access is null)
            {
                return;
            }

            operation.Extensions ??= new Dictionary<string, IOpenApiExtension>();
            operation.Extensions["x-access"] = new JsonNodeExtension(JsonValue.Create(access.Level));
        }
    }
}
