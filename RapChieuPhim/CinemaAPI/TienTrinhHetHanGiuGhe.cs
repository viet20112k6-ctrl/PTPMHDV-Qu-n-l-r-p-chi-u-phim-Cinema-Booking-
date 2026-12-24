using DAL;
public sealed record BookingTiming(TimeSpan HoldTime,TimeSpan SweepInterval);
public sealed class BookingExpiryWorker(IBookingRepository repo,BookingTiming timing,ILogger<BookingExpiryWorker> logger):BackgroundService {
 protected override async Task ExecuteAsync(CancellationToken stoppingToken){
  using var timer=new PeriodicTimer(timing.SweepInterval);
  do{
   try{var count=await repo.Expire();if(count>0)logger.LogInformation("Booking expiry worker released {Count} expired reservation(s).",count);}
   catch(Exception e) when(!stoppingToken.IsCancellationRequested){logger.LogWarning(e,"Tạm thời chưa dọn được đơn hết hạn; sẽ thử lại.");}
  }while(await timer.WaitForNextTickAsync(stoppingToken));
 }
}