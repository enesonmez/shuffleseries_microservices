using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ShuffleSeries.Shared.Core.Web.RateLimiting;

namespace ShuffleSeries.Shared.Core.Tests.Web.RateLimiting;

public class RateLimitingExtensionsTests
{
    [Fact]
    public void AddSharedRateLimiter_ShouldRegisterRateLimiterOptionsAndPolicies()
    {
        // Arrange
        var services = new ServiceCollection();
        // Null logger ve diğer servis bağımlılıklarını simüle edebiliriz ancak AddRateLimiter doğrudan IServiceCollection kullanır

        // Act
        services.AddSharedRateLimiter();
        var serviceProvider = services.BuildServiceProvider();

        // Assert
        var options = serviceProvider.GetRequiredService<IOptions<RateLimiterOptions>>().Value;

        options.RejectionStatusCode.Should().Be(StatusCodes.Status429TooManyRequests);
        options.GlobalLimiter.Should().NotBeNull();

        // Sınırlı olsa da poliçenin kaydedildiğini (policy adıyla çağrılarak hata fırlatılmadığını) dolaylı kontrol edebiliriz
        // (AspNetCore.RateLimiting içindeki policyleri reflection olmadan doğrudan listelemek mümkün değil)
    }

    [Theory]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:2:ffff::9", true)]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:3::1", false)]
    [InlineData("203.0.113.7", "::ffff:203.0.113.7", true)]
    [InlineData("203.0.113.7", "203.0.113.8", false)]
    public void GlobalLimiter_ShouldCountAnIPv6BlockAsOneClient_AndIPv4PerAddress(string first, string second, bool shareLimit)
    {
        var limiter = new ServiceCollection().AddSharedRateLimiter().BuildServiceProvider()
            .GetRequiredService<IOptions<RateLimiterOptions>>().Value.GlobalLimiter!;

        limiter.AttemptAcquire(From(first), permitCount: 100).IsAcquired.Should().BeTrue();

        limiter.AttemptAcquire(From(second)).IsAcquired.Should().Be(!shareLimit);
    }

    [Fact]
    public async Task WriteRejectionAsync_ShouldTellWhenToRetry_WhenTheLimiterKnows()
    {
        using var limiter = new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions
        {
            PermitLimit = 1,
            Window = TimeSpan.FromMinutes(1),
            AutoReplenishment = false
        });

        var response = await RejectAsync(limiter);

        response.StatusCode.Should().Be(StatusCodes.Status429TooManyRequests);
        int.Parse(response.Headers.RetryAfter.ToString()).Should().BeInRange(1, 60);
    }

    [Fact]
    public async Task WriteRejectionAsync_ShouldOmitRetryAfter_WhenTheLimiterCannotKnow()
    {
        using var limiter = new ConcurrencyLimiter(new ConcurrencyLimiterOptions { PermitLimit = 1 });

        var response = await RejectAsync(limiter);

        response.StatusCode.Should().Be(StatusCodes.Status429TooManyRequests);
        response.Headers.RetryAfter.Should().BeEmpty();
    }

    private static async Task<HttpResponse> RejectAsync(RateLimiter limiter)
    {
        using var accepted = limiter.AttemptAcquire();
        using var rejected = limiter.AttemptAcquire();
        rejected.IsAcquired.Should().BeFalse();
        var context = new DefaultHttpContext();

        await RateLimitingExtensions.WriteRejectionAsync(
            new OnRejectedContext { HttpContext = context, Lease = rejected },
            CancellationToken.None);

        return context.Response;
    }

    private static DefaultHttpContext From(string address) =>
        new() { Connection = { RemoteIpAddress = IPAddress.Parse(address) } };
}
