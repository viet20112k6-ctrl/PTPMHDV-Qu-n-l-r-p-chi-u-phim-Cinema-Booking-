using Dapper;
using Model;
using Npgsql;
using System.Text.Json;
namespace DAL;
public interface INotificationRepository{
 Task Enqueue(EventEnvelope e,TicketIssuedEvent ticket,string recipient);
 Task<IReadOnlyList<NotificationJob>> List();
 Task<bool> ProcessNext(Func<NotificationWork,Task> send);
}
public sealed class NotificationRepository(PostgresDatabase db):INotificationRepository{
 record JobRow(Guid Id,Guid ReservationId,string Status,int Attempts,DateTime CreatedAt){public NotificationJob Job()=>new(Id,ReservationId,Status,Attempts,new DateTimeOffset(DateTime.SpecifyKind(CreatedAt,DateTimeKind.Utc)));}
 record WorkRow(Guid Id,Guid EventId,Guid ReservationId,string Recipient,string Payload,int Attempts){public NotificationWork Work(){using var doc=JsonDocument.Parse(Payload);return new(Id,EventId,ReservationId,Recipient,doc.RootElement.GetProperty("ticketId").GetGuid(),Attempts);}}
 async Task<NpgsqlConnection> Open()=>db.Configured?await db.OpenAsync():throw new BusinessException(503,"DATABASE_NOT_CONFIGURED","Chưa cấu hình cơ sở dữ liệu thông báo.");
 public async Task Enqueue(EventEnvelope e,TicketIssuedEvent ticket,string recipient){
  await using var c=await Open();await using var tx=await c.BeginTransactionAsync();
  if(!await SagaOutbox.ClaimInbox(c,tx,e.EventId)){await tx.CommitAsync();return;}
  var payload=JsonSerializer.Serialize(ticket,SagaEvents.Json);
  await c.ExecuteAsync("INSERT INTO cong_viec_thong_bao(ma_su_kien,ma_don_dat_ve,nguoi_nhan,mau_thong_bao,noi_dung) VALUES(@EventId,@ReservationId,@recipient,'TICKET_EMAIL',CAST(@payload AS jsonb)) ON CONFLICT(ma_su_kien) DO NOTHING",new{e.EventId,ticket.ReservationId,recipient,payload},tx);await tx.CommitAsync();
 }
 public async Task<IReadOnlyList<NotificationJob>> List(){await using var c=await Open();return (await c.QueryAsync<JobRow>("SELECT ma AS Id,ma_don_dat_ve AS ReservationId,trang_thai AS Status,so_lan_thu AS Attempts,tao_luc AS CreatedAt FROM cong_viec_thong_bao ORDER BY tao_luc DESC LIMIT 500")).Select(x=>x.Job()).ToArray();}
 public async Task<bool> ProcessNext(Func<NotificationWork,Task> send){
  await using var c=await Open();await using var tx=await c.BeginTransactionAsync();
  var row=await c.QuerySingleOrDefaultAsync<WorkRow>("SELECT ma AS Id,ma_su_kien AS EventId,ma_don_dat_ve AS ReservationId,nguoi_nhan AS Recipient,noi_dung::text AS Payload,so_lan_thu AS Attempts FROM cong_viec_thong_bao WHERE trang_thai='PENDING' AND thu_lai_luc<=now() ORDER BY tao_luc LIMIT 1 FOR UPDATE SKIP LOCKED",transaction:tx);
  if(row is null){await tx.CommitAsync();return false;}
  try{await send(row.Work());await c.ExecuteAsync("UPDATE cong_viec_thong_bao SET trang_thai='SENT',gui_thanh_cong_luc=now(),so_lan_thu=so_lan_thu+1 WHERE ma=@Id",row,tx);}
  catch(Exception){var attempts=row.Attempts+1;var status=attempts>=5?"FAILED":"PENDING";var retry=DateTime.UtcNow.AddSeconds(Math.Min(300,Math.Pow(2,attempts)));await c.ExecuteAsync("UPDATE cong_viec_thong_bao SET trang_thai=@status,so_lan_thu=@attempts,thu_lai_luc=@retry WHERE ma=@Id",new{row.Id,status,attempts,retry},tx);}
  await tx.CommitAsync();return true;
 }
}
public sealed class TestNotificationRepository:INotificationRepository{
 readonly object sync=new();readonly Dictionary<Guid,(NotificationWork Work,NotificationJob Job,DateTimeOffset Retry)> jobs=new();readonly HashSet<Guid> events=[],inFlight=[];
 public Task Enqueue(EventEnvelope e,TicketIssuedEvent ticket,string recipient){lock(sync){if(!events.Add(e.EventId))return Task.CompletedTask;var id=Guid.NewGuid();jobs[id]=(new(id,e.EventId,ticket.ReservationId,recipient,ticket.TicketId,0),new(id,ticket.ReservationId,"PENDING",0,DateTimeOffset.UtcNow),DateTimeOffset.UtcNow);return Task.CompletedTask;}}
 public Task<IReadOnlyList<NotificationJob>> List(){lock(sync)return Task.FromResult<IReadOnlyList<NotificationJob>>(jobs.Values.Select(x=>x.Job).ToArray());}
 public async Task<bool> ProcessNext(Func<NotificationWork,Task> send){
  (NotificationWork Work,NotificationJob Job,DateTimeOffset Retry) row;lock(sync){row=jobs.Values.FirstOrDefault(x=>x.Job.Status=="PENDING"&&x.Retry<=DateTimeOffset.UtcNow&&!inFlight.Contains(x.Job.Id));if(row.Job is null)return false;inFlight.Add(row.Job.Id);}
  bool ok;try{await send(row.Work);ok=true;}catch{ok=false;}
  lock(sync){int attempts=row.Job.Attempts+1;var status=ok?"SENT":attempts>=5?"FAILED":"PENDING";jobs[row.Job.Id]=(row.Work with{Attempts=attempts},row.Job with{Status=status,Attempts=attempts},DateTimeOffset.UtcNow.AddSeconds(Math.Pow(2,attempts)));inFlight.Remove(row.Job.Id);}return true;
 }
}