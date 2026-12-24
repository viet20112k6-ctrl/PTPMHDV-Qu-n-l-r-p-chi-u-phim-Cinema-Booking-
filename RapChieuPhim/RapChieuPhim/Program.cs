var builder=WebApplication.CreateBuilder(args);var app=builder.Build();
app.UseDefaultFiles();app.UseStaticFiles();
app.MapGet("/health",()=>new {status="UP",service="frontend"});
app.MapGet("/",()=>Results.Content("<!doctype html><html lang='vi'><meta charset='utf-8'><title>Cinema Booking</title><h1>Cinema Booking</h1><p>UI dữ liệu giả sẽ được bổ sung ở mục 2.2.</p></html>","text/html; charset=utf-8"));
app.Run();
