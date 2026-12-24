namespace Model;
public sealed record TicketIssuedEvent(Guid TicketId,Guid ReservationId,Guid UserId,Guid ShowtimeId,string SeatLabel);
public sealed record TicketRecipient(string Email,string FullName);
public sealed record NotificationJob(Guid Id,Guid ReservationId,string Status,int Attempts,DateTimeOffset CreatedAt);
public sealed record NotificationWork(Guid Id,Guid EventId,Guid ReservationId,string Recipient,Guid TicketId,int Attempts);