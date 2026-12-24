using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using DAL;
using Model;
public sealed class PaymentEndpoints(IPaymentRepository repo,IHttpClientFactory clients,IConfiguration config){
 public static void Configure(WebApplicationBuilder b,bool requireDb){
  AuthEndpoints.ConfigureJwt(b);b.Services.AddHttpClient("booking",c=>{c.BaseAddress=new Uri(b.Configuration["Services:Booking"]??"http://localhost:5105/");c.Timeout=TimeSpan.FromSeconds(5);});
  b.Services.AddSingleton<PaymentEndpoints>();
  if(b.Environment.IsDevelopment()&&b.Configuration.GetValue<bool>("Payment:UseMemoryForTests")&&!requireDb)b.Services.AddSingleton<IPaymentRepository,TestPaymentRepository>();else b.Services.AddSingleton<IPaymentRepository,PaymentRepository>();
 }
 static Guid User(ClaimsPrincipal p)=>Guid.TryParse(p.FindFirstValue("sub"),out var id)?id:throw new BusinessException(401,"INVALID_TOKEN","JWT không hợp lệ.");
 static BusinessException Missing()=>new(404,"PAYMENT_NOT_FOUND","Không tìm thấy thanh toán của bạn.");
 async Task<Reservation> Booking(HttpContext ctx,Guid id,Guid? payment=null){
  try{using var request=new HttpRequestMessage(payment.HasValue?HttpMethod.Post:HttpMethod.Get,payment.HasValue?$"/internal/bookings/{id}/payment-start":$"/api/v1/bookings/{id}");if(!AuthenticationHeaderValue.TryParse(ctx.Request.Headers.Authorization,out var auth))throw new BusinessException(401,"INVALID_TOKEN","Cần đăng nhập.");request.Headers.Authorization=auth;if(payment.HasValue){var key=config["Secrets:InternalService"];if(!SagaDispatcher.VerifySecret(key,key))throw new BusinessException(503,"INTERNAL_KEY_NOT_CONFIGURED","Chưa cấu hình khóa nội bộ.");request.Headers.Add("X-Cinema-Internal",key!);request.Content=JsonContent.Create(new PaymentStart(payment.Value));}
   using var result=await clients.CreateClient("booking").SendAsync(request);if(result.StatusCode==System.Net.HttpStatusCode.NotFound)throw new BusinessException(404,"BOOKING_NOT_FOUND","Không tìm thấy đơn của bạn.");if(result.StatusCode==System.Net.HttpStatusCode.Conflict)throw new BusinessException(409,"HOLD_EXPIRED","Đơn hết hạn hoặc đã chờ thanh toán.");if(!result.IsSuccessStatusCode)throw new BusinessException(503,"BOOKING_UNAVAILABLE","Dịch vụ đặt vé chưa sẵn sàng.");return await result.Content.ReadFromJsonAsync<Reservation>()??throw new BusinessException(503,"BOOKING_UNAVAILABLE","Không đọc được đơn.");
  }catch(HttpRequestException){throw new BusinessException(503,"BOOKING_UNAVAILABLE","Không kết nối được dịch vụ đặt vé.");}catch(TaskCanceledException){throw new BusinessException(503,"BOOKING_UNAVAILABLE","Dịch vụ đặt vé phản hồi quá chậm.");}
 }
 static void CheckHold(Reservation r){if(r.Status!="PENDING_PAYMENT"||r.ExpiresAt<=DateTimeOffset.UtcNow)throw new BusinessException(409,"HOLD_EXPIRED","Đơn không còn giữ ghế hợp lệ.");}
 async Task<Payment> Create(PaymentInput input,HttpContext ctx){
  var user=User(ctx.User);var key=ctx.Request.Headers["Idempotency-Key"].ToString();
  if(input.ReservationId==Guid.Empty||string.IsNullOrWhiteSpace(key)||key.Length>120||input.Method is not ("MOCK" or "CASH"))throw new BusinessException(400,"INVALID_PAYMENT","Chỉ hỗ trợ MOCK/CASH, cần khóa chống lặp.");
  if(input.Method=="CASH"&&!ctx.User.IsInRole("STAFF")&&!ctx.User.IsInRole("ADMIN"))throw new BusinessException(403,"FORBIDDEN","Chỉ nhân viên hoặc ADMIN được thu tiền mặt.");
  var prior=await repo.ByKey(user,key);
  if(prior is not null){if(prior.Payment.ReservationId!=input.ReservationId||prior.Payment.Method!=input.Method)throw new BusinessException(409,"IDEMPOTENCY_CONFLICT","Khóa chống lặp đã dùng cho đơn khác.");return prior.Payment;}
  var before=await Booking(ctx,input.ReservationId);if(input.Method=="CASH"&&before.Channel!="COUNTER")throw new BusinessException(400,"INVALID_CHANNEL","Chỉ thu tiền mặt cho đơn tại quầy.");
  var paymentId=new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"{user:N}|{key}")).AsSpan(0,16));var r=await Booking(ctx,input.ReservationId,paymentId);CheckHold(r);
  var a=new PaymentAccount(new(paymentId,r.Id,r.Total,input.Method!,"PENDING"),user,key,r.ExpiresAt);
  return (await repo.Create(a)).Payment;
 }
 async Task<PaymentAccount> Owned(Guid id,Guid user){var a=await repo.Find(id);return a is null||a.UserId!=user?throw Missing():a;}
 async Task<Payment> Mock(Guid id,MockResult result,HttpContext ctx){
  var a=await Owned(id,User(ctx.User));if(a.Payment.Method!="MOCK")throw new BusinessException(400,"INVALID_METHOD","Không phải thanh toán mô phỏng.");
  if(a.Payment.Status=="PENDING"&&result.Success)CheckHold(await Booking(ctx,a.Payment.ReservationId));
  return (await repo.Complete(id,"MOCK_UI","mock-"+id.ToString("N"),result.Success)).Payment;
 }
 async Task<Payment> Callback(PaymentCallback input){
  var key=config["Secrets:PaymentCallback"];
  if(Encoding.UTF8.GetByteCount(key??"")<32||key!.StartsWith("replace-",StringComparison.OrdinalIgnoreCase))throw new BusinessException(503,"CALLBACK_NOT_CONFIGURED","Chưa cấu hình khóa HMAC callback.");
  if(input.PaymentId==Guid.Empty||string.IsNullOrWhiteSpace(input.CallbackId)||input.CallbackId.Length>120||input.CallbackId.Any(c=>!char.IsAsciiLetterOrDigit(c)&&c!='-'&&c!='_')||input.Signature?.Length!=64)throw new BusinessException(400,"INVALID_CALLBACK","Dữ liệu callback không hợp lệ.");
  byte[] provided;try{provided=Convert.FromHexString(input.Signature);}catch(FormatException){throw new BusinessException(401,"INVALID_SIGNATURE","Chữ ký callback không hợp lệ.");}
  var canonical=$"{input.PaymentId:D}|{input.CallbackId}|{(input.Success?"true":"false")}";
  var expected=HMACSHA256.HashData(Encoding.UTF8.GetBytes(key),Encoding.UTF8.GetBytes(canonical));
  if(!CryptographicOperations.FixedTimeEquals(provided,expected))throw new BusinessException(401,"INVALID_SIGNATURE","Chữ ký callback không hợp lệ.");
  var a=await repo.Find(input.PaymentId)??throw Missing();if(a.Payment.Method!="MOCK")throw new BusinessException(400,"INVALID_METHOD","Chỉ hỗ trợ callback mô phỏng.");
  return (await repo.Complete(input.PaymentId,"MOCK_SIGNED",input.CallbackId,input.Success)).Payment;
 }
 async Task<Payment> Cash(Guid id,HttpContext ctx){
  if(!ctx.User.IsInRole("STAFF")&&!ctx.User.IsInRole("ADMIN"))throw new BusinessException(403,"FORBIDDEN","Chỉ nhân viên hoặc ADMIN được thu tiền mặt.");
  var a=await Owned(id,User(ctx.User));if(a.Payment.Method!="CASH")throw new BusinessException(400,"INVALID_METHOD","Không phải thanh toán tiền mặt.");
  if(a.Payment.Status=="PENDING"){var r=await Booking(ctx,a.Payment.ReservationId);CheckHold(r);if(r.Channel!="COUNTER"||r.PaymentId!=id)throw new BusinessException(409,"INVALID_CHANNEL","Đơn tại quầy không hợp lệ.");}
  return (await repo.Complete(id,"CASH_COUNTER","cash-"+id.ToString("N"),true)).Payment;
 }
 async Task<Invoice> ReadInvoice(Guid user,Guid id,bool byBooking)=>(byBooking?await repo.InvoiceByReservation(user,id):await repo.InvoiceById(user,id))??throw new BusinessException(404,"INVOICE_NOT_FOUND","Chưa có hóa đơn hoặc không thuộc tài khoản này.");
 public static void Map(WebApplication app){
  app.UseAuthentication();app.UseAuthorization();
  var g=app.MapGroup("/api/v1/payments");
  g.MapPost("",async(PaymentInput input,HttpContext ctx,PaymentEndpoints p)=>Results.Ok(await p.Create(input,ctx))).RequireAuthorization();
  g.MapGet("/{id:guid}",async(Guid id,HttpContext ctx,PaymentEndpoints p)=>Results.Ok((await p.Owned(id,User(ctx.User))).Payment)).RequireAuthorization();
  g.MapPost("/{id:guid}/mock-complete",async(Guid id,MockResult input,HttpContext ctx,PaymentEndpoints p)=>Results.Ok(await p.Mock(id,input,ctx))).RequireAuthorization();
  g.MapPost("/{id:guid}/cash-complete",async(Guid id,HttpContext ctx,PaymentEndpoints p)=>Results.Ok(await p.Cash(id,ctx))).RequireAuthorization(p=>p.RequireRole("STAFF","ADMIN"));
  app.MapGet("/api/v1/invoices/{id:guid}",async(Guid id,HttpContext ctx,PaymentEndpoints p)=>Results.Ok(await p.ReadInvoice(User(ctx.User),id,false))).RequireAuthorization();
  app.MapGet("/api/v1/invoices/by-reservation/{id:guid}",async(Guid id,HttpContext ctx,PaymentEndpoints p)=>Results.Ok(await p.ReadInvoice(User(ctx.User),id,true))).RequireAuthorization();
  g.MapGet("/refunds/by-reservation/{id:guid}",async(Guid id,HttpContext ctx,IPaymentRepository r)=>Results.Ok(await r.FindRefund(User(ctx.User),id)??throw Missing())).RequireAuthorization();
  g.MapPost("/refunds/{id:guid}/cash-complete",async(Guid id,HttpContext ctx,IPaymentRepository r)=>Results.Ok(await r.CompleteCashRefund(User(ctx.User),id))).RequireAuthorization(p=>p.RequireRole("STAFF","ADMIN"));
  g.MapPost("/callback",async(PaymentCallback input,PaymentEndpoints p)=>Results.Ok(await p.Callback(input)));
 }
}