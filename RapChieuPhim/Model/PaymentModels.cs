namespace Model;
public sealed record Payment(Guid Id,Guid ReservationId,decimal Amount,string Method,string Status);
public sealed record PaymentAccount(Payment Payment,Guid UserId,string IdempotencyKey,DateTimeOffset ExpiresAt);
public sealed record PaymentInput(Guid ReservationId,string? Method);
public sealed record MockResult(bool Success);
public sealed record PaymentCallback(Guid PaymentId,string? CallbackId,bool Success,string? Signature);