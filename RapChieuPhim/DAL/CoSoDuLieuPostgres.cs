using Npgsql;
namespace DAL;
// Each service host receives only its own connection string. No credentials are embedded in source.
public sealed class PostgresDatabase: IAsyncDisposable {
 private readonly NpgsqlDataSource? _source;
 public bool Configured=>_source is not null;
 public PostgresDatabase(string? connectionString){if(!string.IsNullOrWhiteSpace(connectionString))_source=NpgsqlDataSource.Create(connectionString);}
 public async Task<NpgsqlConnection> OpenAsync(CancellationToken ct=default)=>_source is null?throw new InvalidOperationException("ServiceDb connection is not configured."):await _source.OpenConnectionAsync(ct);
 public async Task<bool> PingAsync(CancellationToken ct=default){
  if(_source is null)return false;try{await using var c=await OpenAsync(ct);await using var q=new NpgsqlCommand("SELECT 1",c);return (int)(await q.ExecuteScalarAsync(ct))! == 1;}catch(NpgsqlException){return false;}
 }
 public async ValueTask DisposeAsync(){if(_source!=null)await _source.DisposeAsync();}
}
