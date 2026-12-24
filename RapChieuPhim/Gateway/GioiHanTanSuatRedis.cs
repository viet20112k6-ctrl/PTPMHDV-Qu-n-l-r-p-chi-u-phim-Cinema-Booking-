using System.Security.Cryptography;
using System.Text;
using StackExchange.Redis;

namespace CinemaGateway;

// Shared fixed-window counter: Lua increments and sets the TTL atomically across gateway replicas.
public sealed class RedisGatewayLimiter(string? configuration) : IAsyncDisposable
{
    private readonly Lazy<Task<ConnectionMultiplexer>> connection = new(() =>
        {
        var options = ConfigurationOptions.Parse(configuration ?? throw new InvalidOperationException("Redis chưa cấu hình."));
        options.AbortOnConnectFail = false;
        return ConnectionMultiplexer.ConnectAsync(options);
    });
    private const string Window = """
        local n = redis.call('INCR', KEYS[1])
        if n == 1 then redis.call('PEXPIRE', KEYS[1], ARGV[1]) end
        return {n, redis.call('PTTL', KEYS[1])}
        """;
    public async Task<(bool Allowed, int RetryAfter)> Check(string scope, string identity, int limit, TimeSpan duration)
    {
        var digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)));
        var key = (RedisKey)$"cinema:gateway:rate:{scope}:{digest}";
        var db = (await connection.Value).GetDatabase();
        var result = (RedisResult[])(await db.ScriptEvaluateAsync(Window, [key], [(RedisValue)(long)duration.TotalMilliseconds]))!;
        var count = (long)result[0];
        var ttl = (long)result[1];
        return (count <= limit, Math.Max(1, (int)Math.Ceiling(ttl / 1000d)));
    }
    public async ValueTask DisposeAsync()
    {
        if (connection.IsValueCreated && connection.Value.IsCompletedSuccessfully)
            await (await connection.Value).DisposeAsync();
    }
}