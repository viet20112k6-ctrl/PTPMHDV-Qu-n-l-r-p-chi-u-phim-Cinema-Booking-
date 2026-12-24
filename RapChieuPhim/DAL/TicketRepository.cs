using Dapper;
using Model;
using Npgsql;
namespace DAL;
public interface ITicketRepository{
 Task Issue(EventEnvelope e,IReadOnlyList<Ticket> tickets);
 Task<Ticket?> Find(Guid user,Guid id);
 Task<IReadOnlyList<Ticket>> List(Guid user,Guid reservation);
 Task<Ticket?> FindAny(Guid id);Task<Ticket> CheckIn(Guid id,Guid staff,Guid? cinema,DateTimeOffset now);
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
}
public sealed class TestTicketRepository(TestEventBuffer events):ITicketRepository{
 readonly object sync=new();readonly Dictionary<Guid,Ticket> tickets=new();readonly HashSet<Guid> inbox=[];
 public Task Issue(EventEnvelope e,IReadOnlyList<Ticket> rows){lock(sync){if(!inbox.Add(e.EventId))return Task.CompletedTask;foreach(var t in rows){if(tickets.Values.Any(x=>x.BookingItemId==t.BookingItemId))continue;tickets.Add(t.Id,t);events.Add(SagaEvents.Create("ticket.issued",t.Id,t.ReservationId,new{ticketId=t.Id,t.ReservationId,t.SeatLabel,t.ShowtimeId,t.UserId}));}return Task.CompletedTask;}}
 public Task<Ticket?> Find(Guid user,Guid id){lock(sync)return Task.FromResult(tickets.TryGetValue(id,out var t)&&t.UserId==user?t:null);}
 public Task<Ticket?> FindAny(Guid id){lock(sync)return Task.FromResult(tickets.GetValueOrDefault(id));}
 public Task<IReadOnlyList<Ticket>> List(Guid user,Guid reservation){lock(sync)return Task.FromResult<IReadOnlyList<Ticket>>(tickets.Values.Where(t=>t.UserId==user&&t.ReservationId==reservation).OrderBy(t=>t.SeatLabel).ToArray());}
 public Task<Ticket> CheckIn(Guid id,Guid staff,Guid? cinema,DateTimeOffset now){lock(sync){if(!tickets.TryGetValue(id,out var t)||t.Status!="ISSUED"||(cinema is Guid c&&t.CinemaId!=c)||!CheckinWindow.Allows(t,now))throw new BusinessException(409,"TICKET_NOT_USABLE","Vé đã sử dụng, bị hủy hoặc ngoài giờ soát.");t=t with{Status="CHECKED_IN",CheckedInAt=now};tickets[id]=t;events.Add(SagaEvents.Create("ticket.checked_in",id,t.ReservationId,new{ticketId=id,t.ReservationId,t.Status,t.CheckedInAt,staffId=staff}));return Task.FromResult(t);}}
}