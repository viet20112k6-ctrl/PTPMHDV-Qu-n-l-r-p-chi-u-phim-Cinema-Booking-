using BLL;
using DAL;
using Model;
using Microsoft.AspNetCore.Diagnostics;
var builder=WebApplication.CreateBuilder(args);
var service=builder.Configuration["Service:Name"]??"auth";
if(!ServiceNames.IsValid(service))throw new InvalidOperationException("Unknown Service:Name "+service);
var requireDb=builder.Configuration.GetValue("Service:RequireDatabase",false);
builder.Services.AddSingleton(new PostgresDatabase(builder.Configuration.GetConnectionString("ServiceDb")));
builder.Services.AddSingleton<ServiceHealthCheck>();
builder.Services.AddOpenApi();
var app=builder.Build();
app.UseExceptionHandler(h=>h.Run(async ctx=>{var e=ctx.Features.Get<IExceptionHandlerFeature>()?.Error as BusinessException;ctx.Response.StatusCode=e?.Status??500;await ctx.Response.WriteAsJsonAsync(new {status=ctx.Response.StatusCode,code=e?.Code??"SERVER_ERROR",title=e?.Message??"Internal service error",traceId=ctx.TraceIdentifier});}));
app.MapGet("/health",async(ServiceHealthCheck check,CancellationToken ct)=>{var health=await check.GetAsync(service,requireDb,ct);return Results.Json(health,statusCode:health.Status=="DOWN"?503:200);});
app.MapOpenApi();
// Each independent process will register only its service's endpoints during Sprint 2–4.
app.MapGet("/service",()=>new {service,framework=".NET 10",database=ServiceNames.DatabaseName(service),stage="Sprint 1.2.1"});
app.Run();
