using System.Net;
using ShuffleSeries.Economy.IntegrationTests.Infrastructure;

namespace ShuffleSeries.Economy.IntegrationTests.Endpoints;

public class HealthCheckEndpointsTests(EconomyApiFactory factory) : EconomyIntegrationTestBase(factory)
{
    [Fact]
    public async Task Get_HealthLive_ShouldReturnOk()
    {
        var response = await CreateClient(token: null).GetAsync("/health/live");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
