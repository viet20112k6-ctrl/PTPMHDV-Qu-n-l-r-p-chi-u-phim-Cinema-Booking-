namespace Model;
public sealed record AuthUser(Guid Id,string Email,string FullName,string Role,Guid? CinemaId,string Status);
public sealed record AuthAccount(AuthUser User,string PasswordHash);
public sealed record RegisterRequest(string? Email,string? FullName,string? Password);
public sealed record LoginRequest(string? Email,string? Password);
public sealed record RefreshRequest(string? RefreshToken);
public sealed record StaffRequest(string? Email,string? FullName,string? Password,Guid CinemaId);
public sealed record AuthSession(string AccessToken,string RefreshToken,DateTimeOffset ExpiresAt,AuthUser User);