using DAL;
using Model;
namespace BLL;
public sealed class ServiceHealthCheck(PostgresDatabase db){
 public async Task<ServiceHealth> GetAsync(string service,bool requiresDb,CancellationToken ct=default){
  if(!db.Configured)return new(service,requiresDb?"DOWN":"DEVELOPMENT_NO_DB","NOT_CONFIGURED");
  var up=await db.PingAsync(ct);return new(service,up?"UP":"DOWN",up?"UP":"DOWN");
 }
}
