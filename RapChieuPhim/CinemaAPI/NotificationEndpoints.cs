using System.Net.Mail;
using System.Net.Mime;
using System.Text.Json;
using DAL;
using Model;
public sealed class NotificationCatalog(IHttpClientFactory clients,IConfiguration config){
 async Task<HttpResponseMessage> Get(string service,string path){
  var key=config["Secrets:InternalService"];if(!SagaDispatcher.VerifySecret(key,key))throw new BusinessException(503,"INTERNAL_KEY_NOT_CONFIGURED","Chưa cấu hình khóa nội bộ.");
  using var request=new HttpRequestMessage(HttpMethod.Get,path);request.Headers.Add("X-Cinema-Internal",key!);
  var response=await clients.CreateClient(service).SendAsync(request);
  if(!response.IsSuccessStatusCode){response.Dispose();throw new BusinessException(503,"NOTIFICATION_SOURCE_UNAVAILABLE","Không lấy được dữ liệu gửi vé.");}return response;
 }
 public async Task<TicketRecipient> Recipient(Guid id){using var r=await Get("auth",$"/internal/users/{id}");return await r.Content.ReadFromJsonAsync<TicketRecipient>()??throw new BusinessException(503,"NOTIFICATION_SOURCE_UNAVAILABLE","Không lấy được email.");}
 public async Task<byte[]> Attachment(Guid id,string type){using var r=await Get("ticket",$"/internal/tickets/{id}/{type}");return await r.Content.ReadAsByteArrayAsync();}
}
public sealed class NotificationDelivery(NotificationCatalog catalog,IConfiguration config){
 public async Task Send(NotificationWork work){
  var host=config["Smtp:Host"];var port=config.GetValue("Smtp:Port",1025);var from=config["Smtp:From"]??"cinema@cinema.example";
  if(string.IsNullOrWhiteSpace(host)||!config.GetValue<bool>("Smtp:Enabled"))throw new BusinessException(503,"SMTP_NOT_CONFIGURED","SMTP chưa được bật.");
  // Demo SMTP defaults to MailHog/loopback; external SMTP is not enabled by this implementation.
  if(host is not ("mailhog" or "localhost" or "127.0.0.1" or "::1"))throw new BusinessException(503,"SMTP_DEMO_ONLY","Chỉ gửi qua MailHog/SMTP thử nghiệm cục bộ.");
  var pdf=await catalog.Attachment(work.TicketId,"pdf");var qr=await catalog.Attachment(work.TicketId,"qr");
  using var msg=new MailMessage(new MailAddress(from),new MailAddress(work.Recipient));
  msg.Subject="Cinema Booking - Vé xem phim";msg.Body=$"Vé của bạn đã được phát hành. Mã đơn: {work.ReservationId}. Vui lòng sử dụng QR đính kèm khi soát vé. Đây là thông báo từ môi trường mô phỏng.";
  msg.Headers.Add("Message-ID",$"<ticket-{work.EventId:N}@cinema.example>");
  msg.Attachments.Add(new Attachment(new MemoryStream(pdf),$"ve-{work.TicketId:N}.pdf",MediaTypeNames.Application.Pdf));msg.Attachments.Add(new Attachment(new MemoryStream(qr),$"qr-{work.TicketId:N}.png","image/png"));
  using var smtp=new SmtpClient(host,port){DeliveryMethod=SmtpDeliveryMethod.Network,EnableSsl=false,UseDefaultCredentials=false};
  using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(15));await smtp.SendMailAsync(msg,cts.Token);
 }
}
public sealed class NotificationWorker(INotificationRepository repo,NotificationDelivery delivery,ILogger<NotificationWorker> log):BackgroundService{
 protected override async Task ExecuteAsync(CancellationToken ct){await Task.Yield();while(!ct.IsCancellationRequested){try{if(!await repo.ProcessNext(delivery.Send))await Task.Delay(500,ct);}catch(OperationCanceledException)when(ct.IsCancellationRequested){break;}catch(Exception e){log.LogWarning(e,"Tạm lỗi xử lý hàng đợi gửi vé.");await Task.Delay(2000,ct);}}}
}
public sealed class NotificationHandler(INotificationRepository repo,NotificationCatalog catalog){
 public async Task Handle(EventEnvelope e){
  if(e.Type!="ticket.issued"||e.Version!=1||e.EventId==Guid.Empty)throw new BusinessException(400,"INVALID_EVENT","Sự kiện vé không hợp lệ.");
  var t=e.Payload.Deserialize<TicketIssuedEvent>(SagaEvents.Json)??throw new BusinessException(400,"INVALID_EVENT","Thiếu dữ liệu vé.");
  if(t.TicketId!=e.AggregateId||t.ReservationId!=e.CorrelationId||t.UserId==Guid.Empty)throw new BusinessException(400,"INVALID_EVENT","Dữ liệu vé không hợp lệ.");
  var r=await catalog.Recipient(t.UserId);if(!MailAddress.TryCreate(r.Email,out var a)||a.Address!=r.Email)throw new BusinessException(400,"INVALID_RECIPIENT","Email chủ vé không hợp lệ.");
  await repo.Enqueue(e,t,r.Email);
 }
}
public static class NotificationEndpoints{
 public static void Configure(WebApplicationBuilder b,bool requireDb){
  AuthEndpoints.ConfigureJwt(b);b.Services.AddHttpClient("auth",c=>{c.BaseAddress=new Uri(b.Configuration["Services:Auth"]??"http://localhost:5101/");c.Timeout=TimeSpan.FromSeconds(5);});b.Services.AddHttpClient("ticket",c=>{c.BaseAddress=new Uri(b.Configuration["Services:Ticket"]??"http://localhost:5107/");c.Timeout=TimeSpan.FromSeconds(5);});
  b.Services.AddSingleton<NotificationCatalog>();b.Services.AddSingleton<NotificationDelivery>();b.Services.AddSingleton<NotificationHandler>();
  if(b.Environment.IsDevelopment()&&b.Configuration.GetValue<bool>("Notification:UseMemoryForTests")&&!requireDb)b.Services.AddSingleton<INotificationRepository,TestNotificationRepository>();else b.Services.AddSingleton<INotificationRepository,NotificationRepository>();
  if(b.Configuration.GetValue<bool>("Smtp:Enabled"))b.Services.AddHostedService<NotificationWorker>();
 }
 public static void Map(WebApplication app){
  app.UseAuthentication();app.UseAuthorization();
  app.MapGet("/api/v1/notifications",async(INotificationRepository r)=>Results.Ok(await r.List())).RequireAuthorization(p=>p.RequireRole("ADMIN"));
 }
}