using System.Threading.RateLimiting;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
var builder=WebApplication.CreateBuilder(args);
// Allow a burst of new TCP connections during seat contention.
builder.WebHost.UseSockets(o=>o.Backlog=2048);
var key=builder.Configuration["Secrets:Jwt"];
if(Encoding.UTF8.GetByteCount(key??"")<32||key!.StartsWith("replace-",StringComparison.OrdinalIgnoreCase))key=Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o=>{
 o.MapInboundClaims=false;
 o.TokenValidationParameters=new(){ValidateIssuer=true,ValidIssuer="CinemaBooking",ValidateAudience=true,ValidAudience="CinemaBooking.Api",ValidateIssuerSigningKey=true,IssuerSigningKey=new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key!)),ValidateLifetime=true,RequireExpirationTime=true,ClockSkew=TimeSpan.FromSeconds(15),ValidAlgorithms=[SecurityAlgorithms.HmacSha256],NameClaimType="sub",RoleClaimType="role"};
});
builder.Services.AddAuthorization(o=>{
 o.AddPolicy("Authenticated",p=>p.RequireAuthenticatedUser());
 o.AddPolicy("Admin",p=>p.RequireRole("ADMIN"));
 o.AddPolicy("Staff",p=>p.RequireRole("STAFF","ADMIN"));
});
builder.Services.AddReverseProxy().LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));
builder.Services.AddRateLimiter(o=>{o.RejectionStatusCode=429;o.AddPolicy("gateway",ctx=>RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString()??"unknown",_=>new FixedWindowRateLimiterOptions{PermitLimit=1000,Window=TimeSpan.FromMinutes(1),QueueLimit=0}));o.GlobalLimiter=PartitionedRateLimiter.Create<HttpContext,string>(ctx=>ctx.Request.Path.StartsWithSegments("/api/v1/auth")?RateLimitPartition.GetFixedWindowLimiter("auth:"+(ctx.Connection.RemoteIpAddress?.ToString()??"unknown"),_=>new FixedWindowRateLimiterOptions{PermitLimit=30,Window=TimeSpan.FromMinutes(1),QueueLimit=0}):RateLimitPartition.GetNoLimiter("other"));});
var app=builder.Build();app.UseRateLimiter();app.UseAuthentication();app.UseAuthorization();
app.MapGet("/gateway-health",()=>new {status="UP",service="gateway"});
app.MapReverseProxy().RequireRateLimiting("gateway");
app.Run();