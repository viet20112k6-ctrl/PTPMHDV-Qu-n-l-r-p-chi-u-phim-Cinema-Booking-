using System.IdentityModel.Tokens.Jwt;
using System.Net.Mail;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using DAL;
using Model;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;

public sealed class AuthEndpoints(IAuthRepository repo, IConfiguration config) {
 private readonly IAuthRepository repository=repo;
 const string Issuer="CinemaBooking",Audience="CinemaBooking.Api";
 static readonly PasswordHasher<AuthUser> Hasher=new();
 static string Hash(string token)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
 static string NewRefresh()=>Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
 static BusinessException InvalidLogin()=>new(401,"INVALID_CREDENTIALS","Thông tin đăng nhập hoặc tài khoản không hợp lệ.");
 static bool ValidKey(string? k)=>Encoding.UTF8.GetByteCount(k??"")>=32&&!k!.StartsWith("replace-",StringComparison.OrdinalIgnoreCase);
 public static TokenValidationParameters Validation(string key)=>new(){
  ValidateIssuer=true,ValidIssuer=Issuer,ValidateAudience=true,ValidAudience=Audience,
  ValidateIssuerSigningKey=true,IssuerSigningKey=new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
  ValidateLifetime=true,RequireExpirationTime=true,ClockSkew=TimeSpan.FromSeconds(15),
  ValidAlgorithms=[SecurityAlgorithms.HmacSha256],NameClaimType="sub",RoleClaimType="role"
 };
 public static void Configure(WebApplicationBuilder b,bool requireDb) {
  if(b.Environment.IsDevelopment()&&b.Configuration.GetValue<bool>("Auth:UseMemoryForTests")&&!requireDb)b.Services.AddSingleton<IAuthRepository,TestAuthRepository>();
  else b.Services.AddSingleton<IAuthRepository,AuthRepository>();
  b.Services.AddSingleton<AuthEndpoints>();
  ConfigureJwt(b);
 }
 public static void ConfigureJwt(WebApplicationBuilder b){
  var key=b.Configuration["Secrets:Jwt"];
  // Không có khóa cấu hình: không cấp token, khóa ngẫu nhiên chỉ để từ chối token đến.
  var validationKey=ValidKey(key)?key!:Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
  b.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o=>{o.MapInboundClaims=false;o.TokenValidationParameters=Validation(validationKey);});
  b.Services.AddAuthorization();
 }
 public static async Task Map(WebApplication app) {
  app.UseAuthentication();app.UseAuthorization();
  app.Use(async (ctx,next)=>{if((ctx.Request.Path.StartsWithSegments("/api/v1/auth")||ctx.Request.Path.StartsWithSegments("/api/v1/users"))&&app.Services.GetRequiredService<IAuthRepository>() is AuthRepository&&!app.Services.GetRequiredService<PostgresDatabase>().Configured){await Results.Json(new {status=503,code="DATABASE_NOT_CONFIGURED",title="Chưa cấu hình cơ sở dữ liệu xác thực.",traceId=ctx.TraceIdentifier},statusCode:503).ExecuteAsync(ctx);return;}await next(ctx);});
  var auth=app.MapGroup("/api/v1/auth");
  auth.MapPost("/register",async(RegisterRequest r,AuthEndpoints a)=>Results.Json(await a.Register(r),statusCode:201));
  auth.MapPost("/login",async(LoginRequest r,AuthEndpoints a)=>Results.Ok(await a.Login(r)));
  auth.MapPost("/refresh",async(RefreshRequest r,AuthEndpoints a)=>Results.Ok(await a.Refresh(r)));
  auth.MapPost("/logout",async(RefreshRequest r,ClaimsPrincipal principal,AuthEndpoints a)=>{await a.Logout(r,principal);return Results.NoContent();}).RequireAuthorization();
  app.MapGet("/internal/users/{id:guid}",async(Guid id,HttpContext ctx,IAuthRepository r)=>{if(!SagaDispatcher.VerifySecret(app.Configuration["Secrets:InternalService"],ctx.Request.Headers["X-Cinema-Internal"]))return Results.StatusCode(403);var u=await r.Find(id);return u is null?Results.NotFound():Results.Ok(new TicketRecipient(u.Email,u.FullName));});
  var users=app.MapGroup("/api/v1/users").RequireAuthorization();
  users.MapGet("/me",async(ClaimsPrincipal p,AuthEndpoints a)=>Results.Ok(await a.Current(p)));
  users.MapGet("",async(ClaimsPrincipal p,AuthEndpoints a)=>{await a.CheckAdmin(p);return Results.Ok(await a.repository.List());}).RequireAuthorization(p=>p.RequireRole("ADMIN"));
  users.MapPost("/staff",async(StaffRequest r,ClaimsPrincipal p,AuthEndpoints a)=>{await a.CheckAdmin(p);if(r.CinemaId==Guid.Empty)throw new BusinessException(400,"INVALID_CINEMA","Mã rạp không hợp lệ.");return Results.Ok(await a.Create(r.Email,r.FullName,r.Password,"STAFF",r.CinemaId));}).RequireAuthorization(p=>p.RequireRole("ADMIN"));
  var email=app.Configuration["Auth:BootstrapAdminEmail"];
  var pwd=app.Configuration["Auth:BootstrapAdminPassword"];
  if(!string.IsNullOrWhiteSpace(email)&&!string.IsNullOrWhiteSpace(pwd)){
   var a=app.Services.GetRequiredService<AuthEndpoints>();a.Key();
   if(await a.repository.FindByEmail(email.Trim().ToLowerInvariant()) is null)
    try{await a.Create(email,"Quản trị viên",pwd,"ADMIN",null);}catch(BusinessException e) when(e.Code=="EMAIL_EXISTS"){}
  }
 }
 string Key(){var k=config["Secrets:Jwt"];if(!ValidKey(k))throw new BusinessException(503,"AUTH_NOT_CONFIGURED","Chưa cấu hình khóa ký JWT (tối thiểu 32 byte).");return k!;}
 static string Email(string? input) {
  string email=(input??"").Trim().ToLowerInvariant();
  if(email.Length>254||!MailAddress.TryCreate(email,out var parsed)||parsed.Address!=email)throw new BusinessException(400,"INVALID_EMAIL","Email không hợp lệ.");
  return email;
 }
 async Task<AuthUser> Create(string? email,string? name,string? password,string role,Guid? cinema) {
  var normalized=Email(email);name=(name??"").Trim();
  if(name.Length is <1 or >120||password is null||password.Length is <8 or >128)throw new BusinessException(400,"INVALID_USER","Họ tên 1–120 ký tự, mật khẩu 8–128 ký tự.");
  var u=new AuthUser(Guid.NewGuid(),normalized,name,role,cinema,"ACTIVE");
  return await repository.Create(u,Hasher.HashPassword(u,password));
 }
 async Task<AuthSession> Register(RegisterRequest r){Key();return await Issue(await Create(r.Email,r.FullName,r.Password,"CUSTOMER",null));}
 async Task<AuthSession> Login(LoginRequest r) {
  Key();
  if(r.Password is null||r.Password.Length>128)throw InvalidLogin();
  string email;try{email=Email(r.Email);}catch(BusinessException){throw InvalidLogin();}
  var a=await repository.FindByEmail(email);
  if(a is null||a.User.Status!="ACTIVE"||Hasher.VerifyHashedPassword(a.User,a.PasswordHash,r.Password)==PasswordVerificationResult.Failed)throw InvalidLogin();
  return await Issue(a.User);
 }
 async Task<AuthSession> Issue(AuthUser u) {
  var token=NewRefresh();
  await repository.StoreRefresh(u.Id,Hash(token),DateTimeOffset.UtcNow.AddDays(7));
  return Session(u,token);
 }
 AuthSession Session(AuthUser u,string refresh) {
  var expires=DateTimeOffset.UtcNow.AddMinutes(15);
  var claims=new List<Claim>{new("sub",u.Id.ToString()),new("email",u.Email),new("role",u.Role),new("jti",Guid.NewGuid().ToString())};
  if(u.CinemaId is Guid c)claims.Add(new("cinemaId",c.ToString()));
  var jwt=new JwtSecurityToken(Issuer,Audience,claims,expires:expires.UtcDateTime,signingCredentials:new(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key())),SecurityAlgorithms.HmacSha256));
  return new(new JwtSecurityTokenHandler().WriteToken(jwt),refresh,expires,u);
 }
 async Task<AuthSession> Refresh(RefreshRequest r) {
  Key();if(string.IsNullOrEmpty(r.RefreshToken)||r.RefreshToken.Length>256)throw InvalidLogin();
  var next=NewRefresh();var u=await repository.RotateRefresh(Hash(r.RefreshToken),Hash(next),DateTimeOffset.UtcNow.AddDays(7));
  return u is null?throw InvalidLogin():Session(u,next);
 }
 async Task<AuthUser> Current(ClaimsPrincipal p) {
  if(!Guid.TryParse(p.FindFirstValue("sub"),out var id))throw InvalidLogin();
  var u=await repository.Find(id);return u is null||u.Status!="ACTIVE"?throw InvalidLogin():u;
 }
 async Task CheckAdmin(ClaimsPrincipal p){if((await Current(p)).Role!="ADMIN")throw new BusinessException(403,"FORBIDDEN","Không đủ quyền.");}
 async Task Logout(RefreshRequest r,ClaimsPrincipal p) {
  var u=await Current(p);if(!string.IsNullOrEmpty(r.RefreshToken)&&r.RefreshToken.Length<=256)await repository.RevokeRefresh(u.Id,Hash(r.RefreshToken));
 }
}