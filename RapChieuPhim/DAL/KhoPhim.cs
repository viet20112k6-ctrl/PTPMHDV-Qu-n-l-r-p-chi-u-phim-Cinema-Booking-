using Dapper;
using Model;
using Npgsql;
namespace DAL;
public interface IMovieRepository {
 Task<IReadOnlyList<Movie>> List();Task<MoviePage> Search(MovieSearchQuery query);Task<Movie?> Find(Guid id);Task<Movie> Save(Guid? id,MovieInput input);
 Task<bool> Retire(Guid id);Task<IReadOnlyList<Genre>> Genres();Task<Genre> AddGenre(string name);
}
public sealed class MovieRepository(PostgresDatabase db):IMovieRepository {
 const string SelectMovie="SELECT p.ma AS Id,p.ten_phim AS Title,p.mo_ta AS Description,p.thoi_luong_phut AS DurationMinutes,p.phan_loai_do_tuoi AS Rating,to_json(ARRAY(SELECT t.ma_the_loai FROM the_loai_phim t WHERE t.ma_phim=p.ma ORDER BY t.ma_the_loai))::text AS GenreJson,p.trang_thai AS Status FROM phim p";
 record MovieRow(Guid Id,string Title,string Description,int DurationMinutes,string Rating,string GenreJson,string Status){public Movie AsMovie()=>new(Id,Title,Description,DurationMinutes,Rating,System.Text.Json.JsonSerializer.Deserialize<Guid[]>(GenreJson)??[],Status);}
 async Task<NpgsqlConnection> Open()=>db.Configured?await db.OpenAsync():throw new BusinessException(503,"DATABASE_NOT_CONFIGURED","Chưa cấu hình cơ sở dữ liệu phim.");
 public async Task<IReadOnlyList<Movie>> List(){await using var c=await Open();return (await c.QueryAsync<MovieRow>(SelectMovie+" WHERE p.trang_thai='ACTIVE' ORDER BY p.ten_phim,p.ma")).Select(x=>x.AsMovie()).ToArray();}
 public async Task<MoviePage> Search(MovieSearchQuery query){
  await using var c=await Open();
  await using var tx=await c.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead);
  const string where=" WHERE p.trang_thai='ACTIVE' AND (@Keyword='' OR strpos(lower(p.ten_phim),lower(@Keyword))>0) AND (CAST(@GenreId AS uuid) IS NULL OR EXISTS(SELECT 1 FROM the_loai_phim t WHERE t.ma_phim=p.ma AND t.ma_the_loai=@GenreId))";
  var total=await c.ExecuteScalarAsync<long>("SELECT count(*) FROM phim p"+where,query,tx);
  var data=(await c.QueryAsync<MovieRow>(SelectMovie+where+" ORDER BY p.ten_phim,p.ma LIMIT @PageSize OFFSET @Offset",new{query.Keyword,query.GenreId,query.PageSize,Offset=(query.Page-1)*query.PageSize},tx)).Select(x=>x.AsMovie()).ToArray();
  await tx.CommitAsync();
  return new(total,query.Page,query.PageSize,data);
 }
 public async Task<Movie?> Find(Guid id){await using var c=await Open();return (await c.QuerySingleOrDefaultAsync<MovieRow>(SelectMovie+" WHERE p.ma=@id AND p.trang_thai='ACTIVE'",new{id}))?.AsMovie();}
 public async Task<Movie> Save(Guid? id,MovieInput input){
  await using var c=await Open();await using var tx=await c.BeginTransactionAsync();
  var genres=input.GenreIds!;var count=await c.ExecuteScalarAsync<long>("SELECT count(*) FROM the_loai WHERE ma=ANY(@genres)",new{genres},tx);
  if(count!=genres.Length)throw new BusinessException(400,"INVALID_GENRE","Thể loại không tồn tại.");
  var key=id??Guid.NewGuid();var args=new{key,input.Title,input.Description,input.DurationMinutes,input.Rating};
  int rows;
  if(id is null)rows=await c.ExecuteAsync("INSERT INTO phim(ma,ten_phim,mo_ta,thoi_luong_phut,phan_loai_do_tuoi) VALUES(@key,@Title,@Description,@DurationMinutes,@Rating)",args,tx);
  else rows=await c.ExecuteAsync("UPDATE phim SET ten_phim=@Title,mo_ta=@Description,thoi_luong_phut=@DurationMinutes,phan_loai_do_tuoi=@Rating,phien_ban=phien_ban+1,cap_nhat_luc=now() WHERE ma=@key AND trang_thai='ACTIVE'",args,tx);
  if(rows==0)throw new BusinessException(404,"MOVIE_NOT_FOUND","Không tìm thấy phim.");
  await c.ExecuteAsync("DELETE FROM the_loai_phim WHERE ma_phim=@key",new{key},tx);
  await c.ExecuteAsync("INSERT INTO the_loai_phim(ma_phim,ma_the_loai) SELECT @key,unnest(@genres)",new{key,genres},tx);
  var movie=(await c.QuerySingleAsync<MovieRow>(SelectMovie+" WHERE p.ma=@key",new{key},tx)).AsMovie();
  await tx.CommitAsync();return movie;
 }
 public async Task<bool> Retire(Guid id){await using var c=await Open();return await c.ExecuteAsync("UPDATE phim SET trang_thai='RETIRED',phien_ban=phien_ban+1,cap_nhat_luc=now() WHERE ma=@id AND trang_thai='ACTIVE'",new{id})==1;}
 public async Task<IReadOnlyList<Genre>> Genres(){await using var c=await Open();return (await c.QueryAsync<Genre>("SELECT ma AS Id,ten AS Name FROM the_loai ORDER BY ten")).AsList();}
 public async Task<Genre> AddGenre(string name){
  await using var c=await Open();
  try{return await c.QuerySingleAsync<Genre>("INSERT INTO the_loai(ten) VALUES(@name) RETURNING ma AS Id,ten AS Name",new{name});}
  catch(PostgresException e) when(e.SqlState==PostgresErrorCodes.UniqueViolation){throw new BusinessException(409,"GENRE_EXISTS","Thể loại đã tồn tại.");}
 }
}
// Kho dữ liệu tạm rõ ràng cho kiểm thử Development, không dùng khi triển khai.
public sealed class TestMovieRepository:IMovieRepository {
 readonly object sync=new();readonly Dictionary<Guid,Movie> movies=new();readonly Dictionary<Guid,Genre> genres=new();
 public Task<IReadOnlyList<Movie>> List(){lock(sync)return Task.FromResult<IReadOnlyList<Movie>>(movies.Values.Where(m=>m.Status=="ACTIVE").OrderBy(m=>m.Title).ToArray());}
 public Task<MoviePage> Search(MovieSearchQuery query){lock(sync){
  var rows=movies.Values.Where(m=>m.Status=="ACTIVE"&&(query.Keyword.Length==0||m.Title.Contains(query.Keyword,StringComparison.OrdinalIgnoreCase))&&(!query.GenreId.HasValue||m.GenreIds.Contains(query.GenreId.Value))).OrderBy(m=>m.Title,StringComparer.OrdinalIgnoreCase).ThenBy(m=>m.Id).ToArray();
  return Task.FromResult(new MoviePage(rows.LongLength,query.Page,query.PageSize,rows.Skip((query.Page-1)*query.PageSize).Take(query.PageSize).ToArray()));
 }}
 public Task<Movie?> Find(Guid id){lock(sync)return Task.FromResult(movies.TryGetValue(id,out var m)&&m.Status=="ACTIVE"?m:null);}
 public Task<Movie> Save(Guid? id,MovieInput input){lock(sync){
  if(input.GenreIds!.Any(g=>!genres.ContainsKey(g)))throw new BusinessException(400,"INVALID_GENRE","Thể loại không tồn tại.");
  if(id is Guid key&&(!movies.TryGetValue(key,out var existing)||existing.Status!="ACTIVE"))throw new BusinessException(404,"MOVIE_NOT_FOUND","Không tìm thấy phim.");
  var m=new Movie(id??Guid.NewGuid(),input.Title!,input.Description!,input.DurationMinutes,input.Rating!,input.GenreIds!,"ACTIVE");movies[m.Id]=m;return Task.FromResult(m);
 }}
 public Task<bool> Retire(Guid id){lock(sync){if(!movies.TryGetValue(id,out var m)||m.Status!="ACTIVE")return Task.FromResult(false);movies[id]=m with{Status="RETIRED"};return Task.FromResult(true);}}
 public Task<IReadOnlyList<Genre>> Genres(){lock(sync)return Task.FromResult<IReadOnlyList<Genre>>(genres.Values.OrderBy(g=>g.Name).ToArray());}
 public Task<Genre> AddGenre(string name){lock(sync){if(genres.Values.Any(g=>string.Equals(g.Name,name,StringComparison.OrdinalIgnoreCase)))throw new BusinessException(409,"GENRE_EXISTS","Thể loại đã tồn tại.");var g=new Genre(Guid.NewGuid(),name);genres.Add(g.Id,g);return Task.FromResult(g);}}
}
