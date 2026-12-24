using Dapper;
using Model;
using Npgsql;
using System.Text.Json;
namespace DAL;
public interface IPaymentRepository{
 Task<PaymentAccount?> Find(Guid id);Task<PaymentAccount?> ByKey(Guid user,string key);
 Task<PaymentAccount> Create(PaymentAccount account);Task<PaymentAccount> Complete(Guid id,string provider,string callback,bool success);Task HandleCompensation(EventEnvelope e);
}
public sealed class PaymentRepository(PostgresDatabase db):IPaymentRepository{
 const string Fields="ma AS Id,ma_don_dat_ve AS ReservationId,so_tien AS Amount,phuong_thuc AS Method,trang_thai AS Status,ma_nguoi_dung AS UserId,khoa_chong_xu_ly_lap AS IdempotencyKey,het_han_luc AS ExpiresAt";
 record Row(Guid Id,Guid ReservationId,decimal Amount,string Method,string Status,Guid UserId,string IdempotencyKey,DateTime? ExpiresAt){public PaymentAccount ToAccount()=>new(new(Id,ReservationId,Amount,Method,Status),UserId,IdempotencyKey,new DateTimeOffset(DateTime.SpecifyKind(ExpiresAt??DateTime.UnixEpoch,DateTimeKind.Utc)));}
 async Task<NpgsqlConnection> Open()=>db.Configured?await db.OpenAsync():throw new BusinessException(503,"DATABASE_NOT_CONFIGURED","Chưa cấu hình cơ sở dữ liệu thanh toán.");
 public async Task<PaymentAccount?> Find(Guid id){await using var c=await Open();return (await c.QuerySingleOrDefaultAsync<Row>($"SELECT {Fields} FROM thanh_toan WHERE ma=@id",new{id}))?.ToAccount();}
 public async Task<PaymentAccount?> ByKey(Guid user,string key){await using var c=await Open();return (await c.QuerySingleOrDefaultAsync<Row>($"SELECT {Fields} FROM thanh_toan WHERE ma_nguoi_dung=@user AND khoa_chong_xu_ly_lap=@key",new{user,key}))?.ToAccount();}
 public async Task<PaymentAccount> Create(PaymentAccount a){
  await using var c=await Open();
  try{return (await c.QuerySingleAsync<Row>($"INSERT INTO thanh_toan(ma,ma_don_dat_ve,ma_nguoi_dung,phuong_thuc,so_tien,trang_thai,khoa_chong_xu_ly_lap,het_han_luc) VALUES(@Id,@ReservationId,@UserId,@Method,@Amount,'PENDING',@IdempotencyKey,@ExpiresAt) RETURNING {Fields}",new{a.Payment.Id,a.Payment.ReservationId,a.UserId,a.Payment.Method,a.Payment.Amount,a.IdempotencyKey,a.ExpiresAt})).ToAccount();}
  catch(PostgresException e) when(e.SqlState==PostgresErrorCodes.UniqueViolation){var old=await ByKey(a.UserId,a.IdempotencyKey);if(old is not null){VerifySame(old,a);return old;}throw ActivePayment();}
 }
 public async Task<PaymentAccount> Complete(Guid id,string provider,string callback,bool success){
  await using var c=await Open();await using var tx=await c.BeginTransactionAsync();
  var row=await c.QuerySingleOrDefaultAsync<Row>($"SELECT {Fields} FROM thanh_toan WHERE ma=@id FOR UPDATE",new{id},tx)??throw Missing();
  var old=row.ToAccount();var oldCallback=await c.QuerySingleOrDefaultAsync<Guid?>("SELECT ma_thanh_toan FROM phan_hoi_thanh_toan WHERE nha_cung_cap=@provider AND ma_phan_hoi=@callback",new{provider,callback},tx);
  if(oldCallback is Guid existing&&existing!=id)throw Conflict();
  if(old.Payment.Status!="PENDING"){VerifyResult(old,success);await c.ExecuteAsync("INSERT INTO phan_hoi_thanh_toan(nha_cung_cap,ma_phan_hoi,ma_thanh_toan) VALUES(@provider,@callback,@id) ON CONFLICT DO NOTHING",new{provider,callback,id},tx);var owner=await c.QuerySingleAsync<Guid>("SELECT ma_thanh_toan FROM phan_hoi_thanh_toan WHERE nha_cung_cap=@provider AND ma_phan_hoi=@callback",new{provider,callback},tx);if(owner!=id)throw Conflict();await tx.CommitAsync();return old;}
  try{
   await c.ExecuteAsync("INSERT INTO phan_hoi_thanh_toan(nha_cung_cap,ma_phan_hoi,ma_thanh_toan) VALUES(@provider,@callback,@id) ON CONFLICT DO NOTHING",new{provider,callback,id},tx);
   var saved=await c.QuerySingleAsync<Guid>("SELECT ma_thanh_toan FROM phan_hoi_thanh_toan WHERE nha_cung_cap=@provider AND ma_phan_hoi=@callback",new{provider,callback},tx);if(saved!=id)throw Conflict();
   var status=old.ExpiresAt<=DateTimeOffset.UtcNow?"EXPIRED":success?"SUCCESS":"FAILED";
   var updated=(await c.QuerySingleAsync<Row>($"UPDATE thanh_toan SET trang_thai=@status,ma_giao_dich_nha_cung_cap=@transactionCode,hoan_tat_luc=now() WHERE ma=@id RETURNING {Fields}",new{id,status,transactionCode=provider+":"+callback},tx)).ToAccount();
   var payload=JsonSerializer.Serialize(new{paymentId=id,reservationId=updated.Payment.ReservationId,amount=updated.Payment.Amount,status=updated.Payment.Status});
   await c.ExecuteAsync("INSERT INTO su_kien_cho_gui(ma_su_kien,ma_doi_tuong,loai_su_kien,phien_ban,noi_dung,ma_tuong_quan) VALUES(@eventId,@id,@type,1,CAST(@payload AS jsonb),@reservationId)",new{eventId=Guid.NewGuid(),id,type=status=="SUCCESS"?"payment.succeeded":"payment.failed",payload,reservationId=updated.Payment.ReservationId},tx);
   await tx.CommitAsync();return updated;
  }catch(PostgresException e) when(e.SqlState==PostgresErrorCodes.UniqueViolation){throw Conflict();}
 }
 public async Task HandleCompensation(EventEnvelope e){
  var p=SagaEvents.Compensation(e);await using var c=await Open();await using var tx=await c.BeginTransactionAsync();
  if(!await SagaOutbox.ClaimInbox(c,tx,e.EventId)){await tx.CommitAsync();return;}
  var row=await c.QuerySingleOrDefaultAsync<Row>($"SELECT {Fields} FROM thanh_toan WHERE ma=@PaymentId FOR UPDATE",p,tx)??throw Missing();
  var a=row.ToAccount();if(a.Payment.ReservationId!=p.ReservationId||a.Payment.Amount!=p.Amount||a.Payment.Method!="MOCK")throw Conflict();
  if(a.Payment.Status=="SUCCESS"){
   await c.ExecuteAsync("UPDATE thanh_toan SET trang_thai='REFUNDED',hoan_tat_luc=now() WHERE ma=@PaymentId",p,tx);
   await SagaOutbox.Write(c,tx,SagaEvents.Create("payment.refunded",p.PaymentId,p.ReservationId,new{p.PaymentId,p.ReservationId,p.Amount,refundId=e.EventId,reason=p.Reason}));
  }else if(a.Payment.Status!="REFUNDED")throw Conflict();
  await tx.CommitAsync();
 }
 internal static BusinessException Missing()=>new(404,"PAYMENT_NOT_FOUND","Không tìm thấy thanh toán.");
 internal static BusinessException ActivePayment()=>new(409,"PAYMENT_EXISTS","Đơn đã có giao dịch chờ hoặc thành công.");
 internal static BusinessException Conflict()=>new(409,"PAYMENT_CONFLICT","Dữ liệu callback hoặc kết quả đã xử lý không khớp.");
 internal static void VerifySame(PaymentAccount a,PaymentAccount b){if(a.Payment.ReservationId!=b.Payment.ReservationId||a.Payment.Method!=b.Payment.Method)throw Conflict();}
 internal static void VerifyResult(PaymentAccount a,bool success){if((a.Payment.Status=="SUCCESS"&&!success)||(a.Payment.Status=="FAILED"&&success))throw Conflict();}
}
public sealed class TestPaymentRepository(TestEventBuffer events):IPaymentRepository{
 readonly object sync=new();readonly Dictionary<Guid,PaymentAccount> payments=new();readonly Dictionary<(Guid,string),Guid> keys=new();readonly Dictionary<(string,string),Guid> callbacks=new();readonly HashSet<Guid> inbox=[];
 public Task<PaymentAccount?> Find(Guid id){lock(sync)return Task.FromResult(payments.GetValueOrDefault(id));}
 public Task<PaymentAccount?> ByKey(Guid user,string key){lock(sync)return Task.FromResult(keys.TryGetValue((user,key),out var id)?payments[id]:null);}
 public Task<PaymentAccount> Create(PaymentAccount a){lock(sync){if(keys.TryGetValue((a.UserId,a.IdempotencyKey),out var id)){var old=payments[id];PaymentRepository.VerifySame(old,a);return Task.FromResult(old);}if(payments.Values.Any(x=>x.Payment.ReservationId==a.Payment.ReservationId&&x.Payment.Status is "PENDING" or "SUCCESS"))throw PaymentRepository.ActivePayment();payments.Add(a.Payment.Id,a);keys.Add((a.UserId,a.IdempotencyKey),a.Payment.Id);return Task.FromResult(a);}}
 public Task<PaymentAccount> Complete(Guid id,string provider,string callback,bool success){lock(sync){if(!payments.TryGetValue(id,out var a))throw PaymentRepository.Missing();if(callbacks.TryGetValue((provider,callback),out var other)&&other!=id)throw PaymentRepository.Conflict();if(a.Payment.Status!="PENDING"){PaymentRepository.VerifyResult(a,success);callbacks[(provider,callback)]=id;return Task.FromResult(a);}var status=a.ExpiresAt<=DateTimeOffset.UtcNow?"EXPIRED":success?"SUCCESS":"FAILED";a=a with{Payment=a.Payment with{Status=status}};callbacks[(provider,callback)]=id;payments[id]=a;events.Add(SagaEvents.Create(status=="SUCCESS"?"payment.succeeded":"payment.failed",id,a.Payment.ReservationId,new PaymentResultEvent(id,a.Payment.ReservationId,a.Payment.Amount,status)));return Task.FromResult(a);}}
 public Task HandleCompensation(EventEnvelope e){var p=SagaEvents.Compensation(e);lock(sync){if(inbox.Contains(e.EventId))return Task.CompletedTask;if(!payments.TryGetValue(p.PaymentId,out var a))throw PaymentRepository.Missing();if(a.Payment.ReservationId!=p.ReservationId||a.Payment.Amount!=p.Amount||a.Payment.Method!="MOCK")throw PaymentRepository.Conflict();if(a.Payment.Status=="SUCCESS"){payments[p.PaymentId]=a with{Payment=a.Payment with{Status="REFUNDED"}};events.Add(SagaEvents.Create("payment.refunded",p.PaymentId,p.ReservationId,new{p.PaymentId,p.ReservationId,p.Amount,refundId=e.EventId,reason=p.Reason}));}else if(a.Payment.Status!="REFUNDED")throw PaymentRepository.Conflict();inbox.Add(e.EventId);return Task.CompletedTask;}}
}