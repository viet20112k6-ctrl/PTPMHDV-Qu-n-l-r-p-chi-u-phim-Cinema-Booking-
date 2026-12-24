using DAL;
using Model;
public static class MovieEndpoints {
 public static void Configure(WebApplicationBuilder b,bool requireDb){
  AuthEndpoints.ConfigureJwt(b);
  if(b.Environment.IsDevelopment()&&b.Configuration.GetValue<bool>("Movie:UseMemoryForTests")&&!requireDb)b.Services.AddSingleton<IMovieRepository,TestMovieRepository>();
  else b.Services.AddSingleton<IMovieRepository,MovieRepository>();
 }
 static BusinessException Missing()=>new(404,"MOVIE_NOT_FOUND","Không tìm thấy phim.");
 static MovieInput Validate(MovieInput r){
  var title=(r.Title??"").Trim();var desc=(r.Description??"").Trim();var rating=(r.Rating??"").Trim().ToUpperInvariant();var ids=r.GenreIds??[];
  if(title.Length is <1 or >200||desc.Length>5000||r.DurationMinutes is <30 or >400||rating.Length is <1 or >12||ids.Length is <1 or >20||ids.Contains(Guid.Empty)||ids.Distinct().Count()!=ids.Length)
   throw new BusinessException(400,"INVALID_MOVIE","Tên phim, thời lượng 30–400 phút, phân loại và thể loại hợp lệ là bắt buộc.");
  return new(title,desc,r.DurationMinutes,rating,ids);
 }
 public static void Map(WebApplication app){
  app.UseAuthentication();app.UseAuthorization();
  var movies=app.MapGroup("/api/v1/movies");
  movies.MapGet("",async(IMovieRepository repo)=>Results.Ok(await repo.List()));
  movies.MapGet("/{id:guid}",async(Guid id,IMovieRepository repo)=>Results.Ok(await repo.Find(id)??throw Missing()));
  movies.MapPost("",async(MovieInput r,IMovieRepository repo)=>Results.Ok(await repo.Save(null,Validate(r)))).RequireAuthorization(p=>p.RequireRole("ADMIN"));
  movies.MapPut("/{id:guid}",async(Guid id,MovieInput r,IMovieRepository repo)=>Results.Ok(await repo.Save(id,Validate(r)))).RequireAuthorization(p=>p.RequireRole("ADMIN"));
  movies.MapDelete("/{id:guid}",async(Guid id,IMovieRepository repo)=>{if(!await repo.Retire(id))throw Missing();return Results.NoContent();}).RequireAuthorization(p=>p.RequireRole("ADMIN"));
  var genres=app.MapGroup("/api/v1/genres");
  genres.MapGet("",async(IMovieRepository repo)=>Results.Ok(await repo.Genres()));
  genres.MapPost("",async(GenreInput r,IMovieRepository repo)=>{var n=(r.Name??"").Trim();if(n.Length is <1 or >80)throw new BusinessException(400,"INVALID_GENRE","Tên thể loại từ 1–80 ký tự.");return Results.Ok(await repo.AddGenre(n));}).RequireAuthorization(p=>p.RequireRole("ADMIN"));
 }
}