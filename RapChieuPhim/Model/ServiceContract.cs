namespace Model;
public static class ServiceNames {
 public static readonly string[] All=["auth","movie","cinema","showtime","booking","payment","ticket","notification","report"];
 public static bool IsValid(string name)=>All.Contains(name,StringComparer.OrdinalIgnoreCase);
 // Tên cơ sở dữ liệu tiếng Việt dùng thống nhất với Docker Compose và database/.
 public static string DatabaseName(string name)=>name.ToLowerInvariant() switch {
  "auth" => "csdl_xac_thuc",
  "movie" => "csdl_phim",
  "cinema" => "csdl_rap",
  "showtime" => "csdl_suat_chieu",
  "booking" => "csdl_dat_ve",
  "payment" => "csdl_thanh_toan",
  "ticket" => "csdl_ve",
  "notification" => "csdl_thong_bao",
  "report" => "csdl_bao_cao",
  _ => throw new ArgumentException("Tên dịch vụ không hợp lệ.",nameof(name))
 };
}
public sealed record EventEnvelope(Guid EventId,string Type,int Version,Guid AggregateId,Guid CorrelationId,DateTimeOffset OccurredAt,System.Text.Json.JsonElement Payload);
public sealed record ServiceHealth(string Service,string Status,string Database);
public sealed class BusinessException(int status,string code,string message):Exception(message){public int Status{get;}=status;public string Code{get;}=code;}
