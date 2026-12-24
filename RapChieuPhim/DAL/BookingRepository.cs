using System.Text.Json;
using Dapper;
using Model;
using Npgsql;
namespace DAL;
public interface IBookingRepository {
 Task<int> Expire();Task<IReadOnlyList<ActiveSeat>> Active(Guid show);
 Task<Reservation?> Idempotent(Guid user,string key,string hash);
 Task<Reservation> Hold(Reservation reservation,string channel,string key,string hash);
 Task<IReadOnlyList<Reservation>> List(Guid user);Task<Reservation?> Find(Guid user,Guid id);
 Task<Reservation> Cancel(Guid user,Guid id);
}
public sealed class BookingRepository(PostgresDatabase db):IBookingRepository {
 const string Fields="ma AS Id,ma_nguoi_dung AS UserId,ma_suat_chieu AS ShowtimeId,trang_thai AS Status,tong_tien AS Total,het_han_luc AS ExpiresAt,phien_ban AS Version";
 record Row(Guid Id,Guid UserId,Guid ShowtimeId,string Status,decimal Total,DateTime ExpiresAt,int Version){
  public Reservation ToReservation(BookingItem[] items)=>new(Id,UserId,ShowtimeId,Status,Total,new DateTimeOffset(DateTime.SpecifyKind(ExpiresAt,DateTimeKind.Utc)),Version,items);
 }
 record IdempotencyRow(string Hash,Guid Result);
 async Task<NpgsqlConnection> Open()=>db.Configured?await db.OpenAsync():throw new BusinessException(503,"DATABASE_NOT_CONFIGURED","Chưa cấu hình cơ sở dữ liệu đặt vé.");
 static async Task<Reservation> Read(NpgsqlConnection c,Row row,NpgsqlTransaction? tx=null){
  var items=(await c.QueryAsync<BookingItem>("SELECT ma AS Id,ma_ghe AS SeatId,ky_hieu AS Label,gia_da_chot AS LockedPrice FROM chi_tiet_dat_ve WHERE ma_don_dat_ve=@Id ORDER BY ky_hieu",row,tx)).ToArray();
  return row.ToReservation(items);
 }
 public async Task<int> Expire(){
  await using var c=await Open();await using var tx=await c.BeginTransactionAsync();
  var expired=(await c.QueryAsync<Row>($"UPDATE don_dat_ve SET trang_thai='EXPIRED',phien_ban=phien_ban+1 WHERE trang_thai='HELD' AND het_han_luc<=now() RETURNING {Fields}",transaction:tx)).ToArray();
  foreach(var row in expired){
   var r=await Read(c,row,tx);
   await c.ExecuteAsync("DELETE FROM giu_ghe_hieu_luc WHERE ma_don_dat_ve=@Id AND trang_thai='HELD'",new{r.Id},tx);
   var payload=JsonSerializer.Serialize(new{reservationId=r.Id,showtimeId=r.ShowtimeId,seatIds=r.Items.Select(i=>i.SeatId),status=r.Status,expiresAt=r.ExpiresAt});
   await c.ExecuteAsync("INSERT INTO su_kien_cho_gui(ma_su_kien,ma_doi_tuong,loai_su_kien,phien_ban,noi_dung,ma_tuong_quan) VALUES(@eventId,@Id,'booking.expired',@version,CAST(@payload AS jsonb),@Id)",new{eventId=Guid.NewGuid(),r.Id,version=r.Version+1,payload},tx);
  }
  await tx.CommitAsync();return expired.Length;
 }
 public async Task<IReadOnlyList<ActiveSeat>> Active(Guid show){await using var c=await Open();return (await c.QueryAsync<ActiveSeat>("SELECT ma_ghe AS SeatId,trang_thai AS Status FROM giu_ghe_hieu_luc WHERE ma_suat_chieu=@show",new{show})).AsList();}
 public async Task<Reservation?> Idempotent(Guid user,string key,string hash){
  await using var c=await Open();var k=await c.QuerySingleOrDefaultAsync<IdempotencyRow>("SELECT ma_bam_yeu_cau AS Hash,ma_ket_qua AS Result FROM khoa_chong_lap WHERE ma_nguoi_dung=@user AND thao_tac='HOLD' AND ma_khoa=@key",new{user,key});
  if(k is null)return null;if(k.Hash!=hash)throw ConflictingKey();var row=await c.QuerySingleAsync<Row>($"SELECT {Fields} FROM don_dat_ve WHERE ma=@Result AND ma_nguoi_dung=@user",new{k.Result,user});return await Read(c,row);
 }
 public async Task<Reservation> Hold(Reservation r,string channel,string key,string hash){
  await using var c=await Open();await using var tx=await c.BeginTransactionAsync();
  try{
   await c.ExecuteAsync("INSERT INTO don_dat_ve(ma,ma_nguoi_dung,ma_suat_chieu,trang_thai,kenh,tong_tien,het_han_luc) VALUES(@Id,@UserId,@ShowtimeId,@Status,@channel,@Total,@ExpiresAt)",new{r.Id,r.UserId,r.ShowtimeId,r.Status,channel,r.Total,r.ExpiresAt},tx);
   await c.ExecuteAsync("INSERT INTO chi_tiet_dat_ve(ma,ma_don_dat_ve,ma_ghe,ky_hieu,gia_da_chot) VALUES(@Id,@booking,@SeatId,@Label,@LockedPrice)",r.Items.Select(i=>new{i.Id,booking=r.Id,i.SeatId,i.Label,i.LockedPrice}),tx);
   await c.ExecuteAsync("INSERT INTO giu_ghe_hieu_luc(ma_suat_chieu,ma_ghe,ma_don_dat_ve,trang_thai,het_han_luc) VALUES(@ShowtimeId,@SeatId,@Id,'HELD',@ExpiresAt)",r.Items.OrderBy(i=>i.SeatId).Select(i=>new{r.ShowtimeId,i.SeatId,r.Id,r.ExpiresAt}),tx);
   await c.ExecuteAsync("INSERT INTO khoa_chong_lap(ma_nguoi_dung,thao_tac,ma_khoa,ma_bam_yeu_cau,ma_ket_qua) VALUES(@UserId,'HOLD',@key,@hash,@Id)",new{r.UserId,key,hash,r.Id},tx);
   var payload=JsonSerializer.Serialize(new{reservationId=r.Id,showtimeId=r.ShowtimeId,seatIds=r.Items.Select(i=>i.SeatId),status=r.Status,expiresAt=r.ExpiresAt});
   await c.ExecuteAsync("INSERT INTO su_kien_cho_gui(ma_su_kien,ma_doi_tuong,loai_su_kien,phien_ban,noi_dung,ma_tuong_quan) VALUES(@eventId,@Id,'booking.held',1,CAST(@payload AS jsonb),@Id)",new{eventId=Guid.NewGuid(),r.Id,payload},tx);
   await tx.CommitAsync();return r;
  }catch(PostgresException e) when(e.SqlState==PostgresErrorCodes.UniqueViolation){await tx.RollbackAsync();return await Idempotent(r.UserId,key,hash)??throw Unavailable();}
 }
 public async Task<IReadOnlyList<Reservation>> List(Guid user){await using var c=await Open();var rows=(await c.QueryAsync<Row>($"SELECT {Fields} FROM don_dat_ve WHERE ma_nguoi_dung=@user ORDER BY tao_luc DESC LIMIT 100",new{user})).ToArray();List<Reservation> list=[];foreach(var row in rows)list.Add(await Read(c,row));return list;}
 public async Task<Reservation?> Find(Guid user,Guid id){await using var c=await Open();var row=await c.QuerySingleOrDefaultAsync<Row>($"SELECT {Fields} FROM don_dat_ve WHERE ma=@id AND ma_nguoi_dung=@user",new{user,id});return row is null?null:await Read(c,row);}
 public async Task<Reservation> Cancel(Guid user,Guid id){
  await using var c=await Open();await using var tx=await c.BeginTransactionAsync();
  var row=await c.QuerySingleOrDefaultAsync<Row>($"SELECT {Fields} FROM don_dat_ve WHERE ma=@id AND ma_nguoi_dung=@user",new{id,user},tx)??throw Missing();
  if(row.Status=="CANCELLED"||row.Status=="EXPIRED"){var old=await Read(c,row,tx);await tx.CommitAsync();return old;}
  if(row.Status!="HELD")throw new BusinessException(409,"CANNOT_CANCEL","Chỉ hủy đơn đang giữ ghế.");
  var changed=await c.QuerySingleOrDefaultAsync<Row>($"UPDATE don_dat_ve SET trang_thai='CANCELLED',phien_ban=phien_ban+1 WHERE ma=@id AND ma_nguoi_dung=@user AND phien_ban=@Version AND trang_thai='HELD' AND het_han_luc>now() RETURNING {Fields}",new{id,user,row.Version},tx);
  if(changed is null){var latest=await c.QuerySingleAsync<Row>($"SELECT {Fields} FROM don_dat_ve WHERE ma=@id AND ma_nguoi_dung=@user",new{id,user},tx);if(latest.Status is "CANCELLED" or "EXPIRED"){var same=await Read(c,latest,tx);await tx.CommitAsync();return same;}throw new BusinessException(409,"BOOKING_VERSION_CONFLICT","Đơn đã thay đổi hoặc hết hạn, vui lòng tải lại.");}
  row=changed;
  await c.ExecuteAsync("DELETE FROM giu_ghe_hieu_luc WHERE ma_don_dat_ve=@id AND trang_thai='HELD'",new{id},tx);
  var result=await Read(c,row,tx);await tx.CommitAsync();return result;
 }
 internal static BusinessException Missing()=>new(404,"BOOKING_NOT_FOUND","Không tìm thấy đơn của bạn.");
 internal static BusinessException Unavailable()=>new(409,"SEAT_UNAVAILABLE","Ghế không còn trống hoặc bạn đã có đơn giữ trực tuyến.");
 internal static BusinessException ConflictingKey()=>new(409,"IDEMPOTENCY_CONFLICT","Khóa chống lặp đã dùng cho yêu cầu khác.");
}
public sealed class TestBookingRepository:IBookingRepository {
 readonly object sync=new();readonly Dictionary<Guid,(Reservation R,string Channel)> bookings=new();readonly Dictionary<(Guid,string),(string Hash,Guid Id)> idem=new();
 int ExpireLocked(){int count=0;foreach(var p in bookings.ToArray())if(p.Value.R.Status=="HELD"&&p.Value.R.ExpiresAt<=DateTimeOffset.UtcNow){bookings[p.Key]=(p.Value.R with{Status="EXPIRED",Version=p.Value.R.Version+1},p.Value.Channel);count++;}return count;}
 public Task<int> Expire(){lock(sync)return Task.FromResult(ExpireLocked());}
 public Task<IReadOnlyList<ActiveSeat>> Active(Guid show){lock(sync){ExpireLocked();return Task.FromResult<IReadOnlyList<ActiveSeat>>(bookings.Values.Where(b=>b.R.ShowtimeId==show&&b.R.Status=="HELD").SelectMany(b=>b.R.Items.Select(i=>new ActiveSeat(i.SeatId,"HELD"))).ToArray());}}
 Reservation? Existing(Guid user,string key,string hash){if(!idem.TryGetValue((user,key),out var k))return null;if(k.Hash!=hash)throw BookingRepository.ConflictingKey();return bookings[k.Id].R;}
 public Task<Reservation?> Idempotent(Guid user,string key,string hash){lock(sync){ExpireLocked();return Task.FromResult(Existing(user,key,hash));}}
 public Task<Reservation> Hold(Reservation r,string channel,string key,string hash){lock(sync){ExpireLocked();var prior=Existing(r.UserId,key,hash);if(prior is not null)return Task.FromResult(prior);
  if(bookings.Values.Any(b=>b.R.ShowtimeId==r.ShowtimeId&&b.R.Status=="HELD"&&(b.R.Items.Any(i=>r.Items.Any(x=>x.SeatId==i.SeatId))||(channel=="ONLINE"&&b.Channel=="ONLINE"&&b.R.UserId==r.UserId))))throw BookingRepository.Unavailable();
  bookings.Add(r.Id,(r,channel));idem.Add((r.UserId,key),(hash,r.Id));return Task.FromResult(r);
 }}
 public Task<IReadOnlyList<Reservation>> List(Guid user){lock(sync){ExpireLocked();return Task.FromResult<IReadOnlyList<Reservation>>(bookings.Values.Where(x=>x.R.UserId==user).Select(x=>x.R).ToArray());}}
 public Task<Reservation?> Find(Guid user,Guid id){lock(sync){ExpireLocked();return Task.FromResult(bookings.TryGetValue(id,out var x)&&x.R.UserId==user?x.R:null);}}
 public Task<Reservation> Cancel(Guid user,Guid id){lock(sync){ExpireLocked();if(!bookings.TryGetValue(id,out var x)||x.R.UserId!=user)throw BookingRepository.Missing();if(x.R.Status is "CANCELLED" or "EXPIRED")return Task.FromResult(x.R);if(x.R.Status!="HELD")throw new BusinessException(409,"CANNOT_CANCEL","Chỉ hủy đơn đang giữ ghế.");var r=x.R with{Status="CANCELLED",Version=x.R.Version+1};bookings[id]=(r,x.Channel);return Task.FromResult(r);}}
}