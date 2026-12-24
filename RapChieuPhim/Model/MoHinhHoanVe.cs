namespace Model;
public sealed record RefundPolicy(int FullHours,int PartialHours,decimal PartialPercent,decimal ExchangeFee);
public sealed record RefundQuote(decimal Amount,string Reason);
public sealed record RefundLock(Guid UserId,Guid RefundId,int ExpectedCount,bool Exchange=false);
public sealed record RefundRequested(Guid ReservationId,Guid RefundId,Guid PaymentId,decimal Amount,Guid UserId);
public sealed record RefundResult(Guid PaymentId,Guid ReservationId,Guid RefundId,decimal Amount);
public sealed record RefundPayment(Guid Id,Guid ReservationId,Guid PaymentId,decimal Amount,string Status);
public static class RefundCalculator{
 public static RefundQuote Quote(decimal total,DateTimeOffset starts,DateTimeOffset now,RefundPolicy p){
  var remaining=starts-now;
  if(remaining>=TimeSpan.FromHours(p.FullHours))return new(total,"Hoàn 100% theo chính sách.");
  if(remaining>=TimeSpan.FromHours(p.PartialHours))return new(decimal.Round(total*p.PartialPercent/100,0,MidpointRounding.AwayFromZero),$"Hoàn {p.PartialPercent}% theo chính sách.");
  return new(0,"Quá hạn hoàn vé.");
 }
 public static RefundPolicy Validate(RefundPolicy p){
  if(p.FullHours<=p.PartialHours||p.FullHours>720||p.PartialHours<0||p.PartialPercent is <0 or >100||decimal.Round(p.PartialPercent,2)!=p.PartialPercent||p.ExchangeFee is <0 or >10000000||decimal.Truncate(p.ExchangeFee)!=p.ExchangeFee)throw new BusinessException(400,"INVALID_POLICY","Chính sách hoàn/đổi không hợp lệ.");
  return p;
 }
}