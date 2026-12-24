using System.Collections.Concurrent;
using System.Text.Json;
using Dapper;
using Npgsql;
using Model;
namespace DAL;
public sealed class TestEventBuffer{
 readonly ConcurrentQueue<EventEnvelope> events=new();
 public void Add(EventEnvelope e)=>events.Enqueue(e);
 public EventEnvelope[] Snapshot()=>events.ToArray();
}
// The outbox row is always inserted in the caller's business transaction.
public static class SagaOutbox{
 public static Task Write(NpgsqlConnection c,NpgsqlTransaction tx,EventEnvelope e)=>c.ExecuteAsync("INSERT INTO su_kien_cho_gui(ma_su_kien,ma_doi_tuong,loai_su_kien,phien_ban,noi_dung,ma_tuong_quan,xay_ra_luc) VALUES(@EventId,@AggregateId,@Type,@Version,CAST(@payload AS jsonb),@CorrelationId,@OccurredAt)",new{e.EventId,e.AggregateId,e.Type,e.Version,payload=e.Payload.GetRawText(),e.CorrelationId,e.OccurredAt},tx);
 public static async Task<bool> ClaimInbox(NpgsqlConnection c,NpgsqlTransaction tx,Guid id)=>await c.ExecuteAsync("INSERT INTO su_kien_da_xu_ly(ma_su_kien) VALUES(@id) ON CONFLICT DO NOTHING",new{id},tx)==1;
}