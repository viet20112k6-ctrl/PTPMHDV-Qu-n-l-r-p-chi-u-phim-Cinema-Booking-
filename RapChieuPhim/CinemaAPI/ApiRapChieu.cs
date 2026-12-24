using DAL;
using Model;
public static class CinemaEndpoints {
 public static void Configure(WebApplicationBuilder b,bool requireDb){AuthEndpoints.ConfigureJwt(b);if(b.Environment.IsDevelopment()&&b.Configuration.GetValue<bool>("Cinema:UseMemoryForTests")&&!requireDb)b.Services.AddSingleton<ICinemaRepository,TestCinemaRepository>();else b.Services.AddSingleton<ICinemaRepository,CinemaRepository>();}
 static string Text(string? value,int max){var t=(value??"").Trim();if(t.Length<1||t.Length>max)throw new BusinessException(400,"INVALID_INPUT","Thông tin bắt buộc không hợp lệ.");return t;}
 static CinemaInput Validate(CinemaInput x)=>new(Text(x.Name,150),Text(x.Address,300));
 static AuditoriumInput Validate(AuditoriumInput x){if(x.CinemaId==Guid.Empty||x.TemplateId==Guid.Empty)throw new BusinessException(400,"INVALID_INPUT","Cần chọn rạp và mẫu ghế.");return new(x.CinemaId,x.TemplateId,Text(x.Name,100),Text(x.Format,30));}
 public static void Map(WebApplication app){
  app.UseAuthentication();app.UseAuthorization();
  var cinemas=app.MapGroup("/api/v1/cinemas");cinemas.MapGet("",async(ICinemaRepository r)=>Results.Ok(await r.Cinemas()));
  cinemas.MapPost("",async(CinemaInput i,ICinemaRepository r)=>Results.Ok(await r.SaveCinema(null,Validate(i)))).RequireAuthorization(p=>p.RequireRole("ADMIN"));
  cinemas.MapPut("/{id:guid}",async(Guid id,CinemaInput i,ICinemaRepository r)=>Results.Ok(await r.SaveCinema(id,Validate(i)))).RequireAuthorization(p=>p.RequireRole("ADMIN"));
  var templates=app.MapGroup("/api/v1/seat-templates");templates.MapGet("",async(ICinemaRepository r)=>Results.Ok(await r.Templates()));
  templates.MapPost("",async(TemplateInput i,ICinemaRepository r)=>Results.Ok(await r.AddTemplate(new(Text(i.Name,100),SeatLayout.Validate(i.Layout))))).RequireAuthorization(p=>p.RequireRole("ADMIN"));
  var rooms=app.MapGroup("/api/v1/auditoriums");rooms.MapGet("",async(ICinemaRepository r)=>Results.Ok(await r.Rooms()));
  rooms.MapPost("",async(AuditoriumInput i,ICinemaRepository r)=>Results.Ok(await r.SaveRoom(null,Validate(i)))).RequireAuthorization(p=>p.RequireRole("ADMIN"));
  rooms.MapPut("/{id:guid}",async(Guid id,AuditoriumInput i,ICinemaRepository r)=>Results.Ok(await r.SaveRoom(id,Validate(i)))).RequireAuthorization(p=>p.RequireRole("ADMIN"));
  rooms.MapGet("/{id:guid}/seats",async(Guid id,ICinemaRepository r)=>Results.Ok(await r.Seats(id)));
 }
}