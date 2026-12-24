using System.Text.Json;
namespace Model;
public sealed record PaymentStart(Guid PaymentId);
public sealed record PaymentResultEvent(Guid PaymentId,Guid ReservationId,decimal Amount,string Status);
public sealed record CompensationEvent(Guid PaymentId,Guid ReservationId,decimal Amount,string Reason);
public static class SagaEvents {
 public const string Topic="cinema.events.v1";
 public const string DeadLetterTopic="cinema.events.v1.dlq";
 public static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
 public static EventEnvelope Create(string type,Guid aggregate,Guid correlation,object payload)=>new(Guid.NewGuid(),type,1,aggregate,correlation,DateTimeOffset.UtcNow,JsonSerializer.SerializeToElement(payload,Json));
 public static bool IsPaymentResult(EventEnvelope e)=>e.Type is "payment.succeeded" or "payment.failed";
 public static PaymentResultEvent PaymentResult(EventEnvelope e){
  if(e.Version!=1||e.EventId==Guid.Empty||!IsPaymentResult(e))throw new BusinessException(400,"INVALID_EVENT","Sự kiện thanh toán không hợp lệ.");
  var p=e.Payload.Deserialize<PaymentResultEvent>(Json)??throw new BusinessException(400,"INVALID_EVENT","Thiếu payload thanh toán.");
  if(p.PaymentId==Guid.Empty||p.ReservationId==Guid.Empty||p.Amount<0||e.AggregateId!=p.PaymentId||e.CorrelationId!=p.ReservationId||(e.Type=="payment.succeeded"?p.Status!="SUCCESS":p.Status is not ("FAILED" or "EXPIRED")))throw new BusinessException(400,"INVALID_EVENT","Payload thanh toán không hợp lệ.");
  return p;
 }
 public static CompensationEvent Compensation(EventEnvelope e){
  if(e.Version!=1||e.Type!="booking.payment_rejected"||e.EventId==Guid.Empty)throw new BusinessException(400,"INVALID_EVENT","Sự kiện bù trừ không hợp lệ.");
  var p=e.Payload.Deserialize<CompensationEvent>(Json)??throw new BusinessException(400,"INVALID_EVENT","Thiếu payload bù trừ.");
  if(p.PaymentId==Guid.Empty||p.ReservationId==Guid.Empty||p.Amount<0||p.ReservationId!=e.AggregateId||e.CorrelationId!=p.ReservationId)throw new BusinessException(400,"INVALID_EVENT","Payload bù trừ không hợp lệ.");
  return p;
 }
}