namespace Model;
public sealed record HoldInput(Guid ShowtimeId,Guid[]? SeatIds,string? Channel);
public sealed record BookingItem(Guid Id,Guid SeatId,string Label,decimal LockedPrice);
public sealed record Reservation(Guid Id,Guid UserId,Guid ShowtimeId,string Status,decimal Total,DateTimeOffset ExpiresAt,int Version,BookingItem[] Items,Guid? PaymentId=null,string Channel="ONLINE");
public sealed record SeatState(Guid SeatId,string Label,int Row,int Column,string Type,decimal Price,string Status,Guid? PairId);
public sealed record ActiveSeat(Guid SeatId,string Status);