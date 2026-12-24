using StackExchange.Redis;

namespace ShuffleSeries.ShuffleEngine.Infrastructure.Configuration;

internal static class RedisFailure
{
    // RedisTimeoutException derives from TimeoutException, not from RedisException.
    public static bool Matches(Exception? exception) => exception is RedisException or RedisTimeoutException;
}
