using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DAL;
using Model;
using QRCoder;
public sealed class TicketSigning(IConfiguration config){
 string Key(){var k=config["Secrets:TicketQr"];if(!SagaDispatcher.VerifySecret(k,k))throw new BusinessException(503,"QR_NOT_CONFIGURED","Chưa cấu hình khóa ký QR.");return k!;}
 public string Sign(Ticket t){var text=$"v1|{t.Id:N}|{t.ReservationId:N}|{t.ShowtimeId:N}|{t.SeatId:N}|{t.UserId:N}|{t.CinemaId:N}";return Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(Key()),Encoding.UTF8.GetBytes(text))).ToLowerInvariant();}
 public bool Valid(Ticket t,string signature){if(signature.Length!=64)return false;try{return CryptographicOperations.FixedTimeEquals(Convert.FromHexString(Sign(t)),Convert.FromHexString(signature))&&CryptographicOperations.FixedTimeEquals(Convert.FromHexString(t.QrSignature),Convert.FromHexString(signature));}catch(FormatException){return false;}}
}
public sealed class TicketIssuer(ITicketRepository repo,IHttpClientFactory clients,TicketSigning signer){
 async Task<T> Fetch<T>(string client,string path){try{var r=await clients.CreateClient(client).GetFromJsonAsync<T>(path);return r??throw new BusinessException(503,"CATALOG_UNAVAILABLE","Không đọc được danh mục vé.");}catch(HttpRequestException){throw new BusinessException(503,"CATALOG_UNAVAILABLE","Không kết nối được danh mục vé.");}}
 public async Task Issue(EventEnvelope e){
  if(e.Type!="booking.confirmed"||e.Version!=1||e.EventId==Guid.Empty)throw new BusinessException(400,"INVALID_EVENT","Sự kiện xác nhận không hợp lệ.");
  var b=e.Payload.Deserialize<ConfirmedBooking>(SagaEvents.Json)??throw new BusinessException(400,"INVALID_EVENT","Thiếu đơn xác nhận.");
  if(b.ReservationId!=e.AggregateId||b.ReservationId!=e.CorrelationId||b.UserId==Guid.Empty||b.Items is not {Length:>0 and <=8}||b.Items.Any(i=>i.Id==Guid.Empty||i.SeatId==Guid.Empty)||b.Items.Select(i=>i.Id).Distinct().Count()!=b.Items.Length)throw new BusinessException(400,"INVALID_EVENT","Chi tiết vé không hợp lệ.");
  // Use the confirmed event plus catalog snapshots; a retired movie does not prevent ticket issuance.
  var show=await Fetch<Showtime>("showtime",$"/api/v1/showtimes/{b.ShowtimeId}");
  var room=(await Fetch<Auditorium[]>("cinema","/api/v1/auditoriums")).FirstOrDefault(x=>x.Id==show.AuditoriumId)??throw new BusinessException(503,"CATALOG_UNAVAILABLE","Không tìm thấy phòng.");
  var cinema=(await Fetch<Cinema[]>("cinema","/api/v1/cinemas")).FirstOrDefault(x=>x.Id==room.CinemaId)??throw new BusinessException(503,"CATALOG_UNAVAILABLE","Không tìm thấy rạp.");
  var movies=await Fetch<Movie[]>("movie","/api/v1/movies");var title=movies.FirstOrDefault(x=>x.Id==show.MovieId)?.Title??show.MovieId.ToString();
  var tickets=b.Items.Select(i=>{
   var t=new Ticket(Guid.NewGuid(),b.ReservationId,i.Id,b.ShowtimeId,cinema.Id,i.SeatId,i.Label,b.UserId,show.StartsAt,show.EndsAt,"","ISSUED",null,title,cinema.Name,room.Name);
   return t with{QrSignature=signer.Sign(t)};
  }).ToArray();
  await repo.Issue(e,tickets);
 }
}
public static class TicketDocument {
 public static byte[] Qr(Ticket t){using var generator=new QRCodeGenerator();using var data=generator.CreateQrCode(t.QrToken,QRCodeGenerator.ECCLevel.Q);using var qr=new PngByteQRCode(data);return qr.GetGraphic(8);}
 static string Ascii(string s)=>new string(s.Normalize(NormalizationForm.FormD).Where(c=>CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark).Select(c=>c=='đ'?'d':c=='Đ'?'D':c<' '||c>'~'?'?':c).ToArray()).Normalize(NormalizationForm.FormC);
 static string Escape(string s){var slash=((char)92).ToString();return Ascii(s).Replace(slash,slash+slash).Replace("(",slash+"(").Replace(")",slash+")");}
 // Self-contained PDF with vector QR (standard Helvetica for unaccented Vietnamese text).
 public static byte[] Pdf(Ticket t){
  using var g=new QRCodeGenerator();using var data=g.CreateQrCode(t.QrToken,QRCodeGenerator.ECCLevel.Q);
  var m=data.ModuleMatrix;int size=m.Count;double scale=160.0/size;
  var sb=new StringBuilder("0 0 0 rg\n");
  void Text(int x,int y,int font,string text)=>sb.Append(CultureInfo.InvariantCulture,$"BT /F1 {font} Tf {x} {y} Td ({Escape(text)}) Tj ET\n");
  Text(30,490,17,"CINEMA BOOKING | VE XEM PHIM");Text(30,460,11,"Phim: "+t.MovieTitle);Text(30,440,11,"Rap: "+t.CinemaName);Text(30,420,11,"Phong: "+t.RoomName+"   Ghe: "+t.SeatLabel);
  Text(30,400,11,"Gio chieu (VN): "+t.StartsAt.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy HH:mm",CultureInfo.InvariantCulture));
  Text(30,380,9,"Ma ve: "+t.Id);Text(30,360,9,"Don: "+t.ReservationId);Text(30,340,10,"Trang thai: "+t.Status);
  for(int r=0;r<size;r++)for(int c=0;c<size;c++)if(m[r][c])sb.Append(CultureInfo.InvariantCulture,$"{115+c*scale:0.###} {135+(size-r-1)*scale:0.###} {scale:0.###} {scale:0.###} re f\n");
  Text(30,105,10,"Quet ma QR tai cua soat ve. Giu ve an toan.");
  var stream=sb.ToString();var objs=new[]{"<< /Type /Catalog /Pages 2 0 R >>","<< /Type /Pages /Kids [3 0 R] /Count 1 >>","<< /Type /Page /Parent 2 0 R /MediaBox [0 0 400 520] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>","<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",$"<< /Length {Encoding.ASCII.GetByteCount(stream)} >>\nstream\n{stream}endstream"};
  using var ms=new MemoryStream();void Write(string value){var bytes=Encoding.ASCII.GetBytes(value);ms.Write(bytes);}
  Write("%PDF-1.4\n");List<long> offsets=[];
  for(int i=0;i<objs.Length;i++){offsets.Add(ms.Position);Write($"{i+1} 0 obj\n{objs[i]}\nendobj\n");}
  long xref=ms.Position;Write($"xref\n0 {objs.Length+1}\n0000000000 65535 f \n");foreach(var off in offsets)Write($"{off:0000000000} 00000 n \n");Write($"trailer\n<< /Size {objs.Length+1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
  return ms.ToArray();
 }
}
public static class TicketEndpoints{
 public static void Configure(WebApplicationBuilder b,bool requireDb){
  AuthEndpoints.ConfigureJwt(b);b.Services.AddSingleton<TicketSigning>();b.Services.AddSingleton<TicketIssuer>();
  foreach(var x in new[]{("showtime","Showtime",5104),("cinema","Cinema",5103),("movie","Movie",5102)})b.Services.AddHttpClient(x.Item1,c=>{c.BaseAddress=new Uri(b.Configuration[$"Services:{x.Item2}"]??$"http://localhost:{x.Item3}/");c.Timeout=TimeSpan.FromSeconds(5);});
  if(b.Environment.IsDevelopment()&&b.Configuration.GetValue<bool>("Ticket:UseMemoryForTests")&&!requireDb)b.Services.AddSingleton<ITicketRepository,TestTicketRepository>();else b.Services.AddSingleton<ITicketRepository,TicketRepository>();
 }
 static Guid User(ClaimsPrincipal p)=>Guid.TryParse(p.FindFirstValue("sub"),out var id)?id:throw new BusinessException(401,"INVALID_TOKEN","JWT không hợp lệ.");
 static async Task<Ticket> Owned(ITicketRepository r,ClaimsPrincipal p,Guid id)=>await r.Find(User(p),id)??throw new BusinessException(404,"TICKET_NOT_FOUND","Không tìm thấy vé của bạn.");
 static async Task<TicketInfo> Checkin(CheckinInput input,ClaimsPrincipal p,ITicketRepository repo,TicketSigning signer){
  var parts=(input.QrToken??"").Trim().Split('.');
  if(parts.Length!=3||parts[0]!="v1"||!Guid.TryParseExact(parts[1],"N",out var id)||parts[2].Length!=64)throw new BusinessException(400,"INVALID_QR","Mã QR không hợp lệ.");
  var t=await repo.FindAny(id);if(t is null||!signer.Valid(t,parts[2]))throw new BusinessException(400,"INVALID_QR","Mã QR không hợp lệ.");
  Guid? cinema=null;
  if(!p.IsInRole("ADMIN")){if(!p.IsInRole("STAFF")||!Guid.TryParse(p.FindFirstValue("cinemaId"),out var c)||c!=t.CinemaId)throw new BusinessException(403,"WRONG_CINEMA","Nhân viên không thuộc rạp của vé.");cinema=c;}
  var now=DateTimeOffset.UtcNow;if(!CheckinWindow.Allows(t,now))throw new BusinessException(409,"OUTSIDE_CHECKIN_WINDOW","Chỉ soát từ 30 phút trước giờ chiếu đến khi suất kết thúc.");
  if(t.Status!="ISSUED")throw new BusinessException(409,"TICKET_NOT_USABLE","Vé đã sử dụng hoặc bị hủy.");
  return TicketInfo.From(await repo.CheckIn(id,User(p),cinema,now));
 }
 public static void Map(WebApplication app){
  app.UseAuthentication();app.UseAuthorization();
  app.MapPost("/api/v1/checkin",async(CheckinInput input,ClaimsPrincipal p,ITicketRepository r,TicketSigning signer)=>Results.Ok(await Checkin(input,p,r,signer))).RequireAuthorization(p=>p.RequireRole("STAFF","ADMIN"));
  app.MapGet("/internal/tickets/{id:guid}/{kind}",async(Guid id,string kind,HttpContext ctx,ITicketRepository r)=>{if(!SagaDispatcher.VerifySecret(app.Configuration["Secrets:InternalService"],ctx.Request.Headers["X-Cinema-Internal"]))return Results.StatusCode(403);var t=await r.FindAny(id);if(t is null)return Results.NotFound();return kind switch{"qr"=>Results.File(TicketDocument.Qr(t),"image/png"),"pdf"=>Results.File(TicketDocument.Pdf(t),"application/pdf"),_=>Results.NotFound()};});
  var refunds=app.MapGroup("/internal/tickets/refunds");
  bool Internal(HttpContext ctx)=>SagaDispatcher.VerifySecret(app.Configuration["Secrets:InternalService"],ctx.Request.Headers["X-Cinema-Internal"]);
  refunds.MapPost("/{id:guid}/check",async(Guid id,RefundLock input,HttpContext ctx,ITicketRepository repo)=>Internal(ctx)?Results.Ok(await repo.Refundable(id,input.UserId,input.ExpectedCount)):Results.StatusCode(403));
  refunds.MapPost("/{id:guid}/lock",async(Guid id,RefundLock input,HttpContext ctx,ITicketRepository repo)=>{if(!Internal(ctx))return Results.StatusCode(403);await repo.LockRefund(id,input);return Results.NoContent();});
  refunds.MapPost("/{id:guid}/unlock",async(Guid id,RefundLock input,HttpContext ctx,ITicketRepository repo)=>{if(!Internal(ctx))return Results.StatusCode(403);await repo.UnlockRefund(id,input);return Results.NoContent();});
  var g=app.MapGroup("/api/v1/tickets").RequireAuthorization();
  g.MapGet("/by-reservation/{id:guid}",async(Guid id,ClaimsPrincipal p,ITicketRepository r)=>Results.Ok((await r.List(User(p),id)).Select(TicketInfo.From)));
  g.MapGet("/{id:guid}",async(Guid id,ClaimsPrincipal p,ITicketRepository r)=>Results.Ok(TicketInfo.From(await Owned(r,p,id))));
  g.MapGet("/{id:guid}/qr",async(Guid id,ClaimsPrincipal p,ITicketRepository r)=>Results.File(TicketDocument.Qr(await Owned(r,p,id)),"image/png"));
  g.MapGet("/{id:guid}/pdf",async(Guid id,ClaimsPrincipal p,ITicketRepository r)=>Results.File(TicketDocument.Pdf(await Owned(r,p,id)),"application/pdf",$"ve-{id:N}.pdf"));
 }
}