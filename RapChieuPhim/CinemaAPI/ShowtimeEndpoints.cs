using System.Globalization;
using DAL;
using Model;
public sealed class ShowtimeCatalog(IHttpClientFactory factory){
 async Task<T> Get<T>(string client,string path){
  try{using var response=await factory.CreateClient(client).GetAsync(path);if(response.StatusCode==System.Net.HttpStatusCode.NotFound)throw new BusinessException(400,"CATALOG_NOT_FOUND","Phim hoặc phòng không tồn tại.");if(!response.IsSuccessStatusCode)throw new BusinessException(503,"CATALOG_UNAVAILABLE","Dịch vụ danh mục chưa sẵn sàng.");return await response.Content.ReadFromJsonAsync<T>()??throw new BusinessException(503,"CATALOG_UNAVAILABLE","Dữ liệu danh mục không hợp lệ.");}
  catch(HttpRequestException){throw new BusinessException(503,"CATALOG_UNAVAILABLE","Không kết nối được dịch vụ danh mục.");}
  catch(TaskCanceledException){throw new BusinessException(503,"CATALOG_UNAVAILABLE","Dịch vụ danh mục phản hồi quá chậm.");}
 }
 public Task<Movie> Movie(Guid id)=>Get<Movie>("movie",$"/api/v1/movies/{id}");
 public async Task<Auditorium> Room(Guid id)=>(await Get<Auditorium[]>("cinema","/api/v1/auditoriums")).FirstOrDefault(r=>r.Id==id&&r.Active)??throw new BusinessException(400,"INVALID_ROOM","Phòng không tồn tại hoặc ngừng hoạt động.");
 public Task<Seat[]> Seats(Guid id)=>Get<Seat[]>("cinema",$"/api/v1/auditoriums/{id}/seats");
}
public static class ShowtimeEndpoints {
 public static void Configure(WebApplicationBuilder b,bool requireDb){
  AuthEndpoints.ConfigureJwt(b);
  b.Services.AddHttpClient("movie",c=>{c.BaseAddress=new Uri(b.Configuration["Services:Movie"]??"http://localhost:5102/");c.Timeout=TimeSpan.FromSeconds(5);});
  b.Services.AddHttpClient("cinema",c=>{c.BaseAddress=new Uri(b.Configuration["Services:Cinema"]??"http://localhost:5103/");c.Timeout=TimeSpan.FromSeconds(5);});
  b.Services.AddSingleton<ShowtimeCatalog>();
  if(b.Environment.IsDevelopment()&&b.Configuration.GetValue<bool>("Showtime:UseMemoryForTests")&&!requireDb)b.Services.AddSingleton<IShowtimeRepository,TestShowtimeRepository>();else b.Services.AddSingleton<IShowtimeRepository,ShowtimeRepository>();
 }
 static BusinessException Missing()=>new(404,"SHOWTIME_NOT_FOUND","Không tìm thấy suất chiếu.");
 static BusinessException Invalid()=>new(400,"INVALID_INPUT","Thông tin suất chiếu hoặc quy tắc giá không hợp lệ.");
 static PriceInput Validate(PriceInput r){
  string name=(r.Name??"").Trim(),seat=(r.SeatType??"").ToUpperInvariant(),day=(r.DayType??"").ToUpperInvariant();
  if(name.Length is <1 or >100||seat is not ("STANDARD" or "VIP" or "COUPLE")||day is not ("WEEKDAY" or "WEEKEND" or "HOLIDAY" or "ANY")||r.Multiplier<=0||r.Multiplier>100||decimal.Round(r.Multiplier,4)!=r.Multiplier||r.Surcharge<0||r.Surcharge>10000000||decimal.Truncate(r.Surcharge)!=r.Surcharge||r.Priority is <0 or >10000)throw Invalid();
  string? from=null,to=null;
  if(!string.IsNullOrWhiteSpace(r.TimeFrom)||!string.IsNullOrWhiteSpace(r.TimeTo)){
   if(!TimeOnly.TryParseExact(r.TimeFrom,["HH:mm","HH:mm:ss"],CultureInfo.InvariantCulture,DateTimeStyles.None,out var f)||!TimeOnly.TryParseExact(r.TimeTo,["HH:mm","HH:mm:ss"],CultureInfo.InvariantCulture,DateTimeStyles.None,out var t)||f==t)throw Invalid();
   from=f.ToString("HH:mm:ss",CultureInfo.InvariantCulture);to=t.ToString("HH:mm:ss",CultureInfo.InvariantCulture);
  }
  string? format=string.IsNullOrWhiteSpace(r.Format)?null:r.Format.Trim();if(format?.Length>30)throw Invalid();
  return r with{Name=name,SeatType=seat,DayType=day,TimeFrom=from,TimeTo=to,Format=format};
 }
 public static void Map(WebApplication app){
  app.UseAuthentication();app.UseAuthorization();
  var s=app.MapGroup("/api/v1/showtimes");s.MapGet("",async(IShowtimeRepository r)=>Results.Ok(await r.List()));s.MapGet("/{id:guid}",async(Guid id,IShowtimeRepository r)=>Results.Ok(await r.Find(id)??throw Missing()));
  s.MapPost("",async(ShowtimeInput i,IShowtimeRepository r,ShowtimeCatalog cat)=>{
   if(i.MovieId==Guid.Empty||i.AuditoriumId==Guid.Empty||i.StartsAt<=DateTimeOffset.UtcNow||i.StartsAt>DateTimeOffset.UtcNow.AddYears(2)||i.BasePrice<0||i.BasePrice>10000000||decimal.Truncate(i.BasePrice)!=i.BasePrice)throw Invalid();
   var movie=await cat.Movie(i.MovieId);var room=await cat.Room(i.AuditoriumId);if(!string.Equals(room.Format,i.Format?.Trim(),StringComparison.OrdinalIgnoreCase))throw new BusinessException(400,"INVALID_FORMAT","Định dạng suất phải khớp với phòng.");
   var start=i.StartsAt.ToUniversalTime();var show=new Showtime(Guid.NewGuid(),movie.Id,room.Id,start,start.AddMinutes(movie.DurationMinutes),i.BasePrice,room.Format,"OPEN");
   return Results.Ok(await r.Create(show));
  }).RequireAuthorization(p=>p.RequireRole("ADMIN"));
  s.MapPost("/{id:guid}/cancel",async(Guid id,IShowtimeRepository r)=>Results.Ok(await r.Cancel(id))).RequireAuthorization(p=>p.RequireRole("ADMIN"));
  s.MapGet("/{id:guid}/price",async(Guid id,IShowtimeRepository r,ShowtimeCatalog cat)=>{
   var show=await r.Find(id)??throw Missing();if(show.Status!="OPEN")throw new BusinessException(409,"SHOWTIME_CLOSED","Suất chiếu không mở bán.");
   return Results.Ok(Pricing.QuoteSeats(show,await cat.Seats(show.AuditoriumId),await r.Rules(),await r.Holidays()));
  });
  var rules=app.MapGroup("/api/v1/price-rules");rules.MapGet("",async(IShowtimeRepository r)=>Results.Ok(await r.Rules()));rules.MapPost("",async(PriceInput i,IShowtimeRepository r)=>Results.Ok(await r.SaveRule(null,Validate(i)))).RequireAuthorization(p=>p.RequireRole("ADMIN"));rules.MapPut("/{id:guid}",async(Guid id,PriceInput i,IShowtimeRepository r)=>Results.Ok(await r.SaveRule(id,Validate(i)))).RequireAuthorization(p=>p.RequireRole("ADMIN"));
  var holidays=app.MapGroup("/api/v1/holidays");holidays.MapGet("",async(IShowtimeRepository r)=>Results.Ok(await r.Holidays()));holidays.MapPost("",async(Holiday h,IShowtimeRepository r)=>{if(!DateOnly.TryParseExact(h.Day,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _)||string.IsNullOrWhiteSpace(h.Name)||h.Name.Trim().Length>100)throw Invalid();return Results.Ok(await r.SaveHoliday(h with{Name=h.Name.Trim()}));}).RequireAuthorization(p=>p.RequireRole("ADMIN"));
 }
}