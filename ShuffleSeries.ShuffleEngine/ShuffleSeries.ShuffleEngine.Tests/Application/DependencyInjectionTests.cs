using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using ShuffleSeries.ShuffleEngine.Application;
using ShuffleSeries.ShuffleEngine.Application.Common.Services;

namespace ShuffleSeries.ShuffleEngine.Tests.Application;

public class DependencyInjectionTests
{
    [Fact]
    public void AddApplication_ShouldRegisterValidatorsAndApplicationServices()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddApplication();

        services.Any(s => typeof(IValidator).IsAssignableFrom(s.ServiceType)).Should().BeTrue();
        services.Any(s => s.ServiceType == typeof(ShuffleCardDealer)).Should().BeTrue();
    }
}
