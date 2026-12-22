using JasperFx.CodeGeneration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Moq;
using ShuffleSeries.Shared.Core.Web.Messaging;
using Wolverine;

namespace ShuffleSeries.Shared.Core.Tests.Web.Messaging;

public class WolverineCodegenExtensionsTests
{
    [Theory]
    [InlineData("Production", null, TypeLoadMode.Static)]
    [InlineData("Development", "true", TypeLoadMode.Static)]
    [InlineData("Development", null, TypeLoadMode.Dynamic)]
    [InlineData("Testing", null, TypeLoadMode.Dynamic)]
    public void UseSharedPreGeneratedCode_ShouldBeStatic_OnlyInProductionOrInsideTheContainerImage(
        string environment, string? runningInContainer, TypeLoadMode expected)
    {
        var hostEnvironment = new Mock<IHostEnvironment>();
        hostEnvironment.SetupGet(e => e.EnvironmentName).Returns(environment);
        var context = new HostBuilderContext(new Dictionary<object, object>())
        {
            HostingEnvironment = hostEnvironment.Object,
            Configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["DOTNET_RUNNING_IN_CONTAINER"] = runningInContainer
                })
                .Build()
        };
        var opts = new WolverineOptions();

        opts.UseSharedPreGeneratedCode(context);

        opts.CodeGeneration.TypeLoadMode.Should().Be(expected);
    }
}
