using Model;
var now=new DateTimeOffset(2026,12,24,12,0,0,TimeSpan.Zero);var p=new RefundPolicy(24,2,50,10000);
var checks=new[]{(TimeSpan.FromHours(24),80000m),(TimeSpan.FromHours(24)-TimeSpan.FromTicks(1),40000m),(TimeSpan.FromHours(2),40000m),(TimeSpan.FromHours(2)-TimeSpan.FromTicks(1),0m)};
foreach(var (remaining,expected) in checks){var value=RefundCalculator.Quote(80000,now+remaining,now,p).Amount;if(value!=expected)throw new Exception($"Boundary {remaining}: got {value}, expected {expected}");}
try{RefundCalculator.Validate(new(2,24,50,0));throw new Exception("Accepted invalid threshold");}catch(BusinessException e) when(e.Status==400){}
Console.WriteLine("PASS 5 refund policy boundary/validation checks");