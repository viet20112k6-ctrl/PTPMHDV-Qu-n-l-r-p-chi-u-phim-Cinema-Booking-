using System.Net;
using System.Diagnostics;
using System.Net.Http;
public sealed record HttpResilienceOptions(int FailureThreshold,TimeSpan OpenDuration,int ReadRetries,TimeSpan FirstDelay);
public sealed class UpstreamResilienceHandler(HttpResilienceOptions options):DelegatingHandler{
 readonly object sync=new();int failures;DateTimeOffset openUntil;bool probeRunning;
 static bool Transient(HttpStatusCode status)=>status is HttpStatusCode.RequestTimeout or HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout;
 HttpResponseMessage OpenResponse()=>new(HttpStatusCode.ServiceUnavailable){Content=new StringContent("""{"status":503,"code":"CIRCUIT_OPEN","title":"Upstream service temporarily unavailable."}""",System.Text.Encoding.UTF8,"application/json")};
 bool Enter(out bool probe){
  lock(sync){probe=false;var now=DateTimeOffset.UtcNow;if(openUntil==default)return true;if(now<openUntil||probeRunning)return false;probeRunning=true;probe=true;return true;}
 }
 void Result(bool failed,bool probe){
  lock(sync){
   if(probe){probeRunning=false;if(failed){failures=options.FailureThreshold;openUntil=DateTimeOffset.UtcNow+options.OpenDuration;}else{failures=0;openUntil=default;}return;}
   if(openUntil!=default)return;
   if(failed){if(++failures>=options.FailureThreshold)openUntil=DateTimeOffset.UtcNow+options.OpenDuration;}else failures=0;
  }
 }
 static HttpRequestMessage CopyRead(HttpRequestMessage src){var c=new HttpRequestMessage(src.Method,src.RequestUri){Version=src.Version,VersionPolicy=src.VersionPolicy};foreach(var h in src.Headers)c.Headers.TryAddWithoutValidation(h.Key,h.Value);return c;}
 protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct){
  if(!Enter(out var probe)){CinemaTelemetry.CircuitOpen.Add(1);return OpenResponse();}
  using var activity=CinemaTelemetry.Source.StartActivity("cinema.upstream",ActivityKind.Client);activity?.SetTag("http.request.method",request.Method.Method);activity?.SetTag("server.address",request.RequestUri?.Host);long start=Stopwatch.GetTimestamp();
  bool read=request.Method==HttpMethod.Get||request.Method==HttpMethod.Head;int retries=read&&!probe?options.ReadRetries:0;
  try{
   for(int attempt=0;;attempt++){
    try{
     HttpResponseMessage response;
     if(attempt==0)response=await base.SendAsync(request,ct);else{using var retry=CopyRead(request);response=await base.SendAsync(retry,ct);}
     bool transient=Transient(response.StatusCode);
     if(!transient||attempt>=retries){Result(transient,probe);activity?.SetTag("http.response.status_code",(int)response.StatusCode);return response;}
     response.Dispose();
    }catch(HttpRequestException) when(attempt<retries){}
    CinemaTelemetry.Retries.Add(1);await Task.Delay(options.FirstDelay*Math.Pow(2,attempt),ct);
   }
  }catch(HttpRequestException){Result(true,probe);throw;}
   catch(OperationCanceledException){Result(true,probe);throw;}
   catch{Result(true,probe);throw;}
  finally{CinemaTelemetry.UpstreamDuration.Record(Stopwatch.GetElapsedTime(start).TotalSeconds);}
 }
}