namespace Model;
public sealed record ReportOrder(Guid ReservationId,Guid ShowtimeId,Guid MovieId,string Title,DateTimeOffset StartsAt,decimal Total,int TicketCount,int SeatsTotal);
public sealed record RevenueEntry(Guid EventId,string BusinessKey,Guid ReservationId,Guid ShowtimeId,Guid MovieId,string Title,DateTimeOffset OccurredAt,string Day,DateTimeOffset StartsAt,decimal Gross,decimal Refunded,decimal Adjustment,int TicketsSold,int SeatsTotal);
public sealed record Revenue(Guid MovieId,string Title,decimal Gross,decimal Refunded,decimal Adjustment,decimal Net,int TicketsSold);
public sealed record ShowtimeRevenue(Guid ShowtimeId,Guid MovieId,decimal Gross,decimal Refunded,decimal Adjustment,decimal Net,int TicketsSold,int SeatsTotal);
public sealed record DailyRevenue(string Day,decimal Gross,decimal Refunded,decimal Adjustment,decimal Net,int TicketsSold);
public sealed record ReportSnapshot(Revenue[] Movies,ShowtimeRevenue[] Showtimes,DailyRevenue[] Daily);
public static class RevenueCalculator{
 public static ReportSnapshot Aggregate(IEnumerable<RevenueEntry> data){
  var rows=data.ToArray();
  var movies=rows.GroupBy(r=>r.MovieId).Select(g=>new Revenue(g.Key,g.Last().Title,g.Sum(r=>r.Gross),g.Sum(r=>r.Refunded),g.Sum(r=>r.Adjustment),g.Sum(r=>r.Gross-r.Refunded+r.Adjustment),g.Sum(r=>r.TicketsSold))).OrderByDescending(x=>x.Net).ToArray();
  var shows=rows.GroupBy(r=>r.ShowtimeId).Select(g=>new ShowtimeRevenue(g.Key,g.First().MovieId,g.Sum(r=>r.Gross),g.Sum(r=>r.Refunded),g.Sum(r=>r.Adjustment),g.Sum(r=>r.Gross-r.Refunded+r.Adjustment),g.Sum(r=>r.TicketsSold),g.Max(r=>r.SeatsTotal))).OrderByDescending(x=>x.Net).ToArray();
  var daily=rows.GroupBy(r=>r.Day).Select(g=>new DailyRevenue(g.Key,g.Sum(r=>r.Gross),g.Sum(r=>r.Refunded),g.Sum(r=>r.Adjustment),g.Sum(r=>r.Gross-r.Refunded+r.Adjustment),g.Sum(r=>r.TicketsSold))).OrderBy(x=>x.Day).ToArray();return new(movies,shows,daily);
 }
 public static RevenueEntry Entry(EventEnvelope e,ReportOrder o,string key,decimal gross,decimal refund,decimal adjustment,int seats)=>new(e.EventId,key,o.ReservationId,o.ShowtimeId,o.MovieId,o.Title,e.OccurredAt.ToUniversalTime(),e.OccurredAt.ToOffset(TimeSpan.FromHours(7)).ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture),o.StartsAt,gross,refund,adjustment,seats,o.SeatsTotal);
}