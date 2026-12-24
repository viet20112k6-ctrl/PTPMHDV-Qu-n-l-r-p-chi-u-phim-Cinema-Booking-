namespace Model;
public sealed record Ticket(Guid Id,Guid ReservationId,Guid BookingItemId,Guid ShowtimeId,Guid CinemaId,Guid SeatId,string SeatLabel,Guid UserId,DateTimeOffset StartsAt,DateTimeOffset EndsAt,string QrSignature,string Status,DateTimeOffset? CheckedInAt,string MovieTitle,string CinemaName,string RoomName){
 public string QrToken=>$"v1.{Id:N}.{QrSignature}";
}
public sealed record TicketInfo(Guid Id,Guid ReservationId,string SeatLabel,Guid ShowtimeId,string Status,string QrToken,DateTimeOffset? CheckedInAt,string MovieTitle,string CinemaName,string RoomName,DateTimeOffset StartsAt,DateTimeOffset EndsAt){
 public static TicketInfo From(Ticket t)=>new(t.Id,t.ReservationId,t.SeatLabel,t.ShowtimeId,t.Status,t.QrToken,t.CheckedInAt,t.MovieTitle,t.CinemaName,t.RoomName,t.StartsAt,t.EndsAt);
}
public sealed record CheckinInput(string? QrToken);
public static class CheckinWindow { public static bool Allows(Ticket t,DateTimeOffset now)=>now>=t.StartsAt.AddMinutes(-30)&&now<=t.EndsAt; }
