using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Net.Http.Headers;
using DAL;
using Model;
public sealed class ExchangeEndpoints(IBookingRepository repo,BookingEndpoints bookings,BookingCatalog catalog,IHttpClientFactory clients,IConfiguration config){
 static Guid User(ClaimsPrincipal p)=>Guid.TryParse(p.FindFirstValue("sub"),out var id)?id:throw new BusinessException(401,"INVALID_TOKEN","JWT không hợp lệ.");
 static BusinessException Invalid()=>new(400,"INVALID_EXCHANGE","Cần chọn số ghế tương ứng đơn cũ và khóa chống lặp.");
 async Task TicketLock(string action,Guid oldId,RefundLock l){
  var key=config["Secrets:InternalService"];if(!SagaDispatcher.VerifySecret(key,key))throw new BusinessException(503,"INTERNAL_KEY_NOT_CONFIGURED","Chưa cấu hình khóa nội bộ.");
  try{using var req=new HttpRequestMessage(HttpMethod.Post,$"/internal/tickets/refunds/{oldId}/{action}"){Content=JsonContent.Create(l)};req.Headers.Add("X-Cinema-Internal",key!);using var r=await clients.CreateClient("ticket").SendAsync(req);if(r.StatusCode==System.Net.HttpStatusCode.Conflict)throw new BusinessException(409,"TICKET_NOT_EXCHANGEABLE","Vé đã soát, hủy hoặc đang khóa.");if(!r.IsSuccessStatusCode)throw new BusinessException(503,"TICKET_UNAVAILABLE","Dịch vụ vé chưa sẵn sàng.");}
  catch(HttpRequestException){throw new BusinessException(503,"TICKET_UNAVAILABLE","Không kết nối được dịch vụ vé.");}
 }
 async Task<Payment> PaymentInfo(HttpContext ctx,Guid id){
  try{using var req=new HttpRequestMessage(HttpMethod.Get,$"/api/v1/payments/{id}");req.Headers.Authorization=AuthenticationHeaderValue.Parse(ctx.Request.Headers.Authorization!);using var response=await clients.CreateClient("payment").SendAsync(req);if(!response.IsSuccessStatusCode)throw new BusinessException(503,"PAYMENT_UNAVAILABLE","Không đọc được giao dịch cũ.");return await response.Content.ReadFromJsonAsync<Payment>()??throw new BusinessException(503,"PAYMENT_UNAVAILABLE","Không đọc được giao dịch cũ.");}catch(HttpRequestException){throw new BusinessException(503,"PAYMENT_UNAVAILABLE","Không kết nối được Payment.");}
 }
 async Task<Reservation> Request(Guid id,ExchangeInput input,HttpContext ctx){
  var user=User(ctx.User);var key=ctx.Request.Headers["Idempotency-Key"].ToString();var seats=(input.SeatIds??[]).OrderBy(s=>s).ToArray();
  if(string.IsNullOrWhiteSpace(key)||key.Length>120||input.ShowtimeId==Guid.Empty||seats.Length is <1 or >8||seats.Contains(Guid.Empty)||seats.Distinct().Count()!=seats.Length)throw Invalid();
  var hash=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{id:N}|{input.ShowtimeId:N}|{string.Join(',',seats)}|{input.MockSuccess}")));
  var prior=await repo.ExchangeByKey(user,id,key,hash);if(prior is not null)return await repo.Find(user,prior.NewReservationId)??throw Invalid();
  var old=await repo.Find(user,id)??throw new BusinessException(404,"BOOKING_NOT_FOUND","Không tìm thấy đơn cũ.");
  if(old.Status!="CONFIRMED"||old.PaymentId is null||old.Items.Length!=seats.Length)throw new BusinessException(409,"NOT_EXCHANGEABLE","Đơn cũ không đủ điều kiện đổi hoặc số ghế không khớp.");
  var show=await catalog.Show(old.ShowtimeId);var policy=await repo.Policy();
  if(show.StartsAt-DateTimeOffset.UtcNow<TimeSpan.FromHours(policy.PartialHours))throw new BusinessException(409,"EXCHANGE_CLOSED","Quá hạn đổi vé.");
  var paid=await PaymentInfo(ctx,old.PaymentId.Value);if(paid.Method!="MOCK"||paid.Status!="SUCCESS")throw new BusinessException(409,"EXCHANGE_METHOD","Đổi vé hiện hỗ trợ giao dịch MOCK đã thành công.");
  var exchangeId=new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"exchange|{user:N}|{key}")).AsSpan(0,16));
  var paymentId=new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"exchange-payment|{exchangeId:N}")).AsSpan(0,16));
  var newOrder=await bookings.ExchangeHold(new HoldInput(input.ShowtimeId,seats,"ONLINE"),"exchange-hold-"+exchangeId.ToString("N"),ctx.User);
  if(newOrder.Status!="HELD")throw new BusinessException(409,"EXCHANGE_CONFLICT","Giữ ghế mới không còn hiệu lực; tạo yêu cầu mới.");
  var l=new RefundLock(user,exchangeId,old.Items.Length,true);
  bool locked=false;
  try{
   await TicketLock("lock",id,l);locked=true;
   await repo.StartExchange(new ExchangeOrder(exchangeId,id,newOrder.Id,user,old.PaymentId.Value,paymentId,old.Total,newOrder.Total,policy.ExchangeFee,newOrder.Total-old.Total+policy.ExchangeFee,input.MockSuccess,"PENDING",newOrder.ExpiresAt),key,hash);
   return await repo.Find(user,newOrder.Id)??throw Invalid();
  }catch(BusinessException e) when(e.Status<500){if(locked)await TicketLock("unlock",id,l);await bookings.CancelExchangeHold(user,newOrder.Id);throw;}
  // Unknown database outcome: preserve both locks; retry same key so no sold seat is released prematurely.
 }
 public static void Configure(WebApplicationBuilder b){b.Services.AddSingleton<ExchangeEndpoints>();b.Services.AddHttpClient("payment",c=>{c.BaseAddress=new Uri(b.Configuration["Services:Payment"]??"http://localhost:5106/");c.Timeout=TimeSpan.FromSeconds(5);});}
 public static void Map(WebApplication app){
  app.MapPost("/api/v1/bookings/{id:guid}/exchange",async(Guid id,ExchangeInput input,HttpContext ctx,ExchangeEndpoints e)=>Results.Ok(await e.Request(id,input,ctx))).RequireAuthorization();
  app.MapGet("/api/v1/bookings/{id:guid}/exchange-status",async(Guid id,HttpContext ctx,IBookingRepository r)=>Results.Ok(await r.LatestExchange(User(ctx.User),id)??throw new BusinessException(404,"EXCHANGE_NOT_FOUND","Chưa có yêu cầu đổi vé."))).RequireAuthorization();
 }
}