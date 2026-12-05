using System.Net;
using System.Text.Json;
using CourseRegistration.Tests.Support;
using YamlDotNet.RepresentationModel;

namespace CourseRegistration.Tests.Api;

/// <summary>
/// API-10, API-11: the runtime OpenAPI document must agree with <c>Docs/Design/openapi.yaml</c> (the source of
/// truth) on paths, methods, operation ids, response codes, access levels and the security scheme.
/// </summary>
public sealed class OpenApiContractTests
{
    [Fact]
    public async Task API_10_Runtime_document_matches_the_contract()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient(token: null);
        using var runtime = JsonDocument.Parse(await (await client.GetAsync("/swagger/v1/swagger.json")).Content.ReadAsStringAsync());

        var expected = ReadContract();
        var actual = ReadRuntime(runtime.RootElement);

        Assert.Equal(16, expected.Count);
        Assert.Equal(expected.OrderBy(x => x, StringComparer.Ordinal), actual.OrderBy(x => x, StringComparer.Ordinal));

        var scheme = runtime.RootElement.GetProperty("components").GetProperty("securitySchemes").GetProperty("bearerAuth");
        Assert.Equal("http", scheme.GetProperty("type").GetString());
        Assert.Equal("bearer", scheme.GetProperty("scheme").GetString());
    }

    [Fact]
    public async Task API_11_Swagger_UI_is_served_in_Development_and_Testing_only()
    {
        await using var testing = new ApiFactory();
        using var testingClient = testing.CreateClient(token: null);
        Assert.Equal(HttpStatusCode.OK, (await testingClient.GetAsync("/swagger/index.html")).StatusCode);

        // In Production nothing is served at the Swagger paths. Anonymous callers get 401 for every unmatched
        // path (the fallback policy), so they cannot even probe which paths exist; signed-in callers get 404.
        await using var production = ProductionHost.Create();
        using var anonymous = production.CreateClient(token: null);
        using var signedIn = production.CreateClient(ProductionHost.CreateToken("registrar@example.test", ["Admin"]));
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/swagger/index.html")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await signedIn.GetAsync("/swagger/index.html")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await signedIn.GetAsync("/swagger/v1/swagger.json")).StatusCode);
    }

    /// <summary>One line per operation: "METHOD path operationId access codes".</summary>
    private static List<string> ReadContract()
    {
        var yaml = new YamlStream();
        using (var reader = new StreamReader(FindContract()))
        {
            yaml.Load(reader);
        }

        var paths = (YamlMappingNode)((YamlMappingNode)yaml.Documents[0].RootNode)["paths"];
        var operations = new List<string>();
        foreach (var (pathNode, pathItem) in paths.Children)
        {
            foreach (var (methodNode, operationNode) in ((YamlMappingNode)pathItem).Children)
            {
                var method = ((YamlScalarNode)methodNode).Value!;
                if (method == "parameters")
                {
                    continue;
                }

                var operation = (YamlMappingNode)operationNode;
                var codes = ((YamlMappingNode)operation["responses"]).Children.Keys.Select(k => ((YamlScalarNode)k).Value!);
                operations.Add(Line(method, ((YamlScalarNode)pathNode).Value!, ((YamlScalarNode)operation["operationId"]).Value!, ((YamlScalarNode)operation["x-access"]).Value!, codes));
            }
        }

        return operations;
    }

    private static List<string> ReadRuntime(JsonElement document)
    {
        var operations = new List<string>();
        foreach (var path in document.GetProperty("paths").EnumerateObject())
        {
            foreach (var operation in path.Value.EnumerateObject())
            {
                var codes = operation.Value.GetProperty("responses").EnumerateObject().Select(r => r.Name);
                operations.Add(Line(
                    operation.Name,
                    path.Name,
                    operation.Value.GetProperty("operationId").GetString()!,
                    operation.Value.GetProperty("x-access").GetString()!,
                    codes));
            }
        }

        return operations;
    }

    private static string Line(string method, string path, string operationId, string access, IEnumerable<string> codes) =>
        $"{method.ToUpperInvariant()} {path} {operationId} {access} [{string.Join(",", codes.Order(StringComparer.Ordinal))}]";

    private static string FindContract()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "Docs", "Design", "openapi.yaml");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException("Docs/Design/openapi.yaml was not found above the test output folder.");
    }
}
