using BLL;
using DAL;
using Model;
using Microsoft.AspNetCore.Diagnostics;
var builder=WebApplication.CreateBuilder(args);
var service=builder.Configuration["Service:Name"]??"auth";
CinemaTelemetry.Add(builder,service);
if(!ServiceNames.IsValid(service))throw new InvalidOperationException("Unknown Service:Name "+service);
var requireDb=builder.Configuration.GetValue("Service:RequireDatabase",false);
builder.Services.AddSingleton(new PostgresDatabase(builder.Configuration.GetConnectionString("ServiceDb")));
builder.Services.AddSingleton<ServiceHealthCheck>();
builder.Services.AddOpenApi(options=>options.AddDocumentTransformer((document,context,ct)=>{
 document.Info.Title=$"Cinema | {context.DocumentName}";
 // Chỉ đổi nhãn tài liệu Swagger, không đổi assembly Clime hay các đường dẫn API.
 if(document.Tags is not null){
  foreach(var tag in document.Tags.Where(t=>t.Name=="Clime").ToArray())document.Tags.Remove(tag);
 }
 document.Tags??=new HashSet<Microsoft.OpenApi.OpenApiTag>();
 if(!document.Tags.Any(t=>t.Name=="Cinema"))document.Tags.Add(new Microsoft.OpenApi.OpenApiTag{Name="Cinema"});
 foreach(var path in document.Paths.Values){
  if(path.Operations is null)continue;
  foreach(var operation in path.Operations.Values){
   if(operation.Tags is null)continue;
   foreach(var tag in operation.Tags.Where(t=>t.Reference.Id=="Clime").ToArray()){
    operation.Tags.Remove(tag);
    operation.Tags.Add(new Microsoft.OpenApi.OpenApiTagReference("Cinema",document));
   }
  }
 }
 return Task.CompletedTask;
}));
builder.Services.AddSingleton(new HttpResilienceOptions(5,TimeSpan.FromSeconds(15),2,TimeSpan.FromMilliseconds(100)));
builder.Services.AddTransient<UpstreamResilienceHandler>();
builder.Services.ConfigureHttpClientDefaults(b=>b.AddHttpMessageHandler<UpstreamResilienceHandler>());
if(service=="auth")AuthEndpoints.Configure(builder,requireDb);
if(service=="movie")MovieEndpoints.Configure(builder,requireDb);
if(service=="cinema")CinemaEndpoints.Configure(builder,requireDb);
if(service=="showtime")ShowtimeEndpoints.Configure(builder,requireDb);
if(service=="booking")BookingEndpoints.Configure(builder,requireDb);
if(service=="payment")PaymentEndpoints.Configure(builder,requireDb);
if(service=="ticket")TicketEndpoints.Configure(builder,requireDb);
if(service=="notification")NotificationEndpoints.Configure(builder,requireDb);
if(service=="report")ReportEndpoints.Configure(builder,requireDb);
if(service is "booking" or "payment" or "ticket" or "notification" or "report")SagaDispatcher.Configure(builder,service,requireDb);
var app=builder.Build();
app.UseExceptionHandler(h=>h.Run(async ctx=>{var error=ctx.Features.Get<IExceptionHandlerFeature>()?.Error;var e=error as BusinessException; if(error is Npgsql.NpgsqlException)e=new BusinessException(503,"DATABASE_UNAVAILABLE","Cơ sở dữ liệu chưa sẵn sàng.");ctx.Response.StatusCode=e?.Status??500;await ctx.Response.WriteAsJsonAsync(new {status=ctx.Response.StatusCode,code=e?.Code??"SERVER_ERROR",title=e?.Message??"Internal service error",traceId=ctx.TraceIdentifier});}));
app.Use(async (ctx,next)=>{
 try{await next(ctx);}
 catch(BusinessException e) when(!ctx.Response.HasStarted){ctx.Response.StatusCode=e.Status;await ctx.Response.WriteAsJsonAsync(new {status=e.Status,code=e.Code,title=e.Message,traceId=ctx.TraceIdentifier});}
});
app.MapGet("/health",async(ServiceHealthCheck check,CancellationToken ct)=>{var health=await check.GetAsync(service,requireDb,ct);return Results.Json(health,statusCode:health.Status=="DOWN"?503:200);});
if(app.Environment.IsDevelopment() || builder.Configuration.GetValue("ApiDocs:Enabled",false)){
 app.MapOpenApi();
 app.UseSwaggerUI(o=>{o.SwaggerEndpoint("/openapi/v1.json",$"Cinema Booking - {service}");o.DocumentTitle=$"Tài liệu API - {service}";});
}
if(service=="auth")await AuthEndpoints.Map(app);
if(service=="movie")MovieEndpoints.Map(app);
if(service=="cinema")CinemaEndpoints.Map(app);
if(service=="showtime")ShowtimeEndpoints.Map(app);
if(service=="booking")BookingEndpoints.Map(app);
if(service=="payment")PaymentEndpoints.Map(app);
if(service=="ticket")TicketEndpoints.Map(app);
if(service=="notification")NotificationEndpoints.Map(app);
if(service=="report")ReportEndpoints.Map(app);
if(service is "booking" or "payment" or "ticket" or "notification" or "report")SagaDispatcher.MapTestBridge(app,service,requireDb);
// Each independent process will register only its service's endpoints during Sprint 2–4.
app.MapGet("/service",()=>new {service,framework=".NET 10",database=ServiceNames.DatabaseName(service),stage="Sprint 1.2.1"});
app.Run();
