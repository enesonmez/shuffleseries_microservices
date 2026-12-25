using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using ShuffleSeries.ShuffleEngine.IntegrationTests.Infrastructure;

namespace ShuffleSeries.ShuffleEngine.IntegrationTests.Endpoints;

public class OpenApiSchemaTests(ShuffleEngineApiFactory factory) : ShuffleEngineIntegrationTestBase(factory)
{
    [Fact]
    public async Task Country_ShouldBeRequiredInTheSchema_BecauseClientsGenerateTheirTypesFromIt()
    {
        using var scope = Factory.Services.CreateScope();
        var document = await scope.ServiceProvider.GetRequiredKeyedService<IOpenApiDocumentProvider>("v1").GetOpenApiDocumentAsync();

        var countries = document.Paths
            .SelectMany(path => path.Value.Operations!, (path, operation) => (Name: $"{operation.Key} {path.Key}", operation.Value.Parameters))
            .SelectMany(o => o.Parameters ?? [], (o, parameter) => (o.Name, Parameter: parameter))
            .Where(x => string.Equals(x.Parameter.Name, "country", StringComparison.OrdinalIgnoreCase))
            .ToList();

        countries.Should().HaveCount(6);
        countries.Where(x => !x.Parameter.Required).Select(x => x.Name).Should().BeEmpty();
    }
}
