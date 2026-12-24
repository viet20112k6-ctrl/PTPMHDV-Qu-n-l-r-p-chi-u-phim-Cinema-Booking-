namespace Model;
public sealed record Cinema(Guid Id,string Name,string Address);
public sealed record CinemaInput(string? Name,string? Address);
public sealed record SeatTemplate(Guid Id,string Name,string[][] Layout);
public sealed record TemplateInput(string? Name,string[][]? Layout);
public sealed record Auditorium(Guid Id,Guid CinemaId,Guid? TemplateId,string Name,string Format,bool Active);
public sealed record AuditoriumInput(Guid CinemaId,Guid TemplateId,string? Name,string? Format);
public sealed record Seat(Guid Id,string Label,int RowNumber,int ColumnNumber,string SeatType,Guid? PairId);
public static class SeatLayout {
 public static string[][] Validate(string[][]? layout){
  if(layout is null||layout.Length is <1 or >26||layout[0] is null||layout[0].Length is <1 or >30)throw Invalid();
  int width=layout[0].Length,seatCount=0;
  var copy=new string[layout.Length][];
  for(int r=0;r<layout.Length;r++){
   if(layout[r] is null||layout[r].Length!=width)throw Invalid();
   copy[r]=new string[width];
   for(int c=0;c<width;c++){
    var cell=(layout[r][c]??"").Trim().ToUpperInvariant();
    if(cell is not ("STANDARD" or "VIP" or "COUPLE" or "AISLE"))throw Invalid();
    copy[r][c]=cell;if(cell!="AISLE")seatCount++;
   }
   for(int c=0;c<width;c++){if(copy[r][c]!="COUPLE")continue;if(c+1==width||copy[r][c+1]!="COUPLE")throw new BusinessException(400,"INVALID_COUPLE","Ghế đôi phải được bố trí theo từng cặp liền nhau.");c++;}
  }
  if(seatCount==0)throw Invalid();return copy;
 }
 static BusinessException Invalid()=>new(400,"INVALID_LAYOUT","Sơ đồ phải có 1–26 hàng, 1–30 cột đều nhau, ít nhất một ghế và loại ghế hợp lệ.");
 public static Seat[] Generate(string[][] layout){
  var rows=Validate(layout);List<Seat> seats=[];
  for(int r=0;r<rows.Length;r++){
   for(int c=0;c<rows[r].Length;c++){
    string type=rows[r][c];if(type=="AISLE")continue;
    if(type=="COUPLE"){var pair=Guid.NewGuid();seats.Add(New(r,c,type,pair));seats.Add(New(r,++c,type,pair));}
    else seats.Add(New(r,c,type,null));
   }
  }return seats.ToArray();
 }
 static Seat New(int r,int c,string type,Guid? pair)=>new(Guid.NewGuid(),$"{(char)('A'+r)}{c+1}",r+1,c+1,type,pair);
}