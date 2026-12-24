using Dapper;
using System.Text.Json;
using Model;
using Npgsql;
namespace DAL;
public interface ITicketRepository{
 Task Issue(EventEnvelope e,IReadOnlyList<Ticket> tickets);
 Task<Ticket?> Find(Guid user,Guid id);
 Task<IReadOnlyList<Ticket>> List(Guid user,Guid reservation);
 Task<Ticket?> FindAny(Guid id);Task<Ticket> CheckIn(Guid id,Guid staff,Guid? cinema,DateTimeOffset now);Task<bool> Refundable(Guid reservation,Guid user,int count);Task LockRefund(Guid reservation,RefundLock request);Task UnlockRefund(Guid reservation,RefundLock request);Task CancelRefunded(EventEnvelope e);Task FinishExchange(EventEnvelope e);
}
public sealed class TicketRepository(PostgresDatabase db):ITicketRepository{
 const string Fields="ma AS Id,ma_don_dat_ve AS ReservationId,ma_chi_tiet_dat_ve AS BookingItemId,ma_suat_chieu AS ShowtimeId,ma_rap AS CinemaId,ma_ghe AS SeatId,ky_hieu_ghe AS SeatLabel,ma_chu_ve AS UserId,bat_dau_luc AS StartsAt,ket_thuc_luc AS EndsAt,chu_ky_qr AS QrSignature,trang_thai AS Status,soat_ve_luc AS CheckedInAt,ten_phim AS MovieTitle,ten_rap AS CinemaName,ten_phong AS RoomName";
 record Row(Guid Id,Guid ReservationId,Guid BookingItemId,Guid ShowtimeId,Guid CinemaId,Guid SeatId,string SeatLabel,Guid UserId,DateTime StartsAt,DateTime EndsAt,string QrSignature,string Status,DateTime? CheckedInAt,string MovieTitle,string CinemaName,string RoomName){
  public Ticket ToTicket()=>new(Id,ReservationId,BookingItemId,ShowtimeId,CinemaId,SeatId,SeatLabel,UserId,new DateTimeOffset(DateTime.SpecifyKind(StartsAt,DateTimeKind.Utc)),new DateTimeOffset(DateTime.SpecifyKind(EndsAt,DateTimeKind.Utc)),QrSignature,Status,CheckedInAt is DateTime t?new DateTimeOffset(DateTime.SpecifyKind(t,DateTimeKind.Utc)):null,MovieTitle,CinemaName,RoomName);
 }
 async Task<NpgsqlConnection> Open()=>db.Configured?await db.OpenAsync():throw new BusinessException(503,"DATABASE_NOT_CONFIGURED","Chưa cấu hình cơ sở dữ liệu vé.");
 public async Task Issue(EventEnvelope e,IReadOnlyList<Ticket> tickets){
  await using var c=await Open();await using var tx=await c.BeginTransactionAsync();
  if(!await SagaOutbox.ClaimInbox(c,tx,e.EventId)){await tx.CommitAsync();return;}
  foreach(var t in tickets){
   var inserted=await c.ExecuteAsync("INSERT INTO ve(ma,ma_don_dat_ve,ma_chi_tiet_dat_ve,ma_suat_chieu,ma_rap,ma_ghe,ky_hieu_ghe,ma_chu_ve,bat_dau_luc,ket_thuc_luc,chu_ky_qr,trang_thai,ten_phim,ten_rap,ten_phong) VALUES(@Id,@ReservationId,@BookingItemId,@ShowtimeId,@CinemaId,@SeatId,@SeatLabel,@UserId,@StartsAt,@EndsAt,@QrSignature,@Status,@MovieTitle,@CinemaName,@RoomName) ON CONFLICT(ma_chi_tiet_dat_ve) DO NOTHING",t,tx);
   if(inserted==1)await SagaOutbox.Write(c,tx,SagaEvents.Create("ticket.issued",t.Id,t.ReservationId,new{ticketId=t.Id,t.ReservationId,t.SeatLabel,t.ShowtimeId,t.UserId}));
  }await tx.CommitAsync();
 }
 public async Task<Ticket?> Find(Guid user,Guid id){await using var c=await Open();return (await c.QuerySingleOrDefaultAsync<Row>($"SELECT {Fields} FROM ve WHERE ma=@id AND ma_chu_ve=@user",new{id,user}))?.ToTicket();}
 public async Task<Ticket?> FindAny(Guid id){await using var c=await Open();return (await c.QuerySingleOrDefaultAsync<Row>($"SELECT {Fields} FROM ve WHERE ma=@id",new{id}))?.ToTicket();}
 public async Task<IReadOnlyList<Ticket>> List(Guid user,Guid reservation){await using var c=await Open();return (await c.QueryAsync<Row>($"SELECT {Fields} FROM ve WHERE ma_chu_ve=@user AND ma_don_dat_ve=@reservation ORDER BY ky_hieu_ghe",new{user,reservation})).Select(x=>x.ToTicket()).ToArray();}
 public async Task<Ticket> CheckIn(Guid id,Guid staff,Guid? cinema,DateTimeOffset now){
  await using var c=await Open();await using var tx=await c.BeginTransactionAsync();
  var row=await c.QuerySingleOrDefaultAsync<Row>($"UPDATE ve SET trang_thai='CHECKED_IN',soat_ve_luc=@now WHERE ma=@id AND trang_thai='ISSUED' AND (@cinema IS NULL OR ma_rap=@cinema) AND @now>=bat_dau_luc-interval '30 minutes' AND @now<=ket_thuc_luc RETURNING {Fields}",new{id,cinema,now},tx);
  if(row is null)throw new BusinessException(409,"TICKET_NOT_USABLE","Vé đã sử dụng, bị hủy hoặc ngoài giờ soát.");
  var t=row.ToTicket();
  await c.ExecuteAsync("INSERT INTO nhat_ky_soat_ve(ma_ve,ma_nhan_vien,soat_ve_luc) VALUES(@id,@staff,@now)",new{id,staff,now},tx);
  await SagaOutbox.Write(c,tx,SagaEvents.Create("ticket.checked_in",id,t.ReservationId,new{ticketId=id,t.ReservationId,t.Status,t.CheckedInAt,staffId=staff}));
  await tx.CommitAsync();return t;
 }
 public async Task<bool> Refundable(Guid reservation,Guid user,int count){await using var c=await Open();var rows=await c.QueryAsync<string>("SELECT trang_thai FROM ve WHERE ma_don_dat_ve=@reservation AND ma_chu_ve=@user",new{reservation,user});var status=rows.ToArray();return status.Length==count&&count>0&&status.All(s=>s=="ISSUED");}
 record LockRow(Guid Id,string Status,Guid? RefundId);
 public async Task LockRefund(Guid reservation,RefundLock request){
  await using var c=await Open();await using var tx=await c.BeginTransactionAsync();
  var field=request.Exchange?"ma_yeu_cau_doi_ve":"ma_yeu_cau_hoan_ve";var status=request.Exchange?"EXCHANGE_PENDING":"REFUND_PENDING";var rows=(await c.QueryAsync<LockRow>($"SELECT ma AS Id,trang_thai AS Status,{field} AS RefundId FROM ve WHERE ma_don_dat_ve=@reservation AND ma_chu_ve=@UserId ORDER BY ma FOR UPDATE",new{reservation,request.UserId},tx)).ToArray();
  if(rows.Length!=request.ExpectedCount||rows.Length==0||rows.Any(t=>t.Status!="ISSUED"&&!(t.Status==status&&t.RefundId==request.RefundId)))throw new BusinessException(409,"TICKET_NOT_REFUNDABLE","Vé đã dùng, đã hủy hoặc đang yêu cầu hoàn.");
  await c.ExecuteAsync($"UPDATE ve SET trang_thai=@status,{field}=@RefundId WHERE ma_don_dat_ve=@reservation AND ma_chu_ve=@UserId AND trang_thai='ISSUED'",new{reservation,request.UserId,request.RefundId,status},tx);await tx.CommitAsync();
 }
 public async Task UnlockRefund(Guid reservation,RefundLock request){await using var c=await Open();var field=request.Exchange?"ma_yeu_cau_doi_ve":"ma_yeu_cau_hoan_ve";var status=request.Exchange?"EXCHANGE_PENDING":"REFUND_PENDING";await c.ExecuteAsync($"UPDATE ve SET trang_thai='ISSUED',{field}=NULL WHERE ma_don_dat_ve=@reservation AND ma_chu_ve=@UserId AND {field}=@RefundId AND trang_thai=@status",new{reservation,request.UserId,request.RefundId,status});}
 public async Task CancelRefunded(EventEnvelope e){
  var p=e.Payload.Deserialize<RefundResult>(SagaEvents.Json)??throw new BusinessException(400,"INVALID_EVENT","Thiếu dữ liệu hoàn vé.");if(e.Type!="booking.refunded"||e.Version!=1||p.ReservationId!=e.AggregateId||p.RefundId==Guid.Empty)throw new BusinessException(400,"INVALID_EVENT","Sự kiện hoàn vé sai.");
  await using var c=await Open();await using var tx=await c.BeginTransactionAsync();if(!await SagaOutbox.ClaimInbox(c,tx,e.EventId)){await tx.CommitAsync();return;}
  var ids=(await c.QueryAsync<Guid>("UPDATE ve SET trang_thai='CANCELLED' WHERE ma_don_dat_ve=@ReservationId AND ma_yeu_cau_hoan_ve=@RefundId AND trang_thai='REFUND_PENDING' RETURNING ma",p,tx)).ToArray();
  foreach(var id in ids)await SagaOutbox.Write(c,tx,SagaEvents.Create("ticket.cancelled",id,p.ReservationId,new{ticketId=id,p.ReservationId,status="CANCELLED",p.RefundId}));await tx.CommitAsync();
 }
 public async Task FinishExchange(EventEnvelope e){
  var x=ExchangeEvents.Read(e);bool success=e.Type=="booking.exchanged";if(!success&&e.Type!="booking.exchange_failed")throw new BusinessException(400,"INVALID_EVENT","Sự kiện đổi vé sai.");
  await using var c=await Open();await using var tx=await c.BeginTransactionAsync();if(!await SagaOutbox.ClaimInbox(c,tx,e.EventId)){await tx.CommitAsync();return;}
  var status=success?"CANCELLED":"ISSUED";var ids=(await c.QueryAsync<Guid>("UPDATE ve SET trang_thai=@status,ma_yeu_cau_doi_ve=NULL WHERE ma_don_dat_ve=@OldReservationId AND ma_yeu_cau_doi_ve=@Id AND trang_thai='EXCHANGE_PENDING' RETURNING ma",new{x.OldReservationId,x.Id,status},tx)).ToArray();
  if(success)foreach(var id in ids)await SagaOutbox.Write(c,tx,SagaEvents.Create("ticket.cancelled",id,x.OldReservationId,new{ticketId=id,reservationId=x.OldReservationId,status="CANCELLED",exchangeId=x.Id}));await tx.CommitAsync();
 }
}
public sealed class TestTicketRepository(TestEventBuffer events):ITicketRepository{
 readonly object sync=new();readonly Dictionary<Guid,Ticket> tickets=new();readonly HashSet<Guid> inbox=[];readonly Dictionary<Guid,Guid> refundLocks=new();
 public Task Issue(EventEnvelope e,IReadOnlyList<Ticket> rows){lock(sync){if(!inbox.Add(e.EventId))return Task.CompletedTask;foreach(var t in rows){if(tickets.Values.Any(x=>x.BookingItemId==t.BookingItemId))continue;tickets.Add(t.Id,t);events.Add(SagaEvents.Create("ticket.issued",t.Id,t.ReservationId,new{ticketId=t.Id,t.ReservationId,t.SeatLabel,t.ShowtimeId,t.UserId}));}return Task.CompletedTask;}}
 public Task<Ticket?> Find(Guid user,Guid id){lock(sync)return Task.FromResult(tickets.TryGetValue(id,out var t)&&t.UserId==user?t:null);}
 public Task<Ticket?> FindAny(Guid id){lock(sync)return Task.FromResult(tickets.GetValueOrDefault(id));}
 public Task<IReadOnlyList<Ticket>> List(Guid user,Guid reservation){lock(sync)return Task.FromResult<IReadOnlyList<Ticket>>(tickets.Values.Where(t=>t.UserId==user&&t.ReservationId==reservation).OrderBy(t=>t.SeatLabel).ToArray());}
 public Task<Ticket> CheckIn(Guid id,Guid staff,Guid? cinema,DateTimeOffset now){lock(sync){if(!tickets.TryGetValue(id,out var t)||t.Status!="ISSUED"||(cinema is Guid c&&t.CinemaId!=c)||!CheckinWindow.Allows(t,now))throw new BusinessException(409,"TICKET_NOT_USABLE","Vé đã sử dụng, bị hủy hoặc ngoài giờ soát.");t=t with{Status="CHECKED_IN",CheckedInAt=now};tickets[id]=t;events.Add(SagaEvents.Create("ticket.checked_in",id,t.ReservationId,new{ticketId=id,t.ReservationId,t.Status,t.CheckedInAt,staffId=staff}));return Task.FromResult(t);}}
 public Task<bool> Refundable(Guid reservation,Guid user,int count){lock(sync){var rows=tickets.Values.Where(t=>t.ReservationId==reservation&&t.UserId==user).ToArray();return Task.FromResult(rows.Length==count&&count>0&&rows.All(t=>t.Status=="ISSUED"));}}
 public Task LockRefund(Guid reservation,RefundLock r){lock(sync){var status=r.Exchange?"EXCHANGE_PENDING":"REFUND_PENDING";var rows=tickets.Values.Where(t=>t.ReservationId==reservation&&t.UserId==r.UserId).ToArray();if(rows.Length!=r.ExpectedCount||rows.Length==0||rows.Any(t=>t.Status!="ISSUED"&&!(t.Status==status&&refundLocks.GetValueOrDefault(t.Id)==r.RefundId)))throw new BusinessException(409,"TICKET_NOT_REFUNDABLE","Vé không thể hoàn.");foreach(var t in rows){refundLocks[t.Id]=r.RefundId;tickets[t.Id]=t with{Status=status};}return Task.CompletedTask;}}
 public Task UnlockRefund(Guid reservation,RefundLock r){lock(sync){var status=r.Exchange?"EXCHANGE_PENDING":"REFUND_PENDING";foreach(var t in tickets.Values.Where(t=>t.ReservationId==reservation&&t.UserId==r.UserId&&t.Status==status&&refundLocks.GetValueOrDefault(t.Id)==r.RefundId).ToArray()){refundLocks.Remove(t.Id);tickets[t.Id]=t with{Status="ISSUED"};}return Task.CompletedTask;}}
 public Task CancelRefunded(EventEnvelope e){var p=e.Payload.Deserialize<RefundResult>(SagaEvents.Json)??throw new BusinessException(400,"INVALID_EVENT","Thiếu dữ liệu hoàn vé.");lock(sync){if(!inbox.Add(e.EventId))return Task.CompletedTask;foreach(var t in tickets.Values.Where(t=>t.ReservationId==p.ReservationId&&t.Status=="REFUND_PENDING"&&refundLocks.GetValueOrDefault(t.Id)==p.RefundId).ToArray()){tickets[t.Id]=t with{Status="CANCELLED"};events.Add(SagaEvents.Create("ticket.cancelled",t.Id,p.ReservationId,new{ticketId=t.Id,p.ReservationId,status="CANCELLED",p.RefundId}));}return Task.CompletedTask;}}
 public Task FinishExchange(EventEnvelope e){var x=ExchangeEvents.Read(e);lock(sync){if(!inbox.Add(e.EventId))return Task.CompletedTask;bool success=e.Type=="booking.exchanged";foreach(var t in tickets.Values.Where(t=>t.ReservationId==x.OldReservationId&&t.Status=="EXCHANGE_PENDING"&&refundLocks.GetValueOrDefault(t.Id)==x.Id).ToArray()){refundLocks.Remove(t.Id);tickets[t.Id]=t with{Status=success?"CANCELLED":"ISSUED"};if(success)events.Add(SagaEvents.Create("ticket.cancelled",t.Id,x.OldReservationId,new{ticketId=t.Id,reservationId=x.OldReservationId,status="CANCELLED",exchangeId=x.Id}));}return Task.CompletedTask;}}
}