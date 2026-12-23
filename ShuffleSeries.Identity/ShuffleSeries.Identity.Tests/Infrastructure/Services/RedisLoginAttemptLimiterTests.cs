using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using ShuffleSeries.Identity.Infrastructure.Services;
using ShuffleSeries.Shared.Core.Infrastructure.Configuration.Redis;
using StackExchange.Redis;

namespace ShuffleSeries.Identity.Tests.Infrastructure.Services;

public class RedisLoginAttemptLimiterTests
{
    [Theory]
    [InlineData("VICTIM.S@test.com")]
    [InlineData(" victim.s@test.com ")]
    [InlineData("victim.\u017F@test.com")] // "ſ".ToUpperInvariant() == "S"
    public async Task IsLockedAsync_WhenSpellingResolvesToSameAccount_ShouldUseSameCounter(string spelling)
    {
        // Arrange
        var keys = new List<RedisKey>();
        var database = new Mock<IDatabase>();
        database.Setup(d => d.StringGetAsync(It.IsAny<RedisKey>(), It.IsAny<CommandFlags>()))
            .Callback<RedisKey, CommandFlags>((key, _) => keys.Add(key))
            .ReturnsAsync(RedisValue.Null);
        var redis = new Mock<IConnectionMultiplexer>();
        redis.Setup(r => r.GetDatabase(It.IsAny<int>(), It.IsAny<object>())).Returns(database.Object);
        var limiter = new RedisLoginAttemptLimiter(
            redis.Object, Options.Create(new RedisOptions()), NullLogger<RedisLoginAttemptLimiter>.Instance);

        // Act
        await limiter.IsLockedAsync("victim.s@test.com", CancellationToken.None);
        await limiter.IsLockedAsync(spelling, CancellationToken.None);

        // Assert
        keys.Should().HaveCount(2);
        keys[1].Should().Be(keys[0]);
    }
}
