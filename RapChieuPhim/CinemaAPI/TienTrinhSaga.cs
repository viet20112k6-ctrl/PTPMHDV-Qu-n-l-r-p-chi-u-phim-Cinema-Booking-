using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Confluent.Kafka;
using DAL;
using Dapper;
using Model;
public sealed class SagaDispatcher(IServiceProvider provider,IConfiguration config){
 public async Task Dispatch(EventEnvelope e){
  var service=config["Service:Name"]??"auth";
  if(service=="booking"&&SagaEvents.IsPaymentResult(e)){
   var released=await provider.GetRequiredService<IBookingRepository>().HandlePayment(e);
   if(released is not null)await provider.GetRequiredService<ISeatLocks>().Release(released.ShowtimeId,released.Id,released.Items.Select(x=>x.SeatId).ToArray());
  }else if(service=="booking"&&e.Type=="payment.exchange_settled"){var released=await provider.GetRequiredService<IBookingRepository>().HandleExchange(e);if(released is not null)await provider.GetRequiredService<ISeatLocks>().Release(released.ShowtimeId,released.Id,released.Items.Select(i=>i.SeatId).ToArray());}
  else if(service=="booking"&&e.Type=="payment.refunded")await provider.GetRequiredService<IBookingRepository>().HandleRefundResult(e);
  else if(service=="payment"&&e.Type=="booking.exchange_requested")await provider.GetRequiredService<IPaymentRepository>().SettleExchange(e);
  else if(service=="payment"&&e.Type=="booking.exchange_failed")await provider.GetRequiredService<IPaymentRepository>().CompensateExchange(e);
  else if(service=="ticket"&&(e.Type is "booking.exchanged" or "booking.exchange_failed"))await provider.GetRequiredService<ITicketRepository>().FinishExchange(e);
  else if(service=="payment"&&e.Type=="booking.refund_requested")await provider.GetRequiredService<IPaymentRepository>().HandleRefundRequest(e);
  else if(service=="ticket"&&e.Type=="booking.refunded")await provider.GetRequiredService<ITicketRepository>().CancelRefunded(e);
  else if(service=="payment"&&e.Type=="booking.payment_rejected")await provider.GetRequiredService<IPaymentRepository>().HandleCompensation(e);
  else if(service=="payment"&&e.Type=="booking.confirmed")await provider.GetRequiredService<IPaymentRepository>().HandleConfirmed(e);
  else if(service=="ticket"&&e.Type=="booking.confirmed")await provider.GetRequiredService<TicketIssuer>().Issue(e);
  else if(service=="notification"&&e.Type=="ticket.issued")await provider.GetRequiredService<NotificationHandler>().Handle(e);
  else if(service=="report"&&(e.Type is "booking.confirmed" or "booking.refunded" or "booking.exchanged"))await provider.GetRequiredService<ReportHandler>().Handle(e);
 }
 public static bool VerifySecret(string? expected,string? received){
  if(string.IsNullOrWhiteSpace(expected)||Encoding.UTF8.GetByteCount(expected)<32||expected.StartsWith("replace-",StringComparison.OrdinalIgnoreCase)||received is null)return false;
  return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected),Encoding.UTF8.GetBytes(received));
 }
 public static void Configure(WebApplicationBuilder b,string service,bool requireDb){
  b.Services.AddSingleton<TestEventBuffer>();b.Services.AddSingleton<SagaDispatcher>();
  if(!string.IsNullOrWhiteSpace(b.Configuration["Kafka:BootstrapServers"])&&!string.IsNullOrWhiteSpace(b.Configuration.GetConnectionString("ServiceDb"))&&!(b.Environment.IsDevelopment()&&!requireDb&&(b.Configuration.GetValue<bool>("Booking:UseMemoryForTests")||b.Configuration.GetValue<bool>("Payment:UseMemoryForTests")||b.Configuration.GetValue<bool>("Ticket:UseMemoryForTests")||b.Configuration.GetValue<bool>("Notification:UseMemoryForTests")||b.Configuration.GetValue<bool>("Report:UseMemoryForTests")))){
   b.Services.AddHostedService<KafkaOutboxWorker>();b.Services.AddHostedService<KafkaSagaConsumer>();
  }
 }
 public static void MapTestBridge(WebApplication app,string service,bool requireDb){
  var isMemory=service=="booking"?app.Configuration.GetValue<bool>("Booking:UseMemoryForTests"):service=="payment"?app.Configuration.GetValue<bool>("Payment:UseMemoryForTests"):service=="ticket"?app.Configuration.GetValue<bool>("Ticket:UseMemoryForTests"):service=="notification"?app.Configuration.GetValue<bool>("Notification:UseMemoryForTests"):app.Configuration.GetValue<bool>("Report:UseMemoryForTests");
  if(!app.Environment.IsDevelopment()||requireDb||!isMemory||!app.Configuration.GetValue<bool>("Saga:UseTestBridge"))return;
  bool Allowed(HttpContext ctx)=>VerifySecret(app.Configuration["Secrets:SagaTestBridge"],ctx.Request.Headers["X-Saga-Test-Key"]);
  app.MapGet("/__test/events",(HttpContext ctx,TestEventBuffer events)=>Allowed(ctx)?Results.Ok(events.Snapshot()):Results.Unauthorized());
  app.MapPost("/__test/events/consume",async(HttpContext ctx,EventEnvelope e,SagaDispatcher d)=>{if(!Allowed(ctx))return Results.Unauthorized();await d.Dispatch(e);return Results.NoContent();});
 }
}
public sealed class KafkaOutboxWorker(PostgresDatabase db,IConfiguration config,ILogger<KafkaOutboxWorker> log):BackgroundService{
 record OutboxRow(Guid EventId,Guid AggregateId,string Type,int Version,string Payload,Guid CorrelationId,DateTime OccurredAt,int Attempts);
 protected override async Task ExecuteAsync(CancellationToken ct){
  await Task.Yield();
  using var producer=new ProducerBuilder<string,string>(new ProducerConfig{BootstrapServers=config["Kafka:BootstrapServers"],EnableIdempotence=true,Acks=Acks.All,MessageTimeoutMs=10000}).Build();
  while(!ct.IsCancellationRequested){
   try{
    await using var c=await db.OpenAsync(ct);await using var tx=await c.BeginTransactionAsync(ct);
    var row=await c.QuerySingleOrDefaultAsync<OutboxRow>("SELECT ma_su_kien AS EventId,ma_doi_tuong AS AggregateId,loai_su_kien AS Type,phien_ban AS Version,noi_dung::text AS Payload,ma_tuong_quan AS CorrelationId,xay_ra_luc AS OccurredAt,so_lan_thu AS Attempts FROM su_kien_cho_gui WHERE gui_luc IS NULL AND thu_lai_luc<=now() ORDER BY xay_ra_luc LIMIT 1 FOR UPDATE SKIP LOCKED",transaction:tx);
    if(row is null){await tx.CommitAsync(ct);await Task.Delay(500,ct);continue;}
    try{using var payload=JsonDocument.Parse(row.Payload);var e=new EventEnvelope(row.EventId,row.Type,1,row.AggregateId,row.CorrelationId,new DateTimeOffset(DateTime.SpecifyKind(row.OccurredAt,DateTimeKind.Utc)),payload.RootElement.Clone());
     await producer.ProduceAsync(SagaEvents.Topic,new Message<string,string>{Key=e.AggregateId.ToString(),Value=JsonSerializer.Serialize(e,SagaEvents.Json)},ct);
     await c.ExecuteAsync("UPDATE su_kien_cho_gui SET gui_luc=now() WHERE ma_su_kien=@EventId",row,tx);
    }catch(Exception ex) when(!ct.IsCancellationRequested){
     var retry=DateTime.UtcNow.AddSeconds(Math.Min(300,Math.Pow(2,Math.Min(row.Attempts+1,8))));
     await c.ExecuteAsync("UPDATE su_kien_cho_gui SET so_lan_thu=so_lan_thu+1,thu_lai_luc=@retry WHERE ma_su_kien=@EventId",new{row.EventId,retry},tx);
     log.LogWarning(ex,"Outbox chưa gửi được {EventId}; sẽ thử lại.",row.EventId);
    }
    await tx.CommitAsync(ct);
   }catch(OperationCanceledException) when(ct.IsCancellationRequested){break;}
    catch(Exception ex){log.LogWarning(ex,"Outbox tạm thời không truy cập được.");await Task.Delay(2000,ct);}
  }
 }
}
public sealed class KafkaSagaConsumer(SagaDispatcher dispatch,IConfiguration config,ILogger<KafkaSagaConsumer> log):BackgroundService{
 protected override async Task ExecuteAsync(CancellationToken ct){
  await Task.Yield();
  string service=config["Service:Name"]??"auth",broker=config["Kafka:BootstrapServers"]!;
  using var consumer=new ConsumerBuilder<string,string>(new ConsumerConfig{BootstrapServers=broker,GroupId="cinema-saga-"+service+"-v1",AutoOffsetReset=AutoOffsetReset.Earliest,EnableAutoCommit=false}).Build();
  using var dlq=new ProducerBuilder<string,string>(new ProducerConfig{BootstrapServers=broker,EnableIdempotence=true,Acks=Acks.All,MessageTimeoutMs=10000}).Build();
  consumer.Subscribe(SagaEvents.Topic);
  try{while(!ct.IsCancellationRequested){
   ConsumeResult<string,string> result;try{result=consumer.Consume(ct);}catch(ConsumeException e){log.LogWarning(e,"Kafka consumer tạm lỗi.");await Task.Delay(1000,ct);continue;}
   bool complete=false;Exception? last=null;
   for(int attempt=0;attempt<5&&!complete;attempt++){
    try{var e=JsonSerializer.Deserialize<EventEnvelope>(result.Message.Value,SagaEvents.Json)??throw new JsonException("Empty event");await dispatch.Dispatch(e);consumer.Commit(result);complete=true;}
    catch(Exception ex) when(!ct.IsCancellationRequested){last=ex;log.LogWarning(ex,"Lỗi xử lý sự kiện Kafka, lần {Attempt}.",attempt+1);await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2,attempt)),ct);}
   }
   if(!complete&&!ct.IsCancellationRequested){
    try{await dlq.ProduceAsync(SagaEvents.DeadLetterTopic,new Message<string,string>{Key=result.Message.Key,Value=JsonSerializer.Serialize(new{service,reason=last?.GetType().Name,original=result.Message.Value},SagaEvents.Json)},ct);consumer.Commit(result);}
    catch(Exception ex) when(!ct.IsCancellationRequested){log.LogWarning(ex,"Chưa gửi được DLQ; sẽ xử lý lại offset.");consumer.Seek(result.TopicPartitionOffset);await Task.Delay(3000,ct);}
   }
  }}catch(OperationCanceledException) when(ct.IsCancellationRequested){}finally{consumer.Close();}
 }
}