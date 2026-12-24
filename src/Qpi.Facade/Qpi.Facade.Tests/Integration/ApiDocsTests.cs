using System.Text.Json.Nodes;
using Qpi.Tests.Common;

namespace Qpi.Facade.Tests.Integration;

/// <summary>
/// The API docs (<c>/openapi/v1.json</c>, shown at <c>/docs</c>) must describe every endpoint, response and DTO property.
/// Descriptions come from XML comments, so an undocumented addition fails here.
/// </summary>
public sealed class ApiDocsTests(PostgresFixture postgres)
{
    private static readonly string[] Methods = ["get", "put", "post", "delete", "patch"];

    [Fact]
    public async Task Every_operation_has_a_summary_and_every_response_a_description()
    {
        var document = await GetDocumentAsync();
        var missing = new List<string>();

        foreach (var (path, item) in document["paths"]!.AsObject())
        foreach (var method in Methods)
        {
            if (item![method] is not JsonObject operation)
                continue;

            var name = $"{method.ToUpperInvariant()} {path}";
            if (string.IsNullOrWhiteSpace(operation["summary"]?.GetValue<string>()))
                missing.Add($"{name}: summary");

            foreach (var (code, response) in operation["responses"]!.AsObject())
            {
                if (string.IsNullOrWhiteSpace(response!["description"]?.GetValue<string>()))
                    missing.Add($"{name} {code}: description");
            }

            foreach (var parameter in operation["parameters"]?.AsArray() ?? [])
            {
                if (string.IsNullOrWhiteSpace(parameter!["description"]?.GetValue<string>()))
                    missing.Add($"{name} parameter {parameter["name"]}: description");
            }
        }

        missing.ShouldBeEmpty();
    }

    [Fact]
    public async Task Every_dto_and_property_has_a_description()
    {
        var document = await GetDocumentAsync();
        var missing = new List<string>();

        foreach (var (name, schema) in document["components"]!["schemas"]!.AsObject())
        {
            // ASP.NET Core's own problem types are documented by the RFC, not by us.
            if (name.Contains("ProblemDetails", StringComparison.Ordinal))
                continue;

            if (schema!["properties"] is not JsonObject properties)
                continue;

            if (string.IsNullOrWhiteSpace(schema["description"]?.GetValue<string>()))
                missing.Add($"{name}: description");

            foreach (var (property, definition) in properties)
            {
                if (string.IsNullOrWhiteSpace(definition!["description"]?.GetValue<string>()))
                    missing.Add($"{name}.{property}: description");
            }
        }

        missing.ShouldBeEmpty();
    }

    [Fact]
    public async Task Docs_ui_is_served_without_a_token()
    {
        await using var api = new QpiApiFactory(postgres);

        var response = await api.CreateAnonymousClient().GetAsync("/docs", TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.ShouldBeTrue();
    }

    private async Task<JsonObject> GetDocumentAsync()
    {
        await using var api = new QpiApiFactory(postgres);
        var json = await api.CreateAnonymousClient().GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken);
        return JsonNode.Parse(json)!.AsObject();
    }
}
