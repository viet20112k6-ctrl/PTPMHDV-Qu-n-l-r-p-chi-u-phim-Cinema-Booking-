using StackExchange.Redis;
using Model;
namespace DAL;
public interface ISeatLocks {
 Task<bool> Acquire(Guid show,Guid owner,Guid[] seats,TimeSpan ttl);
 Task Release(Guid show,Guid owner,Guid[] seats);
}
public sealed class RedisSeatLocks: ISeatLocks,IAsyncDisposable {
 readonly Lazy<Task<ConnectionMultiplexer>> connection;
 public RedisSeatLocks(string? config){connection=new(async()=>{if(string.IsNullOrWhiteSpace(config))throw new BusinessException(503,"REDIS_NOT_CONFIGURED","Chưa cấu hình Redis.");return await ConnectionMultiplexer.ConnectAsync(config);});}
 // Tất cả khóa của một suất chung hash tag. Lua giữ toàn bộ hoặc không giữ gì.
 const string HoldLua="""
 for i=1,#KEYS do if redis.call('EXISTS',KEYS[i])==1 then return 0 end end
 for i=1,#KEYS do redis.call('PSETEX',KEYS[i],ARGV[2],ARGV[1]) end
 return 1
 """;
 const string ReleaseLua="""
 for i=1,#KEYS do if redis.call('GET',KEYS[i])==ARGV[1] then redis.call('DEL',KEYS[i]) end end
 return 1
 """;
 static RedisKey[] Keys(Guid show,Guid[] seats)=>seats.Select(s=>(RedisKey)$"cinema:hold:{{{show:N}}}:{s:N}").ToArray();
 public async Task<bool> Acquire(Guid show,Guid owner,Guid[] seats,TimeSpan ttl){
  try{var db=(await connection.Value).GetDatabase();return (long)await db.ScriptEvaluateAsync(HoldLua,Keys(show,seats),[(RedisValue)owner.ToString("N"),(RedisValue)(long)ttl.TotalMilliseconds])==1;}
  catch(RedisException){throw new BusinessException(503,"REDIS_UNAVAILABLE","Dịch vụ giữ ghế tạm thời chưa sẵn sàng.");}
 }
 public async Task Release(Guid show,Guid owner,Guid[] seats){if(seats.Length==0)return;try{var db=(await connection.Value).GetDatabase();await db.ScriptEvaluateAsync(ReleaseLua,Keys(show,seats),[(RedisValue)owner.ToString("N")]);}catch(RedisException){/* TTL tự giải phóng; PostgreSQL vẫn bảo vệ ghế. */}}
 public async ValueTask DisposeAsync(){if(connection.IsValueCreated&&connection.Value.IsCompletedSuccessfully)await (await connection.Value).DisposeAsync();}
}
public sealed class TestSeatLocks:ISeatLocks {
 readonly object sync=new();readonly Dictionary<(Guid,Guid),(Guid Owner,DateTimeOffset Expiry)> keys=new();
 public Task<bool> Acquire(Guid show,Guid owner,Guid[] seats,TimeSpan ttl){lock(sync){
  var now=DateTimeOffset.UtcNow;if(seats.Any(s=>keys.TryGetValue((show,s),out var k)&&k.Expiry>now))return Task.FromResult(false);
  foreach(var s in seats)keys[(show,s)]=(owner,now+ttl);return Task.FromResult(true);
 }}
 public Task Release(Guid show,Guid owner,Guid[] seats){lock(sync)foreach(var s in seats){if(keys.TryGetValue((show,s),out var k)&&k.Owner==owner)keys.Remove((show,s));}return Task.CompletedTask;}
}