using Dapper;
using Model;
using Npgsql;
namespace DAL;
public interface IShowtimeRepository {
 Task<IReadOnlyList<Showtime>> List();Task<Showtime?> Find(Guid id);Task<Showtime> Create(Showtime show);Task<Showtime> Cancel(Guid id);
 Task<IReadOnlyList<PriceRule>> Rules();Task<PriceRule> SaveRule(Guid? id,PriceInput input);
 Task<IReadOnlyList<Holiday>> Holidays();Task<Holiday> SaveHoliday(Holiday holiday);
}
public sealed class ShowtimeRepository(PostgresDatabase db):IShowtimeRepository {
 const string ShowFields="ma AS Id,ma_phim AS MovieId,ma_phong AS AuditoriumId,bat_dau_luc AS StartsAt,ket_thuc_luc AS EndsAt,gia_co_ban AS BasePrice,dinh_dang AS Format,trang_thai AS Status";
 const string RuleFields="ma AS Id,ten AS Name,loai_ghe AS SeatType,loai_ngay AS DayType,tu_gio::text AS TimeFrom,den_gio::text AS TimeTo,dinh_dang AS Format,he_so_gia AS Multiplier,phu_thu AS Surcharge,do_uu_tien AS Priority,dang_hoat_dong AS Active";
 // Npgsql maps timestamptz to UTC DateTime by default, so use a row adapter for DateTimeOffset.
 record ShowRow(Guid Id,Guid MovieId,Guid AuditoriumId,DateTime StartsAt,DateTime EndsAt,decimal BasePrice,string Format,string Status){
  public Showtime AsShow()=>new(Id,MovieId,AuditoriumId,new DateTimeOffset(DateTime.SpecifyKind(StartsAt,DateTimeKind.Utc)),new DateTimeOffset(DateTime.SpecifyKind(EndsAt,DateTimeKind.Utc)),BasePrice,Format,Status);
 }
 async Task<NpgsqlConnection> Open()=>db.Configured?await db.OpenAsync():throw new BusinessException(503,"DATABASE_NOT_CONFIGURED","Chưa cấu hình cơ sở dữ liệu suất chiếu.");
 public async Task<IReadOnlyList<Showtime>> List(){await using var c=await Open();return (await c.QueryAsync<ShowRow>($"SELECT {ShowFields} FROM suat_chieu ORDER BY bat_dau_luc")).Select(r=>r.AsShow()).ToArray();}
 public async Task<Showtime?> Find(Guid id){await using var c=await Open();return (await c.QuerySingleOrDefaultAsync<ShowRow>($"SELECT {ShowFields} FROM suat_chieu WHERE ma=@id",new{id}))?.AsShow();}
 public async Task<Showtime> Create(Showtime show){await using var c=await Open();try{return (await c.QuerySingleAsync<ShowRow>($"INSERT INTO suat_chieu(ma,ma_phim,ma_phong,bat_dau_luc,ket_thuc_luc,gia_co_ban,dinh_dang,trang_thai) VALUES(@Id,@MovieId,@AuditoriumId,@StartsAt,@EndsAt,@BasePrice,@Format,@Status) RETURNING {ShowFields}",show)).AsShow();}catch(PostgresException e) when(e.SqlState==PostgresErrorCodes.ExclusionViolation){throw Overlap();}}
 public async Task<Showtime> Cancel(Guid id){await using var c=await Open();return (await c.QuerySingleOrDefaultAsync<ShowRow>($"UPDATE suat_chieu SET trang_thai='CANCELLED',phien_ban=phien_ban+1 WHERE ma=@id AND trang_thai='OPEN' AND bat_dau_luc>now() RETURNING {ShowFields}",new{id}))?.AsShow()??throw CannotCancel();}
 public async Task<IReadOnlyList<PriceRule>> Rules(){await using var c=await Open();return (await c.QueryAsync<PriceRule>($"SELECT {RuleFields} FROM quy_tac_gia ORDER BY do_uu_tien DESC,ma")).AsList();}
 public async Task<PriceRule> SaveRule(Guid? id,PriceInput input){await using var c=await Open();var key=id??Guid.NewGuid();var args=new{key,input.Name,input.SeatType,input.DayType,input.TimeFrom,input.TimeTo,input.Format,input.Multiplier,input.Surcharge,input.Priority,input.Active};
  var sql=id is null?$"INSERT INTO quy_tac_gia(ma,ten,loai_ghe,loai_ngay,tu_gio,den_gio,dinh_dang,he_so_gia,phu_thu,do_uu_tien,dang_hoat_dong) VALUES(@key,@Name,@SeatType,@DayType,CAST(@TimeFrom AS time),CAST(@TimeTo AS time),@Format,@Multiplier,@Surcharge,@Priority,@Active) RETURNING {RuleFields}":$"UPDATE quy_tac_gia SET ten=@Name,loai_ghe=@SeatType,loai_ngay=@DayType,tu_gio=CAST(@TimeFrom AS time),den_gio=CAST(@TimeTo AS time),dinh_dang=@Format,he_so_gia=@Multiplier,phu_thu=@Surcharge,do_uu_tien=@Priority,dang_hoat_dong=@Active WHERE ma=@key RETURNING {RuleFields}";
  return await c.QuerySingleOrDefaultAsync<PriceRule>(sql,args)??throw RuleMissing();}
 public async Task<IReadOnlyList<Holiday>> Holidays(){await using var c=await Open();return (await c.QueryAsync<Holiday>("SELECT to_char(ngay,'YYYY-MM-DD') AS Day,ten AS Name FROM ngay_le ORDER BY ngay")).AsList();}
 public async Task<Holiday> SaveHoliday(Holiday h){await using var c=await Open();return await c.QuerySingleAsync<Holiday>("INSERT INTO ngay_le(ngay,ten) VALUES(CAST(@Day AS date),@Name) ON CONFLICT(ngay) DO UPDATE SET ten=EXCLUDED.ten RETURNING to_char(ngay,'YYYY-MM-DD') AS Day,ten AS Name",h);}
 internal static BusinessException Overlap()=>new(409,"SHOWTIME_OVERLAP","Suất chiếu trùng giờ trong cùng phòng.");
 internal static BusinessException CannotCancel()=>new(409,"CANNOT_CANCEL","Không tìm thấy suất chiếu có thể hủy hoặc suất đã bắt đầu.");
 internal static BusinessException RuleMissing()=>new(404,"PRICE_RULE_NOT_FOUND","Không tìm thấy quy tắc giá.");
}
public sealed class TestShowtimeRepository:IShowtimeRepository {
 readonly object sync=new();readonly Dictionary<Guid,Showtime> shows=new();readonly Dictionary<Guid,PriceRule> rules=new();readonly Dictionary<string,Holiday> holidays=new();
 public Task<IReadOnlyList<Showtime>> List(){lock(sync)return Task.FromResult<IReadOnlyList<Showtime>>(shows.Values.OrderBy(s=>s.StartsAt).ToArray());}
 public Task<Showtime?> Find(Guid id){lock(sync)return Task.FromResult(shows.GetValueOrDefault(id));}
 public Task<Showtime> Create(Showtime show){lock(sync){if(shows.Values.Any(s=>s.AuditoriumId==show.AuditoriumId&&s.Status!="CANCELLED"&&s.StartsAt<show.EndsAt&&s.EndsAt>show.StartsAt))throw ShowtimeRepository.Overlap();shows.Add(show.Id,show);return Task.FromResult(show);}}
 public Task<Showtime> Cancel(Guid id){lock(sync){if(!shows.TryGetValue(id,out var s)||s.Status!="OPEN"||s.StartsAt<=DateTimeOffset.UtcNow)throw ShowtimeRepository.CannotCancel();s=s with{Status="CANCELLED"};shows[id]=s;return Task.FromResult(s);}}
 public Task<IReadOnlyList<PriceRule>> Rules(){lock(sync)return Task.FromResult<IReadOnlyList<PriceRule>>(rules.Values.ToArray());}
 public Task<PriceRule> SaveRule(Guid? id,PriceInput input){lock(sync){if(id is Guid key&&!rules.ContainsKey(key))throw ShowtimeRepository.RuleMissing();var r=new PriceRule(id??Guid.NewGuid(),input.Name!,input.SeatType!,input.DayType!,input.TimeFrom,input.TimeTo,input.Format,input.Multiplier,input.Surcharge,input.Priority,input.Active);rules[r.Id]=r;return Task.FromResult(r);}}
 public Task<IReadOnlyList<Holiday>> Holidays(){lock(sync)return Task.FromResult<IReadOnlyList<Holiday>>(holidays.Values.ToArray());}
 public Task<Holiday> SaveHoliday(Holiday h){lock(sync){holidays[h.Day]=h;return Task.FromResult(h);}}
}