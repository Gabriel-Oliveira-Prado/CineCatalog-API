using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using StackExchange.Redis;

namespace CineCatalog_API.Infrastructure.Catalog;

// Só dados públicos atravessam processos. A versão compartilhada evita apagar chaves de outros serviços.
public sealed class RedisCatalog : IDisposable
{
    private const string Epoch = "cinecatalog:v1:epoch";
    private static readonly JsonSerializerOptions Keys = new() { IncludeFields = true };
    private readonly ConnectionMultiplexer _redis;
    private int _pending;

    public RedisCatalog(string address)
    {
        var options = ConfigurationOptions.Parse(address);
        options.AbortOnConnectFail = false;
        options.ConnectRetry = 1;
        options.ConnectTimeout = 1000;
        options.AsyncTimeout = 400;
        options.SyncTimeout = 400;
        _redis = ConnectionMultiplexer.Connect(options);
    }
    public bool Online => _redis.IsConnected;
    private IDatabase Db => _redis.GetDatabase();
    public void Invalidate()
    {
        if (!Online) { Interlocked.Exchange(ref _pending,1); return; }
        try { Db.StringSet(Epoch,Guid.NewGuid().ToString("N")); }
        catch (RedisException) { Interlocked.Exchange(ref _pending,1); }
    }

    public async Task<string?> Revision()
    {
        if (!Online) return null;
        try
        {
            if (Interlocked.Exchange(ref _pending,0) != 0) Invalidate();
            if (Volatile.Read(ref _pending) != 0) return null;
            var epoch = await Db.StringGetAsync(Epoch);
            if (!epoch.HasValue)
            {
                await Db.StringSetAsync(Epoch,Guid.NewGuid().ToString("N"),when:When.NotExists);
                epoch = await Db.StringGetAsync(Epoch);
            }
            return (string?)epoch;
        }
        catch (RedisException) { return null; }
    }

    public static string Key<T>(object key,string version)
    {
        var raw = typeof(T).FullName + ":" + JsonSerializer.Serialize(key, Keys);
        return "cinecatalog:v1:" + version + ":" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
    }
    public async Task<(bool Found,T? Value,TimeSpan Ttl)> Read<T>(string key)
    {
        try
        {
            var item = await Db.StringGetWithExpiryAsync(key);
            if (item.Value.HasValue && item.Expiry is { TotalMilliseconds: > 0 } ttl)
                return (true, JsonSerializer.Deserialize<T>((string)item.Value!),ttl);
        }
        catch (Exception ex) when (ex is RedisException or JsonException or NotSupportedException) { }
        return (false,default,default);
    }
    public async Task Write<T>(string key,T value,TimeSpan ttl)
    {
        try { await Db.StringSetAsync(key,JsonSerializer.Serialize(value),ttl); }
        catch (Exception ex) when (ex is RedisException or JsonException or NotSupportedException) { }
    }
    public void Dispose() => _redis.Dispose();
}
