using System.Text.Json;
using Dapper;
using Model;
using Npgsql;
namespace DAL;
public interface ICinemaRepository {
 Task<IReadOnlyList<Cinema>> Cinemas();Task<Cinema> SaveCinema(Guid? id,CinemaInput input);
 Task<IReadOnlyList<SeatTemplate>> Templates();Task<SeatTemplate> AddTemplate(TemplateInput input);
 Task<IReadOnlyList<Auditorium>> Rooms();Task<Auditorium> SaveRoom(Guid? id,AuditoriumInput input);
 Task<IReadOnlyList<Seat>> Seats(Guid room);
}
public sealed class CinemaRepository(PostgresDatabase db):ICinemaRepository {
 const string CinemaFields="ma AS Id,ten AS Name,dia_chi AS Address";
 const string RoomFields="ma AS Id,ma_rap AS CinemaId,ma_mau AS TemplateId,ten AS Name,dinh_dang AS Format,dang_hoat_dong AS Active";
 const string TemplateFields="ma AS Id,ten AS Name,so_do::text AS LayoutJson";
 record TemplateRow(Guid Id,string Name,string LayoutJson){public SeatTemplate ToTemplate()=>new(Id,Name,JsonSerializer.Deserialize<string[][]>(LayoutJson)!);}
 async Task<NpgsqlConnection> Open()=>db.Configured?await db.OpenAsync():throw new BusinessException(503,"DATABASE_NOT_CONFIGURED","Chưa cấu hình cơ sở dữ liệu rạp.");
 public async Task<IReadOnlyList<Cinema>> Cinemas(){await using var c=await Open();return (await c.QueryAsync<Cinema>($"SELECT {CinemaFields} FROM rap_chieu ORDER BY ten")).AsList();}
 public async Task<Cinema> SaveCinema(Guid? id,CinemaInput input){await using var c=await Open();var key=id??Guid.NewGuid();
  var sql=id is null?$"INSERT INTO rap_chieu(ma,ten,dia_chi) VALUES(@key,@Name,@Address) RETURNING {CinemaFields}":$"UPDATE rap_chieu SET ten=@Name,dia_chi=@Address WHERE ma=@key RETURNING {CinemaFields}";
  return await c.QuerySingleOrDefaultAsync<Cinema>(sql,new{key,input.Name,input.Address})??throw new BusinessException(404,"CINEMA_NOT_FOUND","Không tìm thấy rạp.");
 }
 public async Task<IReadOnlyList<SeatTemplate>> Templates(){await using var c=await Open();return (await c.QueryAsync<TemplateRow>($"SELECT {TemplateFields} FROM mau_so_do_ghe ORDER BY ten")).Select(x=>x.ToTemplate()).ToArray();}
 public async Task<SeatTemplate> AddTemplate(TemplateInput input){await using var c=await Open();var row=await c.QuerySingleAsync<TemplateRow>($"INSERT INTO mau_so_do_ghe(ten,so_do) VALUES(@Name,CAST(@layout AS jsonb)) RETURNING {TemplateFields}",new{input.Name,layout=JsonSerializer.Serialize(input.Layout)});return row.ToTemplate();}
 public async Task<IReadOnlyList<Auditorium>> Rooms(){await using var c=await Open();return (await c.QueryAsync<Auditorium>($"SELECT {RoomFields} FROM phong_chieu ORDER BY ten")).AsList();}
 public async Task<Auditorium> SaveRoom(Guid? id,AuditoriumInput input){
  await using var c=await Open();await using var tx=await c.BeginTransactionAsync();Auditorium result;
  try{
   if(id is Guid key){
    var old=await c.QuerySingleOrDefaultAsync<Auditorium>($"SELECT {RoomFields} FROM phong_chieu WHERE ma=@key FOR UPDATE",new{key},tx)??throw RoomMissing();
    if(old.CinemaId!=input.CinemaId||old.TemplateId!=input.TemplateId)throw Immutable();
    result=await c.QuerySingleAsync<Auditorium>($"UPDATE phong_chieu SET ten=@Name,dinh_dang=@Format WHERE ma=@key RETURNING {RoomFields}",new{key,input.Name,input.Format},tx);
   }else{
    if(!await c.ExecuteScalarAsync<bool>("SELECT EXISTS(SELECT 1 FROM rap_chieu WHERE ma=@CinemaId)",input,tx))throw new BusinessException(400,"INVALID_CINEMA","Rạp không tồn tại.");
    var template=await c.QuerySingleOrDefaultAsync<TemplateRow>($"SELECT {TemplateFields} FROM mau_so_do_ghe WHERE ma=@TemplateId",input,tx)??throw new BusinessException(400,"INVALID_TEMPLATE","Mẫu ghế không tồn tại.");
    result=await c.QuerySingleAsync<Auditorium>($"INSERT INTO phong_chieu(ma_rap,ma_mau,ten,dinh_dang) VALUES(@CinemaId,@TemplateId,@Name,@Format) RETURNING {RoomFields}",input,tx);
    var seats=SeatLayout.Generate(template.ToTemplate().Layout);
    await c.ExecuteAsync("INSERT INTO ghe(ma,ma_phong,so_hang,so_cot,ky_hieu,loai_ghe,ma_cap_ghe_doi) VALUES(@Id,@room,@RowNumber,@ColumnNumber,@Label,@SeatType,@PairId)",seats.Select(s=>new{room=result.Id,s.Id,s.RowNumber,s.ColumnNumber,s.Label,s.SeatType,s.PairId}),tx);
   }
   await tx.CommitAsync();return result;
  }catch(PostgresException e) when(e.SqlState==PostgresErrorCodes.UniqueViolation){throw new BusinessException(409,"ROOM_EXISTS","Tên phòng đã tồn tại trong rạp.");}
 }
 public async Task<IReadOnlyList<Seat>> Seats(Guid room){await using var c=await Open();if(!await c.ExecuteScalarAsync<bool>("SELECT EXISTS(SELECT 1 FROM phong_chieu WHERE ma=@room)",new{room}))throw RoomMissing();return (await c.QueryAsync<Seat>("SELECT ma AS Id,ky_hieu AS Label,so_hang AS RowNumber,so_cot AS ColumnNumber,loai_ghe AS SeatType,ma_cap_ghe_doi AS PairId FROM ghe WHERE ma_phong=@room ORDER BY so_hang,so_cot",new{room})).AsList();}
 internal static BusinessException RoomMissing()=>new(404,"ROOM_NOT_FOUND","Không tìm thấy phòng.");
 internal static BusinessException Immutable()=>new(409,"LAYOUT_IMMUTABLE","Không thay rạp hoặc mẫu ghế của phòng đã tạo; hãy tạo phòng mới để bảo toàn mã ghế.");
}
public sealed class TestCinemaRepository:ICinemaRepository {
 readonly object sync=new();readonly Dictionary<Guid,Cinema> cinemas=new();readonly Dictionary<Guid,SeatTemplate> templates=new();readonly Dictionary<Guid,Auditorium> rooms=new();readonly Dictionary<Guid,Seat[]> seats=new();
 public Task<IReadOnlyList<Cinema>> Cinemas(){lock(sync)return Task.FromResult<IReadOnlyList<Cinema>>(cinemas.Values.ToArray());}
 public Task<Cinema> SaveCinema(Guid? id,CinemaInput input){lock(sync){if(id is Guid key&&!cinemas.ContainsKey(key))throw new BusinessException(404,"CINEMA_NOT_FOUND","Không tìm thấy rạp.");var c=new Cinema(id??Guid.NewGuid(),input.Name!,input.Address!);cinemas[c.Id]=c;return Task.FromResult(c);}}
 public Task<IReadOnlyList<SeatTemplate>> Templates(){lock(sync)return Task.FromResult<IReadOnlyList<SeatTemplate>>(templates.Values.ToArray());}
 public Task<SeatTemplate> AddTemplate(TemplateInput input){lock(sync){var t=new SeatTemplate(Guid.NewGuid(),input.Name!,input.Layout!);templates[t.Id]=t;return Task.FromResult(t);}}
 public Task<IReadOnlyList<Auditorium>> Rooms(){lock(sync)return Task.FromResult<IReadOnlyList<Auditorium>>(rooms.Values.ToArray());}
 public Task<Auditorium> SaveRoom(Guid? id,AuditoriumInput input){lock(sync){
  if(id is Guid key){if(!rooms.TryGetValue(key,out var old))throw CinemaRepository.RoomMissing();if(old.CinemaId!=input.CinemaId||old.TemplateId!=input.TemplateId)throw CinemaRepository.Immutable();}
  if(!cinemas.ContainsKey(input.CinemaId))throw new BusinessException(400,"INVALID_CINEMA","Rạp không tồn tại.");
  if(!templates.TryGetValue(input.TemplateId,out var template))throw new BusinessException(400,"INVALID_TEMPLATE","Mẫu ghế không tồn tại.");
  if(rooms.Values.Any(r=>r.Id!=id&&r.CinemaId==input.CinemaId&&r.Name==input.Name))throw new BusinessException(409,"ROOM_EXISTS","Tên phòng đã tồn tại trong rạp.");
  var a=new Auditorium(id??Guid.NewGuid(),input.CinemaId,input.TemplateId,input.Name!,input.Format!,true);
  if(id is null)seats.Add(a.Id,SeatLayout.Generate(template.Layout));rooms[a.Id]=a;return Task.FromResult(a);
 }}
 public Task<IReadOnlyList<Seat>> Seats(Guid room){lock(sync){if(!seats.TryGetValue(room,out var v))throw CinemaRepository.RoomMissing();return Task.FromResult<IReadOnlyList<Seat>>(v);}}
}