using System.Text.Json;
using DAL;
using Model;
public sealed class ReportHandler(IReportRepository repo,IHttpClientFactory clients){
 async Task<T> Get<T>(string client,string path){try{return await clients.CreateClient(client).GetFromJsonAsync<T>(path)??throw new BusinessException(503,"REPORT_CATALOG_UNAVAILABLE","Danh mục báo cáo chưa sẵn sàng.");}catch(HttpRequestException){throw new BusinessException(503,"REPORT_CATALOG_UNAVAILABLE","Không kết nối được danh mục báo cáo.");}}
 public async Task Handle(EventEnvelope e){
  if(e.EventId==Guid.Empty||e.Version!=1)throw new BusinessException(400,"INVALID_EVENT","Sự kiện báo cáo không hợp lệ.");
  if(e.Type=="booking.confirmed"){
   var b=e.Payload.Deserialize<ConfirmedBooking>(SagaEvents.Json)??throw new BusinessException(400,"INVALID_EVENT","Thiếu dữ liệu đơn.");if(b.ReservationId!=e.AggregateId||b.Total<0||b.Items is not {Length:>0 and <=8})throw new BusinessException(400,"INVALID_EVENT","Đơn xác nhận không hợp lệ.");
   var o=await repo.FindOrder(b.ReservationId);if(o is null){var show=await Get<Showtime>("showtime",$"/api/v1/showtimes/{b.ShowtimeId}");var seats=await Get<Seat[]>("cinema",$"/api/v1/auditoriums/{show.AuditoriumId}/seats");var movies=await Get<Movie[]>("movie","/api/v1/movies");o=new ReportOrder(b.ReservationId,b.ShowtimeId,show.MovieId,movies.FirstOrDefault(x=>x.Id==show.MovieId)?.Title??show.MovieId.ToString(),show.StartsAt,b.Total,b.Items.Length,seats.Length);}
   await repo.Apply(e,o,RevenueCalculator.Entry(e,o,"confirmed:"+o.ReservationId,o.Total,0,0,o.TicketCount));
  }else if(e.Type=="booking.refunded"){
   var p=e.Payload.Deserialize<RefundResult>(SagaEvents.Json)??throw new BusinessException(400,"INVALID_EVENT","Thiếu dữ liệu hoàn.");
   var o=await repo.FindOrder(p.ReservationId)??throw new BusinessException(503,"REPORT_ORDER_PENDING","Chưa nhận sự kiện xác nhận đơn.");if(p.Amount<0||p.Amount>o.Total)throw new BusinessException(400,"INVALID_EVENT","Số tiền hoàn sai.");
   await repo.Apply(e,o,RevenueCalculator.Entry(e,o,"refund:"+p.RefundId,0,p.Amount,0,-o.TicketCount));
  }else if(e.Type=="booking.exchanged"){
   var x=ExchangeEvents.Read(e);var o=await repo.FindOrder(x.OldReservationId)??throw new BusinessException(503,"REPORT_ORDER_PENDING","Chưa nhận sự kiện xác nhận đơn cũ.");if(o.Total!=x.OldTotal||x.Status!="SUCCESS")throw new BusinessException(400,"INVALID_EVENT","Chênh lệch đổi sai.");
   // Transfer old ticket value to new order, preserving actual refund totals and accounting for fee.
   await repo.Apply(e,o,RevenueCalculator.Entry(e,o,"exchange:"+x.Id,0,0,-o.Total+x.Fee,-o.TicketCount));
  }
 }
}
public static class ReportEndpoints{
 public static void Configure(WebApplicationBuilder b,bool requireDb){
  AuthEndpoints.ConfigureJwt(b);foreach(var x in new[]{("showtime","Showtime",5104),("cinema","Cinema",5103),("movie","Movie",5102)})b.Services.AddHttpClient(x.Item1,c=>{c.BaseAddress=new Uri(b.Configuration[$"Services:{x.Item2}"]??$"http://localhost:{x.Item3}/");c.Timeout=TimeSpan.FromSeconds(5);});
  b.Services.AddSingleton<ReportHandler>();if(b.Environment.IsDevelopment()&&b.Configuration.GetValue<bool>("Report:UseMemoryForTests")&&!requireDb)b.Services.AddSingleton<IReportRepository,TestReportRepository>();else b.Services.AddSingleton<IReportRepository,ReportRepository>();
 }
 public static async Task<ReportSnapshot> Query(IReportRepository repo,DateTimeOffset? from,DateTimeOffset? to){var end=to??DateTimeOffset.UtcNow.AddMinutes(1);var start=from??end.AddDays(-30);if(start>=end||end-start>TimeSpan.FromDays(366))throw new BusinessException(400,"INVALID_RANGE","Chọn khoảng thời gian từ 1 đến tối đa 366 ngày.");return RevenueCalculator.Aggregate(await repo.Entries(start,end));}
 public static void Map(WebApplication app){
  app.UseAuthentication();app.UseAuthorization();var g=app.MapGroup("/api/v1/reports/revenue").RequireAuthorization(p=>p.RequireRole("ADMIN"));
  g.MapGet("/by-movie",async(IReportRepository r,DateTimeOffset? from,DateTimeOffset? to)=>Results.Ok((await Query(r,from,to)).Movies));
  g.MapGet("/by-showtime",async(IReportRepository r,DateTimeOffset? from,DateTimeOffset? to)=>Results.Ok((await Query(r,from,to)).Showtimes));
  g.MapGet("/summary",async(IReportRepository r,DateTimeOffset? from,DateTimeOffset? to)=>Results.Ok(await Query(r,from,to)));
  g.MapGet("/export",async(IReportRepository r,DateTimeOffset? from,DateTimeOffset? to)=>Results.File(ReportExport.Create(await Query(r,from,to)),"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet","bao-cao-doanh-thu.xlsx"));
  g.MapGet("/daily",async(IReportRepository r,DateTimeOffset? from,DateTimeOffset? to)=>Results.Ok((await Query(r,from,to)).Daily));
 }
}