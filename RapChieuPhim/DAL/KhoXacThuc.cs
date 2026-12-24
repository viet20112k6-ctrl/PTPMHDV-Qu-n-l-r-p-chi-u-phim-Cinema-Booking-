using Dapper;
using Model;
using Npgsql;
namespace DAL;

public interface IAuthRepository {
 Task<AuthAccount?> FindByEmail(string email);
 Task<AuthUser?> Find(Guid id);
 Task<AuthUser> Create(AuthUser user,string passwordHash);
 Task<IReadOnlyList<AuthUser>> List();
 Task StoreRefresh(Guid userId,string hash,DateTimeOffset expiry);
 Task<AuthUser?> RotateRefresh(string oldHash,string newHash,DateTimeOffset expiry);
 Task RevokeRefresh(Guid userId,string hash);
}

public sealed class AuthRepository(PostgresDatabase db):IAuthRepository {
 const string Fields="ma AS Id,email AS Email,ho_ten AS FullName,vai_tro AS Role,ma_rap AS CinemaId,trang_thai AS Status";
 public async Task<AuthAccount?> FindByEmail(string email) {
  await using var c=await db.OpenAsync();
  var row=await c.QuerySingleOrDefaultAsync<AccountRow>($"SELECT {Fields},mat_khau_bam AS PasswordHash FROM nguoi_dung WHERE email=@email",new {email});
  return row is null?null:new(row.ToUser(),row.PasswordHash);
 }
 public async Task<AuthUser?> Find(Guid id) {
  await using var c=await db.OpenAsync();
  return await c.QuerySingleOrDefaultAsync<AuthUser>($"SELECT {Fields} FROM nguoi_dung WHERE ma=@id",new {id});
 }
 public async Task<AuthUser> Create(AuthUser user,string passwordHash) {
  await using var c=await db.OpenAsync();
  try {
   return await c.QuerySingleAsync<AuthUser>($"INSERT INTO nguoi_dung(ma,email,ho_ten,mat_khau_bam,vai_tro,ma_rap,trang_thai) VALUES(@Id,@Email,@FullName,@PasswordHash,@Role,@CinemaId,@Status) RETURNING {Fields}",new {user.Id,user.Email,user.FullName,PasswordHash=passwordHash,user.Role,user.CinemaId,user.Status});
  } catch(PostgresException e) when(e.SqlState==PostgresErrorCodes.UniqueViolation) {throw new BusinessException(409,"EMAIL_EXISTS","Email đã được đăng ký.");}
 }
 public async Task<IReadOnlyList<AuthUser>> List() {
  await using var c=await db.OpenAsync();
  return (await c.QueryAsync<AuthUser>($"SELECT {Fields} FROM nguoi_dung ORDER BY tao_luc DESC LIMIT 500")).AsList();
 }
 public async Task StoreRefresh(Guid userId,string hash,DateTimeOffset expiry) {
  await using var c=await db.OpenAsync();
  await c.ExecuteAsync("INSERT INTO ma_lam_moi(ma_nguoi_dung,ma_bam_token,het_han_luc) VALUES(@userId,@hash,@expiry)",new {userId,hash,expiry});
 }
 public async Task<AuthUser?> RotateRefresh(string oldHash,string newHash,DateTimeOffset expiry) {
  await using var c=await db.OpenAsync();
  await using var tx=await c.BeginTransactionAsync();
  var userId=await c.QuerySingleOrDefaultAsync<Guid?>("UPDATE ma_lam_moi SET thu_hoi_luc=now() WHERE ma_bam_token=@oldHash AND thu_hoi_luc IS NULL AND het_han_luc>now() RETURNING ma_nguoi_dung",new {oldHash},tx);
  if(userId is null)return null;
  var u=await c.QuerySingleOrDefaultAsync<AuthUser>($"SELECT {Fields} FROM nguoi_dung WHERE ma=@userId AND trang_thai='ACTIVE'",new {userId},tx);
  if(u is null){await tx.CommitAsync();return null;}
  await c.ExecuteAsync("INSERT INTO ma_lam_moi(ma_nguoi_dung,ma_bam_token,het_han_luc) VALUES(@userId,@newHash,@expiry)",new {userId,newHash,expiry},tx);
  await tx.CommitAsync();return u;
 }
 public async Task RevokeRefresh(Guid userId,string hash) {
  await using var c=await db.OpenAsync();
  await c.ExecuteAsync("UPDATE ma_lam_moi SET thu_hoi_luc=now() WHERE ma_nguoi_dung=@userId AND ma_bam_token=@hash AND thu_hoi_luc IS NULL",new {userId,hash});
 }
 private sealed record AccountRow(Guid Id,string Email,string FullName,string Role,Guid? CinemaId,string Status,string PasswordHash) {
  public AuthUser ToUser()=>new(Id,Email,FullName,Role,CinemaId,Status);
 }
}

// Chỉ dùng khi Development và bật Auth:UseMemoryForTests; không lưu dữ liệu thật.
public sealed class TestAuthRepository:IAuthRepository {
 readonly object sync=new();
 readonly Dictionary<Guid,AuthAccount> users=new();
 readonly Dictionary<string,(Guid UserId,DateTimeOffset Expiry)> refresh=new();
 public Task<AuthAccount?> FindByEmail(string email){lock(sync)return Task.FromResult(users.Values.FirstOrDefault(x=>x.User.Email==email));}
 public Task<AuthUser?> Find(Guid id){lock(sync)return Task.FromResult(users.GetValueOrDefault(id)?.User);}
 public Task<AuthUser> Create(AuthUser user,string passwordHash){lock(sync){if(users.Values.Any(x=>x.User.Email==user.Email))throw new BusinessException(409,"EMAIL_EXISTS","Email đã được đăng ký.");users.Add(user.Id,new(user,passwordHash));return Task.FromResult(user);}}
 public Task<IReadOnlyList<AuthUser>> List(){lock(sync)return Task.FromResult<IReadOnlyList<AuthUser>>(users.Values.Select(x=>x.User).ToArray());}
 public Task StoreRefresh(Guid userId,string hash,DateTimeOffset expiry){lock(sync)refresh.Add(hash,(userId,expiry));return Task.CompletedTask;}
 public Task<AuthUser?> RotateRefresh(string oldHash,string newHash,DateTimeOffset expiry){lock(sync){if(!refresh.Remove(oldHash,out var r)||r.Expiry<=DateTimeOffset.UtcNow||!users.TryGetValue(r.UserId,out var a)||a.User.Status!="ACTIVE")return Task.FromResult<AuthUser?>(null);refresh.Add(newHash,(r.UserId,expiry));return Task.FromResult<AuthUser?>(a.User);}}
 public Task RevokeRefresh(Guid userId,string hash){lock(sync){if(refresh.TryGetValue(hash,out var r)&&r.UserId==userId)refresh.Remove(hash);}return Task.CompletedTask;}
}