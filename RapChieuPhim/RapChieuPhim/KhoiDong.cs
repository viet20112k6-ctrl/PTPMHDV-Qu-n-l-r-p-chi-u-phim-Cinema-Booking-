var builder=WebApplication.CreateBuilder(args);CinemaTelemetry.Add(builder,"frontend");var app=builder.Build();
app.UseDefaultFiles();app.UseStaticFiles();
app.MapGet("/health",()=>new {status="UP",service="frontend"});
app.MapFallbackToFile("index.html");app.Run();
