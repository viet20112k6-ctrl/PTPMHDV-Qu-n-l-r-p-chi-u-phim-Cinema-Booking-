using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
var builder=WebApplication.CreateBuilder(args);
builder.Services.AddReverseProxy().LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));
builder.Services.AddRateLimiter(o=>{o.RejectionStatusCode=429;o.AddPolicy("gateway",ctx=>RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString()??"unknown",_=>new FixedWindowRateLimiterOptions{PermitLimit=1000,Window=TimeSpan.FromMinutes(1),QueueLimit=0}));});
var app=builder.Build();app.UseRateLimiter();
app.MapGet("/gateway-health",()=>new {status="UP",service="gateway"});
app.MapReverseProxy().RequireRateLimiting("gateway");
app.Run();
