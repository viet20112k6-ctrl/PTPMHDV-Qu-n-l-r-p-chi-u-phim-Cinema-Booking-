using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using DAL;
using Model;
public sealed class BookingCatalog(IHttpClientFactory factory) {
 async Task<T> Get<T>(string client,string path){
  try{using var r=await factory.CreateClient(client).GetAsync(path);if(r.StatusCode==System.Net.HttpStatusCode.NotFound)throw new BusinessException(404,"SHOWTIME_NOT_FOUND","Không tìm thấy suất chiếu.");if(r.StatusCode==System.Net.HttpStatusCode.Conflict)throw new BusinessException(409,"SHOWTIME_CLOSED","Suất chiếu không mở bán.");if(!r.IsSuccessStatusCode)throw new BusinessException(503,"CATALOG_UNAVAILABLE","Dịch vụ danh mục chưa sẵn sàng.");return await r.Content.ReadFromJsonAsync<T>()??throw new BusinessException(503,"CATALOG_UNAVAILABLE","Dữ liệu danh mục không hợp lệ.");}
  catch(HttpRequestException){throw new BusinessException(503,"CATALOG_UNAVAILABLE","Không kết nối được dịch vụ danh mục.");}catch(TaskCanceledException){throw new BusinessException(503,"CATALOG_UNAVAILABLE","Dịch vụ danh mục phản hồi quá chậm.");}
 }
 public Task<Showtime> Show(Guid id)=>Get<Showtime>("showtime",$"/api/v1/showtimes/{id}");
 public Task<Seat[]> Seats(Guid room)=>Get<Seat[]>("cinema",$"/api/v1/auditoriums/{room}/seats");
 public Task<Quote[]> Prices(Guid id)=>Get<Quote[]>("showtime",$"/api/v1/showtimes/{id}/price");
 public async Task<Auditorium> Room(Guid id)=>(await Get<Auditorium[]>("cinema","/api/v1/auditoriums")).FirstOrDefault(r=>r.Id==id&&r.Active)??throw new BusinessException(409,"ROOM_CLOSED","Phòng đã ngừng hoạt động.");
}
public sealed class BookingEndpoints(IBookingRepository repo,ISeatLocks locks,BookingCatalog catalog,BookingTiming timing,IConfiguration config){
 TimeSpan HoldTime=>timing.HoldTime;
 public static void Configure(WebApplicationBuilder b,bool requireDb){
  AuthEndpoints.ConfigureJwt(b);RefundEndpoints.Configure(b);ExchangeEndpoints.Configure(b);b.Services.AddHttpClient("showtime",c=>{c.BaseAddress=new Uri(b.Configuration["Services:Showtime"]??"http://localhost:5104/");c.Timeout=TimeSpan.FromSeconds(5);});
  b.Services.AddHttpClient("cinema",c=>{c.BaseAddress=new Uri(b.Configuration["Services:Cinema"]??"http://localhost:5103/");c.Timeout=TimeSpan.FromSeconds(5);});b.Services.AddSingleton<BookingCatalog>();b.Services.AddSingleton<BookingEndpoints>();
  var test=b.Environment.IsDevelopment()&&b.Configuration.GetValue<bool>("Booking:UseMemoryForTests")&&!requireDb;
  var seconds=test?Math.Clamp(b.Configuration.GetValue("Booking:TestHoldSeconds",600),2,600):600;
  b.Services.AddSingleton(new BookingTiming(TimeSpan.FromSeconds(seconds),TimeSpan.FromSeconds(test?1:15)));
  if(test||!string.IsNullOrWhiteSpace(b.Configuration.GetConnectionString("ServiceDb")))b.Services.AddHostedService<BookingExpiryWorker>();
  if(test){b.Services.AddSingleton<IBookingRepository,TestBookingRepository>();b.Services.AddSingleton<ISeatLocks,TestSeatLocks>();}
  else{b.Services.AddSingleton<IBookingRepository,BookingRepository>();b.Services.AddSingleton<ISeatLocks>(_=>new RedisSeatLocks(b.Configuration["Redis:Connection"]));}
 }
 static Guid User(ClaimsPrincipal p)=>Guid.TryParse(p.FindFirstValue("sub"),out var id)?id:throw new BusinessException(401,"INVALID_TOKEN","JWT không hợp lệ.");
 static BusinessException Invalid()=>new(400,"INVALID_HOLD","Chọn 1–8 ghế khác nhau và kênh hợp lệ; cần mã chống lặp.");
 static BusinessException Closed()=>new(409,"SHOWTIME_CLOSED","Suất chiếu không còn đủ thời gian giữ ghế 10 phút.");
 async Task<(Showtime Show,Seat[] Seats,Dictionary<Guid,decimal> Prices)> Details(Guid id){
  var show=await catalog.Show(id);
  if(show.Status!="OPEN"||show.StartsAt<=DateTimeOffset.UtcNow)throw Closed();
  var seats=await catalog.Seats(show.AuditoriumId);var prices=(await catalog.Prices(id)).ToDictionary(p=>p.SeatId,p=>p.Price);
  if(seats.Any(s=>!prices.ContainsKey(s.Id)))throw new BusinessException(503,"PRICE_MISSING","Chưa có giá đầy đủ cho sơ đồ ghế.");
  return(show,seats,prices);
 }
 async Task<SeatState[]> MapSeats(Guid id){
  var d=await Details(id);await repo.Expire();var active=(await repo.Active(id)).ToDictionary(s=>s.SeatId,s=>s.Status);
  return d.Seats.Select(s=>new SeatState(s.Id,s.Label,s.RowNumber,s.ColumnNumber,s.SeatType,d.Prices[s.Id],active.GetValueOrDefault(s.Id,"AVAILABLE"),s.PairId)).ToArray();
 }
 async Task<Reservation> Hold(HoldInput input,string key,ClaimsPrincipal p){
  var user=User(p);var ids=input.SeatIds??[];string channel=(input.Channel??"").Trim().ToUpperInvariant();
  if(input.ShowtimeId==Guid.Empty||ids.Length is <1 or >8||ids.Contains(Guid.Empty)||ids.Distinct().Count()!=ids.Length||channel is not ("ONLINE" or "COUNTER")||string.IsNullOrWhiteSpace(key)||key.Length>120)throw Invalid();
  if(channel=="COUNTER"&&!p.IsInRole("STAFF")&&!p.IsInRole("ADMIN"))throw new BusinessException(403,"FORBIDDEN","Chỉ nhân viên hoặc quản trị được bán tại quầy.");
  ids=ids.OrderBy(x=>x).ToArray();var hash=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{input.ShowtimeId:N}:{channel}:{string.Join(',',ids)}")));
  await repo.Expire();var prior=await repo.Idempotent(user,key,hash);if(prior is not null)return prior;
  var id=Guid.NewGuid();var expiry=DateTimeOffset.UtcNow+HoldTime;
  // Giành khóa nguyên tử sớm: chỉ người thắng kiểm tra danh mục liên dịch vụ.
  // Mọi trường hợp kiểm tra dữ liệu thất bại đều nhả đúng khóa UUID trong catch.
  if(!await locks.Acquire(input.ShowtimeId,id,ids,HoldTime)){prior=await repo.Idempotent(user,key,hash);return prior??throw new BusinessException(409,"SEAT_UNAVAILABLE","Một hoặc nhiều ghế đã được giữ.");}
  try{
   var d=await Details(input.ShowtimeId);if(d.Show.StartsAt<expiry||expiry<=DateTimeOffset.UtcNow||(channel=="ONLINE"&&expiry>d.Show.StartsAt.AddMinutes(-15)))throw Closed();
   if(channel=="COUNTER"&&p.IsInRole("STAFF")&&(await catalog.Room(d.Show.AuditoriumId)).CinemaId.ToString()!=p.FindFirstValue("cinemaId"))throw new BusinessException(403,"WRONG_CINEMA","Nhân viên không thuộc rạp của suất chiếu.");
   var selected=d.Seats.Where(s=>ids.Contains(s.Id)).ToArray();if(selected.Length!=ids.Length)throw Invalid();
   foreach(var s in selected.Where(s=>s.SeatType=="COUPLE"))if(s.PairId is null||selected.Count(x=>x.PairId==s.PairId)!=2)throw new BusinessException(400,"COUPLE_REQUIRED","Cần giữ đủ cặp ghế đôi.");
   var items=selected.Select(s=>new BookingItem(Guid.NewGuid(),s.Id,s.Label,d.Prices[s.Id])).ToArray();
   var result=await repo.Hold(new Reservation(id,user,d.Show.Id,"HELD",items.Sum(x=>x.LockedPrice),expiry,0,items,Channel:channel),channel,key,hash);
   if(result.Id!=id)await locks.Release(d.Show.Id,id,ids);return result;
  }catch{await locks.Release(input.ShowtimeId,id,ids);throw;}
 }
 async Task<Reservation> Find(Guid user,Guid id){await repo.Expire();return await repo.Find(user,id)??throw new BusinessException(404,"BOOKING_NOT_FOUND","Không tìm thấy đơn của bạn.");}
 async Task Cancel(Guid user,Guid id){await repo.Expire();var r=await repo.Cancel(user,id);await locks.Release(r.ShowtimeId,r.Id,r.Items.Select(x=>x.SeatId).ToArray());}
 async Task Stream(Guid id,HttpContext ctx){
  if(!ctx.WebSockets.IsWebSocketRequest){ctx.Response.StatusCode=400;await ctx.Response.WriteAsJsonAsync(new{code="WEBSOCKET_REQUIRED",title="Cần kết nối WebSocket."});return;}
  // Kiểm tra suất và lấy snapshot trước khi chấp nhận kết nối.
  var current=await MapSeats(id);
  using var ws=await ctx.WebSockets.AcceptWebSocketAsync();
  using var cts=CancellationTokenSource.CreateLinkedTokenSource(ctx.RequestAborted);
  var ct=cts.Token;
  async Task Send(SeatState[] seats){
   var bytes=JsonSerializer.SerializeToUtf8Bytes(new {type="seat-state",showtimeId=id,seats},new JsonSerializerOptions(JsonSerializerDefaults.Web));
   await ws.SendAsync(new ArraySegment<byte>(bytes),WebSocketMessageType.Text,true,ct);
  }
  try{
   await Send(current);
   var buffer=new byte[1024];var receive=ws.ReceiveAsync(new ArraySegment<byte>(buffer),ct);
   while(ws.State==WebSocketState.Open&&!ct.IsCancellationRequested){
    var tick=Task.Delay(TimeSpan.FromSeconds(1),ct);
    if(await Task.WhenAny(tick,receive)==receive){
     var result=await receive;
     // Luồng chỉ gửi dữ liệu máy chủ, không nhận lệnh giữ ghế.
     if(result.MessageType==WebSocketMessageType.Close)await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"",ct);
     else await ws.CloseOutputAsync(WebSocketCloseStatus.PolicyViolation,"Read-only stream",ct);
     break;
    }
    var active=(await repo.Active(id)).ToDictionary(s=>s.SeatId,s=>s.Status);
    var next=current.Select(s=>s with{Status=active.GetValueOrDefault(s.SeatId,"AVAILABLE")}).ToArray();
    if(!current.SequenceEqual(next)){await Send(next);current=next;}
   }
  }catch(OperationCanceledException) when(ct.IsCancellationRequested){}
   catch(WebSocketException){}
   catch(Exception){if(ws.State==WebSocketState.Open)try{await ws.CloseOutputAsync(WebSocketCloseStatus.InternalServerError,"Seat stream unavailable",CancellationToken.None);}catch(WebSocketException){}}
  finally{cts.Cancel();}
 }
 public static void Map(WebApplication app){
  app.UseWebSockets(new WebSocketOptions{KeepAliveInterval=TimeSpan.FromSeconds(20)});app.UseAuthentication();app.UseAuthorization();
  app.MapGet("/api/v1/showtimes/{id:guid}/seat-stream",async(Guid id,HttpContext ctx,BookingEndpoints b)=>await b.Stream(id,ctx));
  app.MapGet("/api/v1/showtimes/{id:guid}/seat-map",async(Guid id,BookingEndpoints b)=>Results.Ok(await b.MapSeats(id)));
  RefundEndpoints.Map(app);ExchangeEndpoints.Map(app);
  var g=app.MapGroup("/api/v1/bookings").RequireAuthorization();
  g.MapPost("/hold",async(HoldInput i,HttpContext ctx,BookingEndpoints b)=>Results.Ok(await b.Hold(i,ctx.Request.Headers["Idempotency-Key"].ToString(),ctx.User)));
  g.MapGet("/me",async(ClaimsPrincipal p,BookingEndpoints b)=>Results.Ok(await b.List(User(p))));
  g.MapGet("/{id:guid}",async(Guid id,ClaimsPrincipal p,BookingEndpoints b)=>Results.Ok(await b.Find(User(p),id)));
  app.MapPost("/internal/bookings/{id:guid}/payment-start",async(Guid id,PaymentStart i,HttpContext ctx,BookingEndpoints b)=>Results.Ok(await b.StartPayment(id,i.PaymentId,ctx))).RequireAuthorization();
  g.MapDelete("/{id:guid}/hold",async(Guid id,ClaimsPrincipal p,BookingEndpoints b)=>{await b.Cancel(User(p),id);return Results.NoContent();});
 }
 async Task<Reservation> StartPayment(Guid id,Guid payment,HttpContext ctx){if(!SagaDispatcher.VerifySecret(config["Secrets:InternalService"],ctx.Request.Headers["X-Cinema-Internal"]))throw new BusinessException(403,"FORBIDDEN","Yêu cầu nội bộ không hợp lệ.");if(payment==Guid.Empty)throw Invalid();await repo.Expire();return await repo.StartPayment(User(ctx.User),id,payment);}
 public Task<Reservation> ExchangeHold(HoldInput input,string key,ClaimsPrincipal p)=>Hold(input,key,p);
 public Task CancelExchangeHold(Guid user,Guid id)=>Cancel(user,id);
 async Task<IReadOnlyList<Reservation>> List(Guid user){await repo.Expire();return await repo.List(user);}
}