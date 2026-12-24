using System.Diagnostics;
using System.Diagnostics.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using OpenTelemetry.Metrics;
using OpenTelemetry.Exporter;
public static class CinemaTelemetry{
 public const string MeterName="CinemaBooking";
 public static readonly ActivitySource Source=new(MeterName);
 public static readonly Meter Meter=new(MeterName);
 public static readonly Counter<long> Retries=Meter.CreateCounter<long>("cinema.upstream.retries");
 public static readonly Counter<long> CircuitOpen=Meter.CreateCounter<long>("cinema.upstream.circuit_open");
 public static readonly Counter<long> RateLimited=Meter.CreateCounter<long>("cinema.gateway.rate_limited");
 public static readonly Histogram<double> UpstreamDuration=Meter.CreateHistogram<double>("cinema.upstream.duration","s");
 public static void Add(WebApplicationBuilder b,string service){
  if(!b.Configuration.GetValue<bool>("Telemetry:Enabled"))return;
  b.Services.AddOpenTelemetry().ConfigureResource(r=>r.AddService("cinema-"+service))
   .WithTracing(t=>t.AddAspNetCoreInstrumentation().AddSource(MeterName).AddSource("System.Net.Http").AddOtlpExporter())
   .WithMetrics(m=>m.AddAspNetCoreInstrumentation().AddMeter(MeterName,"System.Net.Http").AddOtlpExporter());
 }
}