using System.Globalization;
namespace Model;
public sealed record Showtime(Guid Id,Guid MovieId,Guid AuditoriumId,DateTimeOffset StartsAt,DateTimeOffset EndsAt,decimal BasePrice,string Format,string Status);
public sealed record ShowtimeInput(Guid MovieId,Guid AuditoriumId,DateTimeOffset StartsAt,decimal BasePrice,string? Format);
public sealed record PriceInput(string? Name,string? SeatType,string? DayType,decimal Multiplier,decimal Surcharge,int Priority,bool Active,string? TimeFrom,string? TimeTo,string? Format);
public sealed record PriceRule(Guid Id,string Name,string SeatType,string DayType,string? TimeFrom,string? TimeTo,string? Format,decimal Multiplier,decimal Surcharge,int Priority,bool Active);
public sealed record Holiday(string Day,string Name);
public sealed record Quote(Guid SeatId,string SeatType,decimal Price);
public static class Pricing {
 public static Quote[] QuoteSeats(Showtime show,IReadOnlyList<Seat> seats,IReadOnlyList<PriceRule> rules,IReadOnlyList<Holiday> holidays){
  var local=show.StartsAt.ToOffset(TimeSpan.FromHours(7));var day=local.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
  var type=holidays.Any(h=>h.Day==day)?"HOLIDAY":local.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday?"WEEKEND":"WEEKDAY";
  var time=TimeOnly.FromDateTime(local.DateTime);
  bool TimeMatches(PriceRule r){
   if(r.TimeFrom is null)return true;
   var from=TimeOnly.Parse(r.TimeFrom,CultureInfo.InvariantCulture);var to=TimeOnly.Parse(r.TimeTo!,CultureInfo.InvariantCulture);
   return from<to?time>=from&&time<to:time>=from||time<to;
  }
  return seats.Select(s=>{
   var r=rules.Where(r=>r.Active&&r.SeatType==s.SeatType&&(r.DayType=="ANY"||r.DayType==type)&&(r.Format is null||r.Format==show.Format)&&TimeMatches(r))
    .OrderByDescending(r=>r.Priority).ThenByDescending(r=>r.DayType!="ANY").ThenByDescending(r=>r.Format is not null).ThenByDescending(r=>r.TimeFrom is not null).ThenBy(r=>r.Id).FirstOrDefault();
   return new Quote(s.Id,s.SeatType,decimal.Round(show.BasePrice*(r?.Multiplier??1)+(r?.Surcharge??0),0,MidpointRounding.AwayFromZero));
  }).ToArray();
 }
}