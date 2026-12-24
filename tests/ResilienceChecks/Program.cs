using System.Net;
using System.Diagnostics;
using System.Diagnostics.Metrics;
long retry=0,opened=0,recorded=0,spans=0;using var listener=new MeterListener();listener.InstrumentPublished=(i,l)=>{if(i.Meter.Name==CinemaTelemetry.MeterName)l.EnableMeasurementEvents(i);};listener.SetMeasurementEventCallback<long>((i,v,t,s)=>{if(i.Name=="cinema.upstream.retries")retry+=v;if(i.Name=="cinema.upstream.circuit_open")opened+=v;});listener.SetMeasurementEventCallback<double>((i,v,t,s)=>{if(i.Name=="cinema.upstream.duration")recorded++;});listener.Start();using var activityListener=new ActivityListener{ShouldListenTo=s=>s.Name==CinemaTelemetry.MeterName,Sample=(ref ActivityCreationOptions<ActivityContext> _)=>ActivitySamplingResult.AllDataAndRecorded,ActivityStarted=_=>spans++};ActivitySource.AddActivityListener(activityListener);
var options=new HttpResilienceOptions(2,TimeSpan.FromMilliseconds(150),2,TimeSpan.FromMilliseconds(5));
var fake=new FakeHandler();using var handler=new UpstreamResilienceHandler(options){InnerHandler=fake};using var client=new HttpClient(handler);
fake.Statuses.Enqueue(HttpStatusCode.ServiceUnavailable);fake.Statuses.Enqueue(HttpStatusCode.OK);
using(var first=await client.GetAsync("http://example.test/"))Assert(first.StatusCode==HttpStatusCode.OK&&fake.Count==2,"GET retries once");
fake.Statuses.Enqueue(HttpStatusCode.ServiceUnavailable);
using(var post=await client.PostAsync("http://example.test/",new StringContent("x")))Assert(post.StatusCode==HttpStatusCode.ServiceUnavailable&&fake.Count==3,"POST is not retried");
for(int i=0;i<3;i++)fake.Statuses.Enqueue(HttpStatusCode.ServiceUnavailable);
using(var last=await client.GetAsync("http://example.test/"))Assert(last.StatusCode==HttpStatusCode.ServiceUnavailable&&fake.Count==6,"GET failure after two retries");
using(var circuit=await client.GetAsync("http://example.test/"))Assert(circuit.StatusCode==HttpStatusCode.ServiceUnavailable&&fake.Count==6,"open circuit does not call upstream");
await Task.Delay(200);fake.Statuses.Enqueue(HttpStatusCode.OK);
using(var probe=await client.GetAsync("http://example.test/"))Assert(probe.StatusCode==HttpStatusCode.OK&&fake.Count==7,"half-open recovery");
using(var next=await client.GetAsync("http://example.test/"))Assert(next.StatusCode==HttpStatusCode.OK&&fake.Count==8,"closed after recovery");
Console.WriteLine("PASS 6 resilience checks");Assert(retry==3&&opened==1&&recorded==5&&spans==5,"OpenTelemetry instrumentation emits retries, circuit, duration and spans");
static void Assert(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine("PASS "+label);}
sealed class FakeHandler:HttpMessageHandler{
 public int Count;public Queue<HttpStatusCode> Statuses=new();
 protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct){Count++;return Task.FromResult(new HttpResponseMessage(Statuses.TryDequeue(out var s)?s:HttpStatusCode.OK));}
}