using System.Threading.RateLimiting;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
var builder=WebApplication.CreateBuilder(args);
CinemaTelemetry.Add(builder,"gateway");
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
var holdLimit=Math.Clamp(builder.Configuration.GetValue("Gateway:HoldPerMinute",15),1,1000);
builder.Services.AddRateLimiter(o=>{
 o.RejectionStatusCode=429;
 o.OnRejected=async (ctx,ct)=>{CinemaTelemetry.RateLimited.Add(1);ctx.HttpContext.Response.StatusCode=429;if(ctx.Lease.TryGetMetadata(MetadataName.RetryAfter,out var retry))ctx.HttpContext.Response.Headers.RetryAfter=Math.Max(1,(int)Math.Ceiling(retry.TotalSeconds)).ToString();await ctx.HttpContext.Response.WriteAsJsonAsync(new{status=429,code="RATE_LIMITED",title="Quá nhiều yêu cầu. Vui lòng thử lại sau.",traceId=ctx.HttpContext.TraceIdentifier},ct);};
 o.AddPolicy("gateway",ctx=>RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString()??"unknown",_=>new FixedWindowRateLimiterOptions{PermitLimit=1000,Window=TimeSpan.FromMinutes(1),QueueLimit=0}));
 o.GlobalLimiter=PartitionedRateLimiter.Create<HttpContext,string>(ctx=>{
  var ip=ctx.Connection.RemoteIpAddress?.ToString()??"unknown";
  if(ctx.Request.Path.StartsWithSegments("/api/v1/auth"))return RateLimitPartition.GetFixedWindowLimiter("auth:"+ip,_=>new FixedWindowRateLimiterOptions{PermitLimit=30,Window=TimeSpan.FromMinutes(1),QueueLimit=0});
  if(HttpMethods.IsPost(ctx.Request.Method)&&ctx.Request.Path.Equals("/api/v1/bookings/hold",StringComparison.OrdinalIgnoreCase)){
   var sub=ctx.User.Identity?.IsAuthenticated==true?ctx.User.FindFirst("sub")?.Value:null;
   return RateLimitPartition.GetFixedWindowLimiter("hold:"+(sub??ip),_=>new FixedWindowRateLimiterOptions{PermitLimit=holdLimit,Window=TimeSpan.FromMinutes(1),QueueLimit=0});
  }
  return RateLimitPartition.GetNoLimiter("other");
 });
});
var app=builder.Build();app.UseAuthentication();app.UseRateLimiter();app.UseAuthorization();
app.MapGet("/gateway-health",()=>new {status="UP",service="gateway"});
app.MapReverseProxy().RequireRateLimiting("gateway");
app.Run();