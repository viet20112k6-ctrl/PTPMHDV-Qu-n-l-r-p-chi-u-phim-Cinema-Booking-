"use strict";
window.CinemaReport=(()=>{
 let filters=null;
 function vnDate(offset=0){return new Date(Date.now()+(7+offset*24)*3600000).toISOString().slice(0,10)}
 function query(from,to){const next=new Date(to+"T00:00:00Z");next.setUTCDate(next.getUTCDate()+1);return "?from="+encodeURIComponent(from+"T00:00:00+07:00")+"&to="+encodeURIComponent(next.toISOString().slice(0,10)+"T00:00:00+07:00")}
 function table(headers,rows){return '<div class="table-wrap"><table><thead><tr>'+headers.map(h=>'<th>'+esc(h)+'</th>').join("")+'</tr></thead><tbody>'+rows.map(row=>'<tr>'+row.map(v=>'<td>'+esc(v)+'</td>').join("")+'</tr>').join("")+'</tbody></table></div>'}
 async function dashboard(p){
  filters??={from:vnDate(-29),to:vnDate()};
  p.innerHTML='<div class="panel"><h3>Doanh thu thật theo sự kiện</h3><form id="reportFilter" class="row"><label>Từ ngày<input name="from" type="date" required value="'+esc(filters.from)+'"></label><label>Đến ngày<input name="to" type="date" required value="'+esc(filters.to)+'"></label><button>Lọc</button></form><p class="muted">Ngày Việt Nam; doanh thu thuần = gộp − hoàn + điều chỉnh đổi vé.</p><button id="exportRevenue">Xuất Excel</button></div><div id="reportBody">Đang tải...</div>';
  const f=p.querySelector("#reportFilter"),out=p.querySelector("#reportBody"),exportButton=p.querySelector("#exportRevenue");
  f.onsubmit=e=>{e.preventDefault();filters=Object.fromEntries(new FormData(f));if(filters.from>filters.to)return notify("Khoảng ngày không hợp lệ.",true);void dashboard(p)};
  const q=query(filters.from,filters.to);
  exportButton.onclick=async()=>{exportButton.disabled=true;try{const blob=await CinemaAuth.download("/reports/revenue/export"+q),url=URL.createObjectURL(blob),a=document.createElement("a");a.href=url;a.download="bao-cao-doanh-thu.xlsx";a.click();setTimeout(()=>URL.revokeObjectURL(url),1000)}catch(e){notify(e.message,true)}finally{exportButton.disabled=false}};
  try{
   const r=await CinemaAuth.authorized("/reports/revenue/summary"+q);if(!out.isConnected)return;
   const sum=k=>r.movies.reduce((a,x)=>a+Number(x[k]||0),0);
   const max=Math.max(1,...r.movies.map(x=>Math.abs(x.net)));
   out.innerHTML='<div class="grid" style="margin-top:16px">'+[["Doanh thu gộp",money(sum("gross"))],["Hoàn tiền",money(sum("refunded"))],["Điều chỉnh đổi",money(sum("adjustment"))],["Doanh thu thuần",money(sum("net"))],["Vé hiệu lực (biến động)",sum("ticketsSold")]].map(([label,value])=>'<div class="card">'+esc(label)+'<p class="metric">'+esc(value)+'</p></div>').join("")+'</div><div class="panel" style="margin-top:16px"><h3>Biểu đồ doanh thu thuần theo phim</h3>'+(r.movies.length?r.movies.map(x=>'<p>'+esc(x.title)+' · '+money(x.net)+'</p><div class="progress"><div style="width:'+Math.abs(x.net)/max*100+'%;'+(x.net<0?"background:#b93c3c":"")+'"></div></div>').join(""):'<p>Chưa có doanh thu trong khoảng này.</p>')+'<h3>Theo phim</h3>'+table(["Phim","Gộp","Hoàn","Đổi","Thuần","Vé"],r.movies.map(x=>[x.title,money(x.gross),money(x.refunded),money(x.adjustment),money(x.net),x.ticketsSold]))+'<h3>Theo suất</h3>'+table(["Mã suất","Gộp","Hoàn","Đổi","Thuần","Vé","Số ghế"],r.showtimes.map(x=>[x.showtimeId,money(x.gross),money(x.refunded),money(x.adjustment),money(x.net),x.ticketsSold,x.seatsTotal]))+'<h3>Theo ngày</h3>'+table(["Ngày","Gộp","Hoàn","Đổi","Thuần","Vé"],r.daily.map(x=>[x.day,money(x.gross),money(x.refunded),money(x.adjustment),money(x.net),x.ticketsSold]))+'</div>';
  }catch(e){if(out.isConnected)out.textContent=e.message}
 }
 return {dashboard};
})();