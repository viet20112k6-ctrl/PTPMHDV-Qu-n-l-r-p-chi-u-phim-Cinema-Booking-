using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using DAL;
using Model;
public sealed class RefundEndpoints(IBookingRepository repo,BookingCatalog catalog,IHttpClientFactory clients,IConfiguration config){
 static Guid User(ClaimsPrincipal p)=>Guid.TryParse(p.FindFirstValue("sub"),out var id)?id:throw new BusinessException(401,"INVALID_TOKEN","JWT không hợp lệ.");
 async Task<bool> TicketRequest(string action,Guid id,RefundLock input){try{
  var key=config["Secrets:InternalService"];if(!SagaDispatcher.VerifySecret(key,key))throw new BusinessException(503,"INTERNAL_KEY_NOT_CONFIGURED","Chưa cấu hình khóa nội bộ.");
  using var req=new HttpRequestMessage(HttpMethod.Post,$"/internal/tickets/refunds/{id}/{action}"){Content=JsonContent.Create(input)};req.Headers.Add("X-Cinema-Internal",key!);
  using var response=await clients.CreateClient("ticket").SendAsync(req);
  if(response.StatusCode==System.Net.HttpStatusCode.Conflict)throw new BusinessException(409,"TICKET_NOT_REFUNDABLE","Vé không còn đủ điều kiện hoàn.");
  if(!response.IsSuccessStatusCode)throw new BusinessException(503,"TICKET_UNAVAILABLE","Dịch vụ vé chưa sẵn sàng.");
  return action=="check"?await response.Content.ReadFromJsonAsync<bool>():true;
 }catch(HttpRequestException){throw new BusinessException(503,"TICKET_UNAVAILABLE","Không kết nối được dịch vụ vé.");}catch(TaskCanceledException){throw new BusinessException(503,"TICKET_UNAVAILABLE","Dịch vụ vé phản hồi quá chậm.");}}
 async Task<Reservation> Confirmed(Guid user,Guid id){var r=await repo.Find(user,id)??throw new BusinessException(404,"BOOKING_NOT_FOUND","Không tìm thấy đơn của bạn.");if(r.Status!="CONFIRMED"||r.PaymentId is null)throw new BusinessException(409,"NOT_REFUNDABLE","Đơn không đủ điều kiện hoàn.");return r;}
 async Task<RefundQuote> Quote(Guid user,Guid id){
  var r=await Confirmed(user,id);var show=await catalog.Show(r.ShowtimeId);var q=RefundCalculator.Quote(r.Total,show.StartsAt,DateTimeOffset.UtcNow,await repo.Policy());if(q.Amount<=0)return q;
  if(!await TicketRequest("check",id,new(user,Guid.Empty,r.Items.Length)))return new RefundQuote(0,"Vé đã soát, bị khóa hoặc chưa phát hành.");return q;
 }
 async Task<Reservation> Request(Guid id,HttpContext ctx){
  var user=User(ctx.User);var key=ctx.Request.Headers["Idempotency-Key"].ToString();if(string.IsNullOrWhiteSpace(key)||key.Length>120)throw new BusinessException(400,"INVALID_KEY","Cần khóa chống lặp.");
  var prior=await repo.RefundByKey(user,id,key);if(prior is not null)return prior;
  var r=await Confirmed(user,id);var refundId=new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"refund|{user:N}|{key}")).AsSpan(0,16));var l=new RefundLock(user,refundId,r.Items.Length);
  var show=await catalog.Show(r.ShowtimeId);var quote=RefundCalculator.Quote(r.Total,show.StartsAt,DateTimeOffset.UtcNow,await repo.Policy());if(quote.Amount<=0){await TicketRequest("unlock",id,l);throw new BusinessException(409,"REFUND_CLOSED",quote.Reason);}
  await TicketRequest("lock",id,l);
  try{return await repo.RequestRefund(user,id,refundId,key,quote.Amount);}
  catch(BusinessException){await TicketRequest("unlock",id,l);throw;}
  // If database outcome is uncertain, keep the lock; retry with same idempotency key.
 }
 public static void Configure(WebApplicationBuilder b){b.Services.AddSingleton<RefundEndpoints>();b.Services.AddHttpClient("ticket",c=>{c.BaseAddress=new Uri(b.Configuration["Services:Ticket"]??"http://localhost:5107/");c.Timeout=TimeSpan.FromSeconds(5);});}
 public static void Map(WebApplication app){
  app.MapGet("/api/v1/refund-policy",async(IBookingRepository r)=>Results.Ok(await r.Policy()));
  app.MapPut("/api/v1/refund-policy",async(RefundPolicy p,IBookingRepository r)=>Results.Ok(await r.SavePolicy(RefundCalculator.Validate(p)))).RequireAuthorization(p=>p.RequireRole("ADMIN"));
  app.MapGet("/api/v1/bookings/{id:guid}/refund-quote",async(Guid id,HttpContext ctx,RefundEndpoints r)=>Results.Ok(await r.Quote(User(ctx.User),id))).RequireAuthorization();
  app.MapPost("/api/v1/bookings/{id:guid}/refund",async(Guid id,HttpContext ctx,RefundEndpoints r)=>Results.Ok(await r.Request(id,ctx))).RequireAuthorization();
 }
}