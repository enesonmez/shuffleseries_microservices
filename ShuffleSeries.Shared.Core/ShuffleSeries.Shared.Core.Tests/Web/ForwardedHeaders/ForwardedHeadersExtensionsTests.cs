using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ShuffleSeries.Shared.Core.Web.ForwardedHeaders;

namespace ShuffleSeries.Shared.Core.Tests.Web.ForwardedHeaders;

public class ForwardedHeadersExtensionsTests
{
    [Fact]
    public void AddSharedForwardedHeaders_ShouldConfigureDefaults_AndKnownIPNetworks()
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().Build();

        // Act
        services.AddSharedForwardedHeaders(configuration);
        using var sp = services.BuildServiceProvider();
        var options = sp.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;

        // Assert
        options.ForwardLimit.Should().Be(1);
        options.ForwardedHeaders.Should().HaveFlag(Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor);
        options.ForwardedHeaders.Should().HaveFlag(Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto);
        options.KnownIPNetworks.Should().HaveCount(2, "only IPv4/IPv6 loopback is trusted by default");
        options.KnownIPNetworks.Should().NotContain(n => n.Contains(IPAddress.Parse("10.1.2.3")) || n.Contains(IPAddress.Parse("172.18.0.5")) || n.Contains(IPAddress.Parse("192.168.1.20")));
    }

    [Fact]
    public void AddSharedForwardedHeaders_ShouldTrustOnlyConfiguredNetworks_WhenKnownNetworksSet()
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ForwardedHeaders:KnownNetworks"] = "172.18.0.0/16, not-a-cidr"
            })
            .Build();

        // Act
        services.AddSharedForwardedHeaders(configuration);
        using var sp = services.BuildServiceProvider();
        var options = sp.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;

        // Assert
        options.KnownIPNetworks.Should().Contain(n => n.Contains(IPAddress.Parse("172.18.0.5")));
        options.KnownIPNetworks.Should().NotContain(n => n.Contains(IPAddress.Parse("10.1.2.3")));
        options.KnownIPNetworks.Should().HaveCount(3);
    }

    [Fact]
    public void AddSharedForwardedHeaders_ShouldBindKnownProxies_WhenConfiguredAsArray()
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ForwardedHeaders:KnownProxies:0"] = "192.0.2.1",
                ["ForwardedHeaders:KnownProxies:1"] = "192.0.2.2"
            })
            .Build();

        // Act
        services.AddSharedForwardedHeaders(configuration);
        using var sp = services.BuildServiceProvider();
        var options = sp.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;

        // Assert
        options.KnownProxies.Should().Contain(IPAddress.Parse("192.0.2.1"));
        options.KnownProxies.Should().Contain(IPAddress.Parse("192.0.2.2"));
    }

    [Fact]
    public void AddSharedForwardedHeaders_ShouldBindKnownProxies_WhenConfiguredAsCommaSeparatedString()
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ForwardedHeaders:KnownProxies"] = "198.51.100.1, 198.51.100.2"
            })
            .Build();

        // Act
        services.AddSharedForwardedHeaders(configuration);
        using var sp = services.BuildServiceProvider();
        var options = sp.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;

        // Assert
        options.KnownProxies.Should().Contain(IPAddress.Parse("198.51.100.1"));
        options.KnownProxies.Should().Contain(IPAddress.Parse("198.51.100.2"));
    }
}
