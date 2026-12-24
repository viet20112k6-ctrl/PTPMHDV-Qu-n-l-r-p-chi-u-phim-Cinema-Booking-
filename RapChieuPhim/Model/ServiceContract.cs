namespace Model;
public static class ServiceNames {
 public static readonly string[] All=["auth","movie","cinema","showtime","booking","payment","ticket","notification","report"];
 public static bool IsValid(string name)=>All.Contains(name,StringComparer.OrdinalIgnoreCase);
}
public sealed record EventEnvelope(Guid EventId,string Type,int Version,Guid AggregateId,Guid CorrelationId,DateTimeOffset OccurredAt,System.Text.Json.JsonElement Payload);
public sealed record ServiceHealth(string Service,string Status,string Database);
public sealed class BusinessException(int status,string code,string message):Exception(message){public int Status{get;}=status;public string Code{get;}=code;}
