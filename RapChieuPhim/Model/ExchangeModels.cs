using System.Text.Json;
namespace Model;
public sealed record ExchangeInput(Guid ShowtimeId,Guid[]? SeatIds,bool MockSuccess=true);
public sealed record ExchangeOrder(Guid Id,Guid OldReservationId,Guid NewReservationId,Guid UserId,Guid OldPaymentId,Guid NewPaymentId,decimal OldTotal,decimal NewTotal,decimal Fee,decimal Difference,bool MockSuccess,string Status,DateTimeOffset ExpiresAt);
public static class ExchangeEvents{
 public static ExchangeOrder Read(EventEnvelope e){var x=e.Payload.Deserialize<ExchangeOrder>(SagaEvents.Json)??throw new BusinessException(400,"INVALID_EVENT","Thiếu giao dịch đổi vé.");if(e.Version!=1||e.EventId==Guid.Empty||x.Id==Guid.Empty||x.OldReservationId==Guid.Empty||x.NewReservationId==Guid.Empty||x.OldPaymentId==Guid.Empty||x.NewPaymentId==Guid.Empty||x.UserId==Guid.Empty||x.OldTotal<0||x.NewTotal<0||x.Fee<0||x.Difference!=x.NewTotal-x.OldTotal+x.Fee)throw new BusinessException(400,"INVALID_EVENT","Dữ liệu giao dịch đổi vé không hợp lệ.");return x;}
}