using Dapper;
using Model;
using Npgsql;
using System.Text.Json;
namespace DAL;
public interface IPaymentRepository{
 Task<PaymentAccount?> Find(Guid id);Task<PaymentAccount?> ByKey(Guid user,string key);
 Task<PaymentAccount> Create(PaymentAccount account);Task<PaymentAccount> Complete(Guid id,string provider,string callback,bool success);Task HandleCompensation(EventEnvelope e);Task HandleConfirmed(EventEnvelope e);Task<Invoice?> InvoiceById(Guid user,Guid id);Task<Invoice?> InvoiceByReservation(Guid user,Guid booking);Task HandleRefundRequest(EventEnvelope e);Task<RefundPayment?> FindRefund(Guid user,Guid reservation);Task<RefundPayment> CompleteCashRefund(Guid user,Guid refundId);Task SettleExchange(EventEnvelope e);Task CompensateExchange(EventEnvelope e);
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
  var a=row.ToAccount();if(a.Payment.ReservationId!=p.ReservationId||a.Payment.Amount!=p.Amount||a.Payment.Method is not ("MOCK" or "CASH"))throw Conflict();
  if(a.Payment.Status=="SUCCESS"&&a.Payment.Method=="CASH"){await c.ExecuteAsync("INSERT INTO hoan_tien(ma,ma_thanh_toan,ma_don_dat_ve,so_tien,trang_thai) VALUES(@refundId,@PaymentId,@ReservationId,@Amount,'PENDING') ON CONFLICT(ma_thanh_toan) DO NOTHING",new{refundId=e.EventId,p.PaymentId,p.ReservationId,p.Amount},tx);await c.ExecuteAsync("UPDATE thanh_toan SET trang_thai='REFUND_PENDING' WHERE ma=@PaymentId",p,tx);}
  else if(a.Payment.Status=="SUCCESS"){
   await c.ExecuteAsync("UPDATE thanh_toan SET trang_thai='REFUNDED',hoan_tat_luc=now() WHERE ma=@PaymentId",p,tx);
   await SagaOutbox.Write(c,tx,SagaEvents.Create("payment.refunded",p.PaymentId,p.ReservationId,new{p.PaymentId,p.ReservationId,p.Amount,refundId=e.EventId,reason=p.Reason}));
  }else if(a.Payment.Status is not ("REFUNDED" or "REFUND_PENDING"))throw Conflict();
  await tx.CommitAsync();
 }
 record InvoiceRow(Guid Id,Guid ReservationId,Guid PaymentId,decimal Total,DateTime IssuedAt){public Invoice ToInvoice()=>new(Id,ReservationId,PaymentId,Total,new DateTimeOffset(DateTime.SpecifyKind(IssuedAt,DateTimeKind.Utc)));}
 internal static ConfirmedBooking Confirmed(EventEnvelope e){
  if(e.Type!="booking.confirmed"||e.Version!=1||e.EventId==Guid.Empty)throw new BusinessException(400,"INVALID_EVENT","Sự kiện xác nhận đơn không hợp lệ.");
  var b=e.Payload.Deserialize<ConfirmedBooking>(SagaEvents.Json)??throw new BusinessException(400,"INVALID_EVENT","Thiếu thông tin đơn.");
  if(b.ReservationId!=e.AggregateId||b.ReservationId!=e.CorrelationId||b.PaymentId==Guid.Empty||b.UserId==Guid.Empty||b.Total<0)throw new BusinessException(400,"INVALID_EVENT","Thông tin hóa đơn không hợp lệ.");return b;
 }
 public async Task HandleConfirmed(EventEnvelope e){
  var b=Confirmed(e);await using var c=await Open();await using var tx=await c.BeginTransactionAsync();
  if(!await SagaOutbox.ClaimInbox(c,tx,e.EventId)){await tx.CommitAsync();return;}
  var p=await c.QuerySingleOrDefaultAsync<Row>($"SELECT {Fields} FROM thanh_toan WHERE ma=@PaymentId FOR UPDATE",b,tx)??throw Missing();
  var account=p.ToAccount();if(account.UserId!=b.UserId||account.Payment.ReservationId!=b.ReservationId||account.Payment.Amount!=b.Total||account.Payment.Status!="SUCCESS")throw Conflict();
  var invoice=await c.QuerySingleOrDefaultAsync<Guid?>("INSERT INTO hoa_don(ma_don_dat_ve,ma_thanh_toan,tong_tien) VALUES(@ReservationId,@PaymentId,@Total) ON CONFLICT(ma_don_dat_ve) DO NOTHING RETURNING ma",b,tx);
  if(invoice.HasValue)await SagaOutbox.Write(c,tx,SagaEvents.Create("invoice.issued",invoice.Value,b.ReservationId,new{invoiceId=invoice.Value,b.ReservationId,b.PaymentId,b.UserId,b.Total}));
  await tx.CommitAsync();
 }
 async Task<Invoice?> InvoiceQuery(Guid user,Guid id,bool byBooking){
  await using var c=await Open();string filter=byBooking?"h.ma_don_dat_ve=@id":"h.ma=@id";
  var row=await c.QuerySingleOrDefaultAsync<InvoiceRow>("SELECT h.ma AS Id,h.ma_don_dat_ve AS ReservationId,h.ma_thanh_toan AS PaymentId,h.tong_tien AS Total,h.phat_hanh_luc AS IssuedAt FROM hoa_don h JOIN thanh_toan t ON t.ma=h.ma_thanh_toan WHERE t.ma_nguoi_dung=@user AND "+filter,new{user,id});
  return row?.ToInvoice();
 }
 public Task<Invoice?> InvoiceById(Guid user,Guid id)=>InvoiceQuery(user,id,false);
 public Task<Invoice?> InvoiceByReservation(Guid user,Guid booking)=>InvoiceQuery(user,booking,true);
 internal static RefundRequested ReadRefund(EventEnvelope e){
  var r=e.Payload.Deserialize<RefundRequested>(SagaEvents.Json)??throw new BusinessException(400,"INVALID_EVENT","Thiếu yêu cầu hoàn tiền.");if(e.Type!="booking.refund_requested"||e.Version!=1||e.AggregateId!=r.ReservationId||e.CorrelationId!=r.ReservationId||r.RefundId==Guid.Empty||r.PaymentId==Guid.Empty||r.Amount<=0)throw new BusinessException(400,"INVALID_EVENT","Yêu cầu hoàn tiền không hợp lệ.");return r;
 }
 public async Task HandleRefundRequest(EventEnvelope e){
  var r=ReadRefund(e);await using var c=await Open();await using var tx=await c.BeginTransactionAsync();
  if(!await SagaOutbox.ClaimInbox(c,tx,e.EventId)){await tx.CommitAsync();return;}
  var p=await c.QuerySingleOrDefaultAsync<Row>($"SELECT {Fields} FROM thanh_toan WHERE ma=@PaymentId FOR UPDATE",r,tx)??throw Missing();
  var a=p.ToAccount();if(a.UserId!=r.UserId||a.Payment.ReservationId!=r.ReservationId||r.Amount>a.Payment.Amount||a.Payment.Method is not ("MOCK" or "CASH"))throw Conflict();
  var existing=await c.QuerySingleOrDefaultAsync<RefundPayment>("SELECT ma AS Id,ma_don_dat_ve AS ReservationId,ma_thanh_toan AS PaymentId,so_tien AS Amount,trang_thai AS Status FROM hoan_tien WHERE ma_thanh_toan=@PaymentId",r,tx);
  if(existing is not null){if(existing.Id!=r.RefundId||existing.Amount!=r.Amount)throw Conflict();await tx.CommitAsync();return;}
  if(a.Payment.Status!="SUCCESS")throw Conflict();var status=a.Payment.Method=="MOCK"?"SUCCESS":"PENDING";
  await c.ExecuteAsync("INSERT INTO hoan_tien(ma,ma_thanh_toan,ma_don_dat_ve,so_tien,trang_thai,hoan_tat_luc) VALUES(@RefundId,@PaymentId,@ReservationId,@Amount,@status,CASE WHEN @status='SUCCESS' THEN now() ELSE NULL END)",new{r.RefundId,r.PaymentId,r.ReservationId,r.Amount,status},tx);
  await c.ExecuteAsync("UPDATE thanh_toan SET trang_thai=@paymentStatus WHERE ma=@PaymentId",new{r.PaymentId,paymentStatus=status=="SUCCESS"?"REFUNDED":"REFUND_PENDING"},tx);
  if(status=="SUCCESS")await SagaOutbox.Write(c,tx,SagaEvents.Create("payment.refunded",r.PaymentId,r.ReservationId,new RefundResult(r.PaymentId,r.ReservationId,r.RefundId,r.Amount)));
  await tx.CommitAsync();
 }
 public async Task<RefundPayment?> FindRefund(Guid user,Guid reservation){await using var c=await Open();return await c.QuerySingleOrDefaultAsync<RefundPayment>("SELECT h.ma AS Id,h.ma_don_dat_ve AS ReservationId,h.ma_thanh_toan AS PaymentId,h.so_tien AS Amount,h.trang_thai AS Status FROM hoan_tien h JOIN thanh_toan t ON t.ma=h.ma_thanh_toan WHERE h.ma_don_dat_ve=@reservation AND t.ma_nguoi_dung=@user",new{user,reservation});}
 public async Task<RefundPayment> CompleteCashRefund(Guid user,Guid refundId){
  await using var c=await Open();await using var tx=await c.BeginTransactionAsync();
  var r=await c.QuerySingleOrDefaultAsync<RefundPayment>("SELECT h.ma AS Id,h.ma_don_dat_ve AS ReservationId,h.ma_thanh_toan AS PaymentId,h.so_tien AS Amount,h.trang_thai AS Status FROM hoan_tien h JOIN thanh_toan t ON t.ma=h.ma_thanh_toan WHERE h.ma=@refundId AND t.ma_nguoi_dung=@user AND t.phuong_thuc='CASH' FOR UPDATE OF h,t",new{refundId,user},tx)??throw Missing();
  if(r.Status=="SUCCESS"){await tx.CommitAsync();return r;}if(r.Status!="PENDING")throw Conflict();
  await c.ExecuteAsync("UPDATE hoan_tien SET trang_thai='SUCCESS',hoan_tat_luc=now() WHERE ma=@refundId",new{refundId},tx);await c.ExecuteAsync("UPDATE thanh_toan SET trang_thai='REFUNDED' WHERE ma=@PaymentId",r,tx);
  await SagaOutbox.Write(c,tx,SagaEvents.Create("payment.refunded",r.PaymentId,r.ReservationId,new RefundResult(r.PaymentId,r.ReservationId,r.Id,r.Amount)));await tx.CommitAsync();return r with{Status="SUCCESS"};
 }
 public async Task SettleExchange(EventEnvelope e){
  var x=ExchangeEvents.Read(e);if(e.Type!="booking.exchange_requested")throw Conflict();
  await using var c=await Open();await using var tx=await c.BeginTransactionAsync();if(!await SagaOutbox.ClaimInbox(c,tx,e.EventId)){await tx.CommitAsync();return;}
  var old=(await c.QuerySingleOrDefaultAsync<Row>($"SELECT {Fields} FROM thanh_toan WHERE ma=@OldPaymentId FOR UPDATE",x,tx))?.ToAccount()??throw Missing();
  if(old.Payment.ReservationId!=x.OldReservationId||old.UserId!=x.UserId||old.Payment.Amount!=x.OldTotal||old.Payment.Method!="MOCK"||old.Payment.Status!="SUCCESS")throw Conflict();
  var existing=await c.QuerySingleOrDefaultAsync<string>("SELECT trang_thai FROM giao_dich_doi_ve WHERE ma=@Id FOR UPDATE",x,tx);
  if(existing is not null){await tx.CommitAsync();return;}
  string status=x.MockSuccess&&x.ExpiresAt>DateTimeOffset.UtcNow?"SUCCESS":"FAILED";
  await c.ExecuteAsync("INSERT INTO giao_dich_doi_ve(ma,ma_thanh_toan_cu,ma_thanh_toan_moi,ma_don_moi,chenh_lech,phi_doi,trang_thai) VALUES(@Id,@OldPaymentId,@NewPaymentId,@NewReservationId,@Difference,@Fee,@status)",new{x.Id,x.OldPaymentId,x.NewPaymentId,x.NewReservationId,x.Difference,x.Fee,status},tx);
  if(status=="SUCCESS")await c.ExecuteAsync("INSERT INTO thanh_toan(ma,ma_don_dat_ve,ma_nguoi_dung,phuong_thuc,so_tien,trang_thai,khoa_chong_xu_ly_lap,het_han_luc,hoan_tat_luc) VALUES(@NewPaymentId,@NewReservationId,@UserId,'MOCK',@NewTotal,'SUCCESS',@key,@ExpiresAt,now())",new{x.NewPaymentId,x.NewReservationId,x.UserId,x.NewTotal,key="exchange-"+x.Id.ToString("N"),x.ExpiresAt},tx);
  await SagaOutbox.Write(c,tx,SagaEvents.Create("payment.exchange_settled",x.NewPaymentId,x.Id,x with{Status=status}));await tx.CommitAsync();
 }
 public async Task CompensateExchange(EventEnvelope e){
  var x=ExchangeEvents.Read(e);if(e.Type!="booking.exchange_failed")throw Conflict();
  await using var c=await Open();await using var tx=await c.BeginTransactionAsync();if(!await SagaOutbox.ClaimInbox(c,tx,e.EventId)){await tx.CommitAsync();return;}
  var old=await c.QuerySingleOrDefaultAsync<string>("SELECT trang_thai FROM giao_dich_doi_ve WHERE ma=@Id FOR UPDATE",x,tx);
  if(old=="SUCCESS"){await c.ExecuteAsync("UPDATE giao_dich_doi_ve SET trang_thai='COMPENSATED' WHERE ma=@Id; UPDATE thanh_toan SET trang_thai='REFUNDED' WHERE ma=@NewPaymentId AND trang_thai='SUCCESS'",x,tx);}
  else if(old is null)await c.ExecuteAsync("INSERT INTO giao_dich_doi_ve(ma,ma_thanh_toan_cu,ma_thanh_toan_moi,ma_don_moi,chenh_lech,phi_doi,trang_thai) VALUES(@Id,@OldPaymentId,@NewPaymentId,@NewReservationId,@Difference,@Fee,'FAILED')",x,tx);
  await tx.CommitAsync();
 }
 internal static BusinessException Missing()=>new(404,"PAYMENT_NOT_FOUND","Không tìm thấy thanh toán.");
 internal static BusinessException ActivePayment()=>new(409,"PAYMENT_EXISTS","Đơn đã có giao dịch chờ hoặc thành công.");
 internal static BusinessException Conflict()=>new(409,"PAYMENT_CONFLICT","Dữ liệu callback hoặc kết quả đã xử lý không khớp.");
 internal static void VerifySame(PaymentAccount a,PaymentAccount b){if(a.Payment.ReservationId!=b.Payment.ReservationId||a.Payment.Method!=b.Payment.Method)throw Conflict();}
 internal static void VerifyResult(PaymentAccount a,bool success){if((a.Payment.Status=="SUCCESS"&&!success)||(a.Payment.Status=="FAILED"&&success))throw Conflict();}
}
public sealed class TestPaymentRepository(TestEventBuffer events):IPaymentRepository{
 readonly object sync=new();readonly Dictionary<Guid,PaymentAccount> payments=new();readonly Dictionary<(Guid,string),Guid> keys=new();readonly Dictionary<(string,string),Guid> callbacks=new();readonly HashSet<Guid> inbox=[];readonly Dictionary<Guid,Invoice> invoices=new();readonly Dictionary<Guid,RefundPayment> refunds=new();readonly Dictionary<Guid,string> exchangeSettlements=new();
 public Task<PaymentAccount?> Find(Guid id){lock(sync)return Task.FromResult(payments.GetValueOrDefault(id));}
 public Task<PaymentAccount?> ByKey(Guid user,string key){lock(sync)return Task.FromResult(keys.TryGetValue((user,key),out var id)?payments[id]:null);}
 public Task<PaymentAccount> Create(PaymentAccount a){lock(sync){if(keys.TryGetValue((a.UserId,a.IdempotencyKey),out var id)){var old=payments[id];PaymentRepository.VerifySame(old,a);return Task.FromResult(old);}if(payments.Values.Any(x=>x.Payment.ReservationId==a.Payment.ReservationId&&x.Payment.Status is "PENDING" or "SUCCESS"))throw PaymentRepository.ActivePayment();payments.Add(a.Payment.Id,a);keys.Add((a.UserId,a.IdempotencyKey),a.Payment.Id);return Task.FromResult(a);}}
 public Task<PaymentAccount> Complete(Guid id,string provider,string callback,bool success){lock(sync){if(!payments.TryGetValue(id,out var a))throw PaymentRepository.Missing();if(callbacks.TryGetValue((provider,callback),out var other)&&other!=id)throw PaymentRepository.Conflict();if(a.Payment.Status!="PENDING"){PaymentRepository.VerifyResult(a,success);callbacks[(provider,callback)]=id;return Task.FromResult(a);}var status=a.ExpiresAt<=DateTimeOffset.UtcNow?"EXPIRED":success?"SUCCESS":"FAILED";a=a with{Payment=a.Payment with{Status=status}};callbacks[(provider,callback)]=id;payments[id]=a;events.Add(SagaEvents.Create(status=="SUCCESS"?"payment.succeeded":"payment.failed",id,a.Payment.ReservationId,new PaymentResultEvent(id,a.Payment.ReservationId,a.Payment.Amount,status)));return Task.FromResult(a);}}
 public Task HandleCompensation(EventEnvelope e){var p=SagaEvents.Compensation(e);lock(sync){if(inbox.Contains(e.EventId))return Task.CompletedTask;if(!payments.TryGetValue(p.PaymentId,out var a))throw PaymentRepository.Missing();if(a.Payment.ReservationId!=p.ReservationId||a.Payment.Amount!=p.Amount||a.Payment.Method is not ("MOCK" or "CASH"))throw PaymentRepository.Conflict();if(a.Payment.Status=="SUCCESS"&&a.Payment.Method=="CASH"){refunds.TryAdd(e.EventId,new RefundPayment(e.EventId,p.ReservationId,p.PaymentId,p.Amount,"PENDING"));payments[p.PaymentId]=a with{Payment=a.Payment with{Status="REFUND_PENDING"}};}else if(a.Payment.Status=="SUCCESS"){payments[p.PaymentId]=a with{Payment=a.Payment with{Status="REFUNDED"}};events.Add(SagaEvents.Create("payment.refunded",p.PaymentId,p.ReservationId,new{p.PaymentId,p.ReservationId,p.Amount,refundId=e.EventId,reason=p.Reason}));}else if(a.Payment.Status is not ("REFUNDED" or "REFUND_PENDING"))throw PaymentRepository.Conflict();inbox.Add(e.EventId);return Task.CompletedTask;}}
 public Task HandleConfirmed(EventEnvelope e){var b=PaymentRepository.Confirmed(e);lock(sync){if(inbox.Contains(e.EventId))return Task.CompletedTask;if(!payments.TryGetValue(b.PaymentId,out var a)||a.UserId!=b.UserId||a.Payment.ReservationId!=b.ReservationId||a.Payment.Amount!=b.Total||a.Payment.Status!="SUCCESS")throw PaymentRepository.Conflict();if(!invoices.ContainsKey(b.ReservationId)){var i=new Invoice(Guid.NewGuid(),b.ReservationId,b.PaymentId,b.Total,DateTimeOffset.UtcNow);invoices.Add(b.ReservationId,i);events.Add(SagaEvents.Create("invoice.issued",i.Id,i.ReservationId,new{invoiceId=i.Id,i.ReservationId,i.PaymentId,b.UserId,i.Total}));}inbox.Add(e.EventId);return Task.CompletedTask;}}
 public Task<Invoice?> InvoiceById(Guid user,Guid id){lock(sync)return Task.FromResult(invoices.Values.FirstOrDefault(i=>i.Id==id&&payments[i.PaymentId].UserId==user));}
 public Task<Invoice?> InvoiceByReservation(Guid user,Guid booking){lock(sync)return Task.FromResult(invoices.TryGetValue(booking,out var i)&&payments[i.PaymentId].UserId==user?i:null);}
 public Task HandleRefundRequest(EventEnvelope e){var r=PaymentRepository.ReadRefund(e);lock(sync){if(inbox.Contains(e.EventId))return Task.CompletedTask;if(!payments.TryGetValue(r.PaymentId,out var p)||p.UserId!=r.UserId||p.Payment.ReservationId!=r.ReservationId||r.Amount>p.Payment.Amount||p.Payment.Method is not ("MOCK" or "CASH"))throw PaymentRepository.Conflict();var existing=refunds.Values.FirstOrDefault(x=>x.PaymentId==r.PaymentId);if(existing is not null){if(existing.Id!=r.RefundId||existing.Amount!=r.Amount)throw PaymentRepository.Conflict();inbox.Add(e.EventId);return Task.CompletedTask;}if(p.Payment.Status!="SUCCESS")throw PaymentRepository.Conflict();var status=p.Payment.Method=="MOCK"?"SUCCESS":"PENDING";refunds.Add(r.RefundId,new RefundPayment(r.RefundId,r.ReservationId,r.PaymentId,r.Amount,status));payments[r.PaymentId]=p with{Payment=p.Payment with{Status=status=="SUCCESS"?"REFUNDED":"REFUND_PENDING"}};if(status=="SUCCESS")events.Add(SagaEvents.Create("payment.refunded",r.PaymentId,r.ReservationId,new RefundResult(r.PaymentId,r.ReservationId,r.RefundId,r.Amount)));inbox.Add(e.EventId);return Task.CompletedTask;}}
 public Task<RefundPayment?> FindRefund(Guid user,Guid reservation){lock(sync)return Task.FromResult(refunds.Values.FirstOrDefault(r=>r.ReservationId==reservation&&payments[r.PaymentId].UserId==user));}
 public Task<RefundPayment> CompleteCashRefund(Guid user,Guid refundId){lock(sync){if(!refunds.TryGetValue(refundId,out var r)||!payments.TryGetValue(r.PaymentId,out var p)||p.UserId!=user||p.Payment.Method!="CASH")throw PaymentRepository.Missing();if(r.Status=="SUCCESS")return Task.FromResult(r);if(r.Status!="PENDING")throw PaymentRepository.Conflict();r=r with{Status="SUCCESS"};refunds[refundId]=r;payments[r.PaymentId]=p with{Payment=p.Payment with{Status="REFUNDED"}};events.Add(SagaEvents.Create("payment.refunded",r.PaymentId,r.ReservationId,new RefundResult(r.PaymentId,r.ReservationId,r.Id,r.Amount)));return Task.FromResult(r);}}
 public Task SettleExchange(EventEnvelope e){var x=ExchangeEvents.Read(e);lock(sync){if(inbox.Contains(e.EventId))return Task.CompletedTask;if(!payments.TryGetValue(x.OldPaymentId,out var old)||old.UserId!=x.UserId||old.Payment.ReservationId!=x.OldReservationId||old.Payment.Amount!=x.OldTotal||old.Payment.Method!="MOCK"||old.Payment.Status!="SUCCESS")throw PaymentRepository.Conflict();if(exchangeSettlements.ContainsKey(x.Id)){inbox.Add(e.EventId);return Task.CompletedTask;}string status=x.MockSuccess&&x.ExpiresAt>DateTimeOffset.UtcNow?"SUCCESS":"FAILED";exchangeSettlements.Add(x.Id,status);if(status=="SUCCESS"){var a=new PaymentAccount(new Payment(x.NewPaymentId,x.NewReservationId,x.NewTotal,"MOCK","SUCCESS"),x.UserId,"exchange-"+x.Id.ToString("N"),x.ExpiresAt);payments.Add(a.Payment.Id,a);keys.Add((a.UserId,a.IdempotencyKey),a.Payment.Id);}events.Add(SagaEvents.Create("payment.exchange_settled",x.NewPaymentId,x.Id,x with{Status=status}));inbox.Add(e.EventId);return Task.CompletedTask;}}
 public Task CompensateExchange(EventEnvelope e){var x=ExchangeEvents.Read(e);lock(sync){if(!inbox.Add(e.EventId))return Task.CompletedTask;if(exchangeSettlements.GetValueOrDefault(x.Id)=="SUCCESS"){exchangeSettlements[x.Id]="COMPENSATED";if(payments.TryGetValue(x.NewPaymentId,out var p))payments[x.NewPaymentId]=p with{Payment=p.Payment with{Status="REFUNDED"}};}else exchangeSettlements.TryAdd(x.Id,"FAILED");return Task.CompletedTask;}}
}