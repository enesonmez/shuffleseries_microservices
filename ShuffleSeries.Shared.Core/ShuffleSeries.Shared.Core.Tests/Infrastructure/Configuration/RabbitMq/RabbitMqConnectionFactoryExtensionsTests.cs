using Microsoft.Extensions.Configuration;
using RabbitMQ.Client;
using ShuffleSeries.Shared.Core.Infrastructure.Configuration.RabbitMq;

namespace ShuffleSeries.Shared.Core.Tests.Infrastructure.Configuration.RabbitMq;

public class RabbitMqConnectionFactoryExtensionsTests
{
    private static IConfiguration Build(params (string Key, string? Value)[] values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values.ToDictionary(v => v.Key, v => v.Value))
            .Build();

    [Fact]
    public void ConfigureFrom_ShouldApplyAllSettings_IncludingVirtualHostAndSpecialCharacterPassword()
    {
        var configuration = Build(
            ("MessageBroker:Host", "broker"),
            ("MessageBroker:Port", "5673"),
            ("MessageBroker:Username", "svc"),
            ("MessageBroker:Password", "p@ss:w/rd"),
            ("MessageBroker:VirtualHost", "shuffle"));
        var factory = new ConnectionFactory();

        factory.ConfigureFrom(configuration);

        factory.HostName.Should().Be("broker");
        factory.Port.Should().Be(5673);
        factory.UserName.Should().Be("svc");
        factory.Password.Should().Be("p@ss:w/rd");
        factory.VirtualHost.Should().Be("shuffle");
    }

    [Theory]
    [InlineData("MessageBroker:Username")]
    [InlineData("MessageBroker:Password")]
    public void ConfigureFrom_WhenCredentialMissing_ShouldThrowInsteadOfFallingBackToDefaults(string missingKey)
    {
        var configuration = Build(
            ("MessageBroker:Username", missingKey == "MessageBroker:Username" ? null : "svc"),
            ("MessageBroker:Password", missingKey == "MessageBroker:Password" ? "" : "secret"));

        var act = () => new ConnectionFactory().ConfigureFrom(configuration);

        act.Should().Throw<InvalidOperationException>().WithMessage($"*{missingKey}*");
    }
}
