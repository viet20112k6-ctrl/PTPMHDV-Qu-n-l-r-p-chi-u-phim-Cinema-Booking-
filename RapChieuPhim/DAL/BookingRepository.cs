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
 Task<Reservation> StartPayment(Guid user,Guid id,Guid payment);Task<Reservation?> HandlePayment(EventEnvelope e);Task<RefundPolicy> Policy();Task<RefundPolicy> SavePolicy(RefundPolicy p);Task<Reservation?> RefundByKey(Guid user,Guid reservation,string key);Task<Reservation> RequestRefund(Guid user,Guid id,Guid refundId,string key,decimal amount);Task HandleRefundResult(EventEnvelope e);
}
public sealed class BookingRepository(PostgresDatabase db):IBookingRepository {
 const string Fields="ma AS Id,ma_nguoi_dung AS UserId,ma_suat_chieu AS ShowtimeId,trang_thai AS Status,tong_tien AS Total,het_han_luc AS ExpiresAt,phien_ban AS Version,ma_thanh_toan AS PaymentId,kenh AS Channel";
 record Row(Guid Id,Guid UserId,Guid ShowtimeId,string Status,decimal Total,DateTime ExpiresAt,int Version,Guid? PaymentId,string Channel){
  public Reservation ToReservation(BookingItem[] items)=>new(Id,UserId,ShowtimeId,Status,Total,new DateTimeOffset(DateTime.SpecifyKind(ExpiresAt,DateTimeKind.Utc)),Version,items,PaymentId,Channel);
 }
 record IdempotencyRow(string Hash,Guid Result);
 async Task<NpgsqlConnection> Open()=>db.Configured?await db.OpenAsync():throw new BusinessException(503,"DATABASE_NOT_CONFIGURED","Chưa cấu hình cơ sở dữ liệu đặt vé.");
 static async Task<Reservation> Read(NpgsqlConnection c,Row row,NpgsqlTransaction? tx=null){
  var items=(await c.QueryAsync<BookingItem>("SELECT ma AS Id,ma_ghe AS SeatId,ky_hieu AS Label,gia_da_chot AS LockedPrice FROM chi_tiet_dat_ve WHERE ma_don_dat_ve=@Id ORDER BY ky_hieu",row,tx)).ToArray();
  return row.ToReservation(items);
 }
 public async Task<int> Expire(){
  await using var c=await Open();await using var tx=await c.BeginTransactionAsync();
  var expired=(await c.QueryAsync<Row>($"UPDATE don_dat_ve SET trang_thai='EXPIRED',phien_ban=phien_ban+1 WHERE trang_thai IN ('HELD','PENDING_PAYMENT') AND het_han_luc<=now() RETURNING {Fields}",transaction:tx)).ToArray();
  foreach(var row in expired){
   var r=await Read(c,row,tx);
   await c.ExecuteAsync("DELETE FROM giu_ghe_hieu_luc WHERE ma_don_dat_ve=@Id AND trang_thai='HELD'",new{r.Id},tx);
   var payload=JsonSerializer.Serialize(new{reservationId=r.Id,showtimeId=r.ShowtimeId,seatIds=r.Items.Select(i=>i.SeatId),status=r.Status,expiresAt=r.ExpiresAt});
   await c.ExecuteAsync("INSERT INTO su_kien_cho_gui(ma_su_kien,ma_doi_tuong,loai_su_kien,phien_ban,noi_dung,ma_tuong_quan) VALUES(@eventId,@Id,'booking.expired',@version,CAST(@payload AS jsonb),@Id)",new{eventId=Guid.NewGuid(),r.Id,version=1,payload},tx);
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
 public async Task<Reservation> StartPayment(Guid user,Guid id,Guid payment){
  await using var c=await Open();await using var tx=await c.BeginTransactionAsync();
  var row=await c.QuerySingleOrDefaultAsync<Row>($"SELECT {Fields} FROM don_dat_ve WHERE ma=@id AND ma_nguoi_dung=@user FOR UPDATE",new{id,user},tx)??throw Missing();
  if(row.Status=="PENDING_PAYMENT"&&row.PaymentId==payment&&row.ExpiresAt>DateTime.UtcNow){var old=await Read(c,row,tx);await tx.CommitAsync();return old;}
  if(row.Status!="HELD"||row.ExpiresAt<=DateTime.UtcNow)throw new BusinessException(409,"HOLD_EXPIRED","Đơn không còn giữ ghế hợp lệ hoặc đang chờ thanh toán.");
  row=await c.QuerySingleAsync<Row>($"UPDATE don_dat_ve SET trang_thai='PENDING_PAYMENT',ma_thanh_toan=@payment,phien_ban=phien_ban+1 WHERE ma=@id RETURNING {Fields}",new{id,payment},tx);
  var r=await Read(c,row,tx);await tx.CommitAsync();return r;
 }
 public async Task<Reservation?> HandlePayment(EventEnvelope e){
  var p=SagaEvents.PaymentResult(e);
  await using var c=await Open();await using var tx=await c.BeginTransactionAsync();
  if(!await SagaOutbox.ClaimInbox(c,tx,e.EventId)){await tx.CommitAsync();return null;}
  var row=await c.QuerySingleOrDefaultAsync<Row>($"SELECT {Fields} FROM don_dat_ve WHERE ma=@ReservationId FOR UPDATE",p,tx);
  var success=e.Type=="payment.succeeded";Reservation? released=null;
  if(row is not null&&row.Status=="CONFIRMED"&&row.PaymentId==p.PaymentId){await tx.CommitAsync();return null;}
  var eligible=row is not null&&row.Status=="PENDING_PAYMENT"&&row.PaymentId==p.PaymentId&&row.Total==p.Amount;
  if(success&&eligible&&row!.ExpiresAt>DateTime.UtcNow){
   var r=await Read(c,row,tx);
   var active=await c.ExecuteScalarAsync<long>("SELECT count(*) FROM giu_ghe_hieu_luc WHERE ma_don_dat_ve=@Id AND trang_thai='HELD' AND het_han_luc>now()",new{r.Id},tx);
   if(active==r.Items.Length&&active>0){
    await c.ExecuteAsync("UPDATE don_dat_ve SET trang_thai='CONFIRMED',phien_ban=phien_ban+1 WHERE ma=@Id",r,tx);
    await c.ExecuteAsync("UPDATE giu_ghe_hieu_luc SET trang_thai='SOLD',het_han_luc=NULL WHERE ma_don_dat_ve=@Id AND trang_thai='HELD'",r,tx);
    await SagaOutbox.Write(c,tx,SagaEvents.Create("booking.confirmed",r.Id,r.Id,new{reservationId=r.Id,r.UserId,r.ShowtimeId,r.Items,r.Total,p.PaymentId}));await tx.CommitAsync();return null;
   }
  }
  if(eligible){
   var r=await Read(c,row!,tx);var status=row!.ExpiresAt<=DateTime.UtcNow?"EXPIRED":"CANCELLED";
   await c.ExecuteAsync("UPDATE don_dat_ve SET trang_thai=@status,phien_ban=phien_ban+1 WHERE ma=@Id",new{r.Id,status},tx);
   await c.ExecuteAsync("DELETE FROM giu_ghe_hieu_luc WHERE ma_don_dat_ve=@Id AND trang_thai='HELD'",r,tx);
   released=r with{Status=status,Version=r.Version+1};await SagaOutbox.Write(c,tx,SagaEvents.Create(status=="EXPIRED"?"booking.expired":"booking.cancelled",r.Id,r.Id,new{reservationId=r.Id,r.ShowtimeId,seatIds=r.Items.Select(x=>x.SeatId),status,r.ExpiresAt}));
  }
  if(success)await SagaOutbox.Write(c,tx,SagaEvents.Create("booking.payment_rejected",p.ReservationId,p.ReservationId,new CompensationEvent(p.PaymentId,p.ReservationId,p.Amount,"Đơn hết hạn, sai phiên hoặc không còn đủ ghế.")));
  await tx.CommitAsync();return released;
 }
 public async Task<RefundPolicy> Policy(){await using var c=await Open();return await c.QuerySingleAsync<RefundPolicy>("SELECT so_gio_hoan_toan_bo AS FullHours,so_gio_hoan_mot_phan AS PartialHours,phan_tram_hoan_mot_phan AS PartialPercent,phi_doi_ve AS ExchangeFee FROM chinh_sach_hoan_ve WHERE ma=1");}
 public async Task<RefundPolicy> SavePolicy(RefundPolicy p){await using var c=await Open();await c.ExecuteAsync("INSERT INTO chinh_sach_hoan_ve(ma,so_gio_hoan_toan_bo,so_gio_hoan_mot_phan,phan_tram_hoan_mot_phan,phi_doi_ve) VALUES(1,@FullHours,@PartialHours,@PartialPercent,@ExchangeFee) ON CONFLICT(ma) DO UPDATE SET so_gio_hoan_toan_bo=@FullHours,so_gio_hoan_mot_phan=@PartialHours,phan_tram_hoan_mot_phan=@PartialPercent,phi_doi_ve=@ExchangeFee",p);return p;}
 public async Task<Reservation?> RefundByKey(Guid user,Guid reservation,string key){
  await using var c=await Open();var k=await c.QuerySingleOrDefaultAsync<IdempotencyRow>("SELECT ma_bam_yeu_cau AS Hash,ma_ket_qua AS Result FROM khoa_chong_lap WHERE ma_nguoi_dung=@user AND thao_tac='REFUND' AND ma_khoa=@key",new{user,key});if(k is null)return null;if(k.Hash!=reservation.ToString("N"))throw ConflictingKey();var row=await c.QuerySingleAsync<Row>($"SELECT {Fields} FROM don_dat_ve WHERE ma=@reservation AND ma_nguoi_dung=@user",new{reservation,user});return await Read(c,row);
 }
 public async Task<Reservation> RequestRefund(Guid user,Guid id,Guid refundId,string key,decimal amount){
  await using var c=await Open();await using var tx=await c.BeginTransactionAsync();var row=await c.QuerySingleOrDefaultAsync<Row>($"SELECT {Fields} FROM don_dat_ve WHERE ma=@id AND ma_nguoi_dung=@user FOR UPDATE",new{id,user},tx)??throw Missing();
  var prior=await c.QuerySingleOrDefaultAsync<IdempotencyRow>("SELECT ma_bam_yeu_cau AS Hash,ma_ket_qua AS Result FROM khoa_chong_lap WHERE ma_nguoi_dung=@user AND thao_tac='REFUND' AND ma_khoa=@key",new{user,key});if(prior is not null){if(prior.Hash!=id.ToString("N"))throw ConflictingKey();var old=await Read(c,row,tx);await tx.CommitAsync();return old;}
  if(row.Status!="CONFIRMED"||row.PaymentId is null||amount<=0||amount>row.Total)throw new BusinessException(409,"NOT_REFUNDABLE","Đơn không đủ điều kiện hoàn.");
  await c.ExecuteAsync("INSERT INTO yeu_cau_hoan_ve(ma,ma_don_dat_ve,so_tien,trang_thai) VALUES(@refundId,@id,@amount,'PENDING')",new{refundId,id,amount},tx);
  await c.ExecuteAsync("INSERT INTO khoa_chong_lap(ma_nguoi_dung,thao_tac,ma_khoa,ma_bam_yeu_cau,ma_ket_qua) VALUES(@user,'REFUND',@key,@hash,@refundId)",new{user,key,hash=id.ToString("N"),refundId},tx);
  row=await c.QuerySingleAsync<Row>($"UPDATE don_dat_ve SET trang_thai='REFUND_PENDING',phien_ban=phien_ban+1 WHERE ma=@id RETURNING {Fields}",new{id},tx);
  await SagaOutbox.Write(c,tx,SagaEvents.Create("booking.refund_requested",id,id,new RefundRequested(id,refundId,row.PaymentId!.Value,amount,user)));var r=await Read(c,row,tx);await tx.CommitAsync();return r;
 }
 public async Task HandleRefundResult(EventEnvelope e){
  var p=e.Payload.Deserialize<RefundResult>(SagaEvents.Json)??throw new BusinessException(400,"INVALID_EVENT","Thiếu dữ liệu hoàn tiền.");if(e.Type!="payment.refunded"||e.Version!=1||p.ReservationId!=e.CorrelationId||p.PaymentId!=e.AggregateId||p.RefundId==Guid.Empty)throw new BusinessException(400,"INVALID_EVENT","Sự kiện hoàn tiền sai.");
  await using var c=await Open();await using var tx=await c.BeginTransactionAsync();if(!await SagaOutbox.ClaimInbox(c,tx,e.EventId)){await tx.CommitAsync();return;}
  var row=await c.QuerySingleOrDefaultAsync<Row>($"SELECT {Fields} FROM don_dat_ve WHERE ma=@ReservationId FOR UPDATE",p,tx);
  // Payment compensation for an expired hold does not have a regular refund request.
  if(row is null||row.Status=="EXPIRED"||row.Status=="CANCELLED"){await tx.CommitAsync();return;}
  if(row.Status=="REFUNDED"){await tx.CommitAsync();return;}
  if(row.Status!="REFUND_PENDING"||row.PaymentId!=p.PaymentId)throw new BusinessException(409,"REFUND_CONFLICT","Trạng thái hoàn tiền không khớp.");
  int n=await c.ExecuteAsync("UPDATE yeu_cau_hoan_ve SET trang_thai='SUCCESS' WHERE ma=@RefundId AND ma_don_dat_ve=@ReservationId AND so_tien=@Amount AND trang_thai='PENDING'",p,tx);if(n!=1)throw new BusinessException(409,"REFUND_CONFLICT","Yêu cầu hoàn không khớp.");
  await c.ExecuteAsync("UPDATE don_dat_ve SET trang_thai='REFUNDED',phien_ban=phien_ban+1 WHERE ma=@ReservationId",p,tx);
  await c.ExecuteAsync("DELETE FROM giu_ghe_hieu_luc WHERE ma_don_dat_ve=@ReservationId AND trang_thai='SOLD'",p,tx);
  await SagaOutbox.Write(c,tx,SagaEvents.Create("booking.refunded",p.ReservationId,p.ReservationId,p));await tx.CommitAsync();
 }
 internal static BusinessException Missing()=>new(404,"BOOKING_NOT_FOUND","Không tìm thấy đơn của bạn.");
 internal static BusinessException Unavailable()=>new(409,"SEAT_UNAVAILABLE","Ghế không còn trống hoặc bạn đã có đơn giữ trực tuyến.");
 internal static BusinessException ConflictingKey()=>new(409,"IDEMPOTENCY_CONFLICT","Khóa chống lặp đã dùng cho yêu cầu khác.");
}
public sealed class TestBookingRepository(TestEventBuffer events):IBookingRepository {
 readonly object sync=new();readonly Dictionary<Guid,(Reservation R,string Channel)> bookings=new();readonly Dictionary<(Guid,string),(string Hash,Guid Id)> idem=new();readonly HashSet<Guid> inbox=[];RefundPolicy policy=new(24,2,50,10000);readonly Dictionary<(Guid,string),(Guid ReservationId,Guid RefundId)> refundKeys=new();readonly Dictionary<Guid,RefundRequested> refunds=new();
 int ExpireLocked(){int count=0;foreach(var p in bookings.ToArray())if((p.Value.R.Status is "HELD" or "PENDING_PAYMENT")&&p.Value.R.ExpiresAt<=DateTimeOffset.UtcNow){bookings[p.Key]=(p.Value.R with{Status="EXPIRED",Version=p.Value.R.Version+1},p.Value.Channel);var r=p.Value.R;events.Add(SagaEvents.Create("booking.expired",r.Id,r.Id,new{reservationId=r.Id,r.ShowtimeId,seatIds=r.Items.Select(x=>x.SeatId),status="EXPIRED",r.ExpiresAt}));count++;}return count;}
 public Task<int> Expire(){lock(sync)return Task.FromResult(ExpireLocked());}
 public Task<IReadOnlyList<ActiveSeat>> Active(Guid show){lock(sync){ExpireLocked();return Task.FromResult<IReadOnlyList<ActiveSeat>>(bookings.Values.Where(b=>b.R.ShowtimeId==show&&(b.R.Status is "HELD" or "PENDING_PAYMENT" or "CONFIRMED" or "REFUND_PENDING")).SelectMany(b=>b.R.Items.Select(i=>new ActiveSeat(i.SeatId,b.R.Status is "CONFIRMED" or "REFUND_PENDING"?"SOLD":"HELD"))).ToArray());}}
 Reservation? Existing(Guid user,string key,string hash){if(!idem.TryGetValue((user,key),out var k))return null;if(k.Hash!=hash)throw BookingRepository.ConflictingKey();return bookings[k.Id].R;}
 public Task<Reservation?> Idempotent(Guid user,string key,string hash){lock(sync){ExpireLocked();return Task.FromResult(Existing(user,key,hash));}}
 public Task<Reservation> Hold(Reservation r,string channel,string key,string hash){lock(sync){ExpireLocked();var prior=Existing(r.UserId,key,hash);if(prior is not null)return Task.FromResult(prior);
  if(bookings.Values.Any(b=>b.R.ShowtimeId==r.ShowtimeId&&(b.R.Status is "HELD" or "PENDING_PAYMENT" or "CONFIRMED" or "REFUND_PENDING")&&(b.R.Items.Any(i=>r.Items.Any(x=>x.SeatId==i.SeatId))||((b.R.Status is "HELD" or "PENDING_PAYMENT")&&channel=="ONLINE"&&b.Channel=="ONLINE"&&b.R.UserId==r.UserId))))throw BookingRepository.Unavailable();
  bookings.Add(r.Id,(r,channel));idem.Add((r.UserId,key),(hash,r.Id));events.Add(SagaEvents.Create("booking.held",r.Id,r.Id,new{reservationId=r.Id,r.ShowtimeId,seatIds=r.Items.Select(x=>x.SeatId),r.Status,r.ExpiresAt}));return Task.FromResult(r);
 }}
 public Task<IReadOnlyList<Reservation>> List(Guid user){lock(sync){ExpireLocked();return Task.FromResult<IReadOnlyList<Reservation>>(bookings.Values.Where(x=>x.R.UserId==user).Select(x=>x.R).ToArray());}}
 public Task<Reservation?> Find(Guid user,Guid id){lock(sync){ExpireLocked();return Task.FromResult(bookings.TryGetValue(id,out var x)&&x.R.UserId==user?x.R:null);}}
 public Task<Reservation> Cancel(Guid user,Guid id){lock(sync){ExpireLocked();if(!bookings.TryGetValue(id,out var x)||x.R.UserId!=user)throw BookingRepository.Missing();if(x.R.Status is "CANCELLED" or "EXPIRED")return Task.FromResult(x.R);if(x.R.Status!="HELD")throw new BusinessException(409,"CANNOT_CANCEL","Chỉ hủy đơn đang giữ ghế.");var r=x.R with{Status="CANCELLED",Version=x.R.Version+1};bookings[id]=(r,x.Channel);return Task.FromResult(r);}}
 public Task<Reservation> StartPayment(Guid user,Guid id,Guid payment){lock(sync){ExpireLocked();if(!bookings.TryGetValue(id,out var b)||b.R.UserId!=user)throw BookingRepository.Missing();if(b.R.Status=="PENDING_PAYMENT"&&b.R.PaymentId==payment)return Task.FromResult(b.R);if(b.R.Status!="HELD")throw new BusinessException(409,"HOLD_EXPIRED","Đơn không còn giữ ghế hợp lệ hoặc đang chờ thanh toán.");var r=b.R with{Status="PENDING_PAYMENT",PaymentId=payment,Version=b.R.Version+1};bookings[id]=(r,b.Channel);return Task.FromResult(r);}}
 public Task<Reservation?> HandlePayment(EventEnvelope e){var p=SagaEvents.PaymentResult(e);lock(sync){ExpireLocked();if(!inbox.Add(e.EventId))return Task.FromResult<Reservation?>(null);var success=e.Type=="payment.succeeded";Reservation? released=null;
  if(bookings.TryGetValue(p.ReservationId,out var b)){
   var r=b.R;if(r.Status=="CONFIRMED"&&r.PaymentId==p.PaymentId)return Task.FromResult<Reservation?>(null);
   if(r.Status=="PENDING_PAYMENT"&&r.PaymentId==p.PaymentId&&r.Total==p.Amount){
    var status=success&&r.ExpiresAt>DateTimeOffset.UtcNow?"CONFIRMED":r.ExpiresAt<=DateTimeOffset.UtcNow?"EXPIRED":"CANCELLED";
    bookings[r.Id]=(r with{Status=status,Version=r.Version+1},b.Channel);
    if(status=="CONFIRMED"){events.Add(SagaEvents.Create("booking.confirmed",r.Id,r.Id,new{reservationId=r.Id,r.UserId,r.ShowtimeId,r.Items,r.Total,p.PaymentId}));return Task.FromResult<Reservation?>(null);}
    released=r with{Status=status,Version=r.Version+1};events.Add(SagaEvents.Create(status=="EXPIRED"?"booking.expired":"booking.cancelled",r.Id,r.Id,new{reservationId=r.Id,r.ShowtimeId,seatIds=r.Items.Select(i=>i.SeatId),status,r.ExpiresAt}));
   }
  }
  if(success)events.Add(SagaEvents.Create("booking.payment_rejected",p.ReservationId,p.ReservationId,new CompensationEvent(p.PaymentId,p.ReservationId,p.Amount,"Đơn không còn giữ hợp lệ.")));return Task.FromResult(released);}}
 public Task<RefundPolicy> Policy(){lock(sync)return Task.FromResult(policy);}
 public Task<RefundPolicy> SavePolicy(RefundPolicy p){lock(sync){policy=p;return Task.FromResult(p);}}
 public Task<Reservation?> RefundByKey(Guid user,Guid reservation,string key){lock(sync){if(!refundKeys.TryGetValue((user,key),out var r))return Task.FromResult<Reservation?>(null);if(r.ReservationId!=reservation)throw BookingRepository.ConflictingKey();return Task.FromResult<Reservation?>(bookings[reservation].R);}}
 public Task<Reservation> RequestRefund(Guid user,Guid id,Guid refundId,string key,decimal amount){lock(sync){if(refundKeys.TryGetValue((user,key),out var existing)){if(existing.ReservationId!=id)throw BookingRepository.ConflictingKey();return Task.FromResult(bookings[id].R);}if(!bookings.TryGetValue(id,out var b)||b.R.UserId!=user)throw BookingRepository.Missing();var r=b.R;if(r.Status!="CONFIRMED"||r.PaymentId is null||amount<=0||amount>r.Total)throw new BusinessException(409,"NOT_REFUNDABLE","Đơn không đủ điều kiện hoàn.");var request=new RefundRequested(id,refundId,r.PaymentId.Value,amount,user);refunds.Add(refundId,request);refundKeys.Add((user,key),(id,refundId));r=r with{Status="REFUND_PENDING",Version=r.Version+1};bookings[id]=(r,b.Channel);events.Add(SagaEvents.Create("booking.refund_requested",id,id,request));return Task.FromResult(r);}}
 public Task HandleRefundResult(EventEnvelope e){var p=e.Payload.Deserialize<RefundResult>(SagaEvents.Json)??throw new BusinessException(400,"INVALID_EVENT","Thiếu dữ liệu hoàn tiền.");lock(sync){if(inbox.Contains(e.EventId))return Task.CompletedTask;if(!bookings.TryGetValue(p.ReservationId,out var b)||b.R.Status is "EXPIRED" or "CANCELLED" or "REFUNDED"){inbox.Add(e.EventId);return Task.CompletedTask;}if(b.R.Status!="REFUND_PENDING"||b.R.PaymentId!=p.PaymentId||!refunds.TryGetValue(p.RefundId,out var r)||r.Amount!=p.Amount||r.ReservationId!=p.ReservationId)throw new BusinessException(409,"REFUND_CONFLICT","Yêu cầu hoàn không khớp.");bookings[p.ReservationId]=(b.R with{Status="REFUNDED",Version=b.R.Version+1},b.Channel);events.Add(SagaEvents.Create("booking.refunded",p.ReservationId,p.ReservationId,p));inbox.Add(e.EventId);return Task.CompletedTask;}}
}