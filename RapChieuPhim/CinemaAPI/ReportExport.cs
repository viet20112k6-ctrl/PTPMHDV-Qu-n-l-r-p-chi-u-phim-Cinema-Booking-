using ClosedXML.Excel;
using Model;
public static class ReportExport{
 public static byte[] Create(ReportSnapshot report){
  using var workbook=new XLWorkbook();
  void Sheet(string name,string[] headings,IEnumerable<object[]> rows,int firstMoney,int lastMoney){
   var s=workbook.Worksheets.Add(name);for(int i=0;i<headings.Length;i++){s.Cell(1,i+1).Value=headings[i];s.Column(i+1).Width=i==0?39:i==1&&firstMoney==3?40:20;}
   var header=s.Range(1,1,1,headings.Length);header.Style.Fill.BackgroundColor=XLColor.FromHtml("#17365D");header.Style.Font.FontColor=XLColor.White;header.Style.Font.Bold=true;header.Style.Alignment.WrapText=true;s.Row(1).Height=32;s.SheetView.FreezeRows(1);
   int r=2;foreach(var row in rows){for(int c=0;c<row.Length;c++){var cell=s.Cell(r,c+1);var value=row[c];if(value is decimal d)cell.Value=(double)d;else if(value is int n)cell.Value=n;else if(value is Guid id)cell.Value=id.ToString();else cell.Value=value?.ToString()??"";}r++;}
   if(r>2){s.Range(2,firstMoney,r-1,lastMoney).Style.NumberFormat.Format="#,##0;[Red](#,##0);0";s.Range(1,1,r-1,headings.Length).SetAutoFilter();}
  }
  Sheet("Theo phim",["Mã phim","Tên phim","Doanh thu gộp (VND)","Tiền hoàn (VND)","Điều chỉnh đổi (VND)","Doanh thu thuần (VND)","Vé hiệu lực"],report.Movies.Select(r=>new object[]{r.MovieId,r.Title,r.Gross,r.Refunded,r.Adjustment,r.Net,r.TicketsSold}),3,6);
  Sheet("Theo suất",["Mã suất","Mã phim","Doanh thu gộp (VND)","Tiền hoàn (VND)","Điều chỉnh đổi (VND)","Doanh thu thuần (VND)","Vé hiệu lực","Số ghế"],report.Showtimes.Select(r=>new object[]{r.ShowtimeId,r.MovieId,r.Gross,r.Refunded,r.Adjustment,r.Net,r.TicketsSold,r.SeatsTotal}),3,6);
  Sheet("Theo ngày",["Ngày VN","Doanh thu gộp (VND)","Tiền hoàn (VND)","Điều chỉnh đổi (VND)","Doanh thu thuần (VND)","Vé hiệu lực"],report.Daily.Select(r=>new object[]{r.Day,r.Gross,r.Refunded,r.Adjustment,r.Net,r.TicketsSold}),2,5);
  using var ms=new MemoryStream();workbook.SaveAs(ms);return ms.ToArray();
 }
}