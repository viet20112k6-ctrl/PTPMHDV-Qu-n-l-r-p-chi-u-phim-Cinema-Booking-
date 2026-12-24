using BLL;
using DAL;
using Model;
public static class MovieEndpoints {
 public static void Configure(WebApplicationBuilder b,bool requireDb){
  AuthEndpoints.ConfigureJwt(b);
  if(b.Environment.IsDevelopment()&&b.Configuration.GetValue<bool>("Movie:UseMemoryForTests")&&!requireDb)b.Services.AddSingleton<IMovieRepository,TestMovieRepository>();
  else b.Services.AddSingleton<IMovieRepository,MovieRepository>();
  b.Services.AddScoped<IMovieBusiness,MovieBusiness>();
 }
 public static void Map(WebApplication app){
  app.UseAuthentication();app.UseAuthorization();
  var movies=app.MapGroup("/api/v1/movies");
  movies.MapGet("",async(IMovieBusiness business)=>Results.Ok(await business.List()));
  movies.MapGet("/search",async(string? keyword,Guid? genreId,int? page,int? pageSize,IMovieBusiness business)=>TypedResults.Ok(await business.Search(keyword,genreId,page,pageSize)))
   .WithSummary("Tìm kiếm phim có phân trang").WithDescription("Lọc tên phim và thể loại, chỉ trả phim đang chiếu. Trang mặc định 1, kích thước mặc định 10 (tối đa 100).").Produces(400);
  movies.MapGet("/{id:guid}",async(Guid id,IMovieBusiness business)=>Results.Ok(await business.Find(id)));
  movies.MapPost("",async(MovieInput r,IMovieBusiness business)=>Results.Ok(await business.Save(null,r))).RequireAuthorization(p=>p.RequireRole("ADMIN"));
  movies.MapPut("/{id:guid}",async(Guid id,MovieInput r,IMovieBusiness business)=>Results.Ok(await business.Save(id,r))).RequireAuthorization(p=>p.RequireRole("ADMIN"));
  movies.MapDelete("/{id:guid}",async(Guid id,IMovieBusiness business)=>{await business.Retire(id);return Results.NoContent();}).RequireAuthorization(p=>p.RequireRole("ADMIN"));
  var genres=app.MapGroup("/api/v1/genres");
  genres.MapGet("",async(IMovieBusiness business)=>Results.Ok(await business.Genres()));
  genres.MapPost("",async(GenreInput r,IMovieBusiness business)=>Results.Ok(await business.AddGenre(r))).RequireAuthorization(p=>p.RequireRole("ADMIN"));
 }
}
