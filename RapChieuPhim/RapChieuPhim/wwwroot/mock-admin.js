// Sprint 1 UI-only staff/admin screens. No backend writes.
window.CinemaAdmin=(()=>{
 let tab="dashboard";
 const id=()=>crypto.randomUUID?.()||String(Date.now());
 const input=(name,label,type="text",value="",more="")=>'<label>'+esc(label)+'<input type="'+type+'" name="'+name+'" value="'+esc(value)+'" required '+more+'></label>';
 const select=(name,label,rows,value="")=>'<label>'+esc(label)+'<select name="'+name+'">'+rows.map(r=>'<option value="'+esc(r.id)+'" '+(r.id===value?"selected":"")+'>'+esc(r.name)+'</option>').join("")+'</select></label>';
 const table=(headers,rows)=>'<div class="table-wrap"><table><thead><tr>'+headers.map(x=>'<th>'+esc(x)+'</th>').join("")+'</tr></thead><tbody>'+rows.map(r=>'<tr>'+r.map(x=>'<td>'+x+'</td>').join("")+'</tr>').join("")+'</tbody></table></div>';
 function form(p,onSave){p.querySelector("form").onsubmit=e=>{e.preventDefault();try{onSave(Object.fromEntries(new FormData(e.target)));dashboard();notify("Đã lưu dữ liệu giả.")}catch(err){notify(err.message,true)}}}
 function change(rows,existing,data){if(existing){Object.assign(existing,data)}else rows.push({id:id(),...data})}
 function checkin(){
  target.innerHTML=title("Check-in QR","Dùng máy đọc mã hoặc nhập mã vé demo từ đơn đã xác nhận.")+'<div class="panel"><form id="checkinForm">'+input("code","Mã QR demo")+'<button>Xác nhận check-in</button></form><p id="checkinResult"></p><p class="muted">HMAC, quét QR thực và ràng buộc giờ chiếu kiểm thử ở Sprint 3. Đây chỉ là mô phỏng.</p></div>';
  $("#checkinForm").onsubmit=e=>{e.preventDefault();try{let b=B.checkin(new FormData(e.target).get("code").trim());$("#checkinResult").textContent="Check-in OK · "+b.lines.map(s=>s.label).join(", ");notify("Đã check-in lần đầu.")}catch(err){notify(err.message,true)}}
 }
 function dashboard(){
  target.innerHTML=title("Quản trị rạp","Tài khoản, phim, rạp, phòng, lịch chiếu và giá dùng API thật; doanh thu còn là demo.")+'<div class="tabs">'+[["dashboard","Dashboard"],["movies","Phim"],["rooms","Phòng"],["shows","Lịch chiếu"],["prices","Bảng giá"],["users","Tài khoản"],["notifications","Thông báo"]].map(([k,v])=>'<button class="'+(tab===k?"":"secondary")+'" data-tab="'+k+'">'+v+'</button>').join("")+'</div><div id="adminPanel"></div>';target.querySelectorAll("[data-tab]").forEach(b=>b.onclick=()=>{tab=b.dataset.tab;dashboard()});let p=$("#adminPanel");
  if(tab==="users"){
   p.innerHTML='<div class="panel"><h3>Tài khoản thật</h3><form id="staffForm">'+input("fullName","Họ tên")+input("email","Email","email")+input("password","Mật khẩu","password","",'minlength="8" maxlength="128"')+input("cinemaId","Mã rạp UUID")+'<button>Tạo nhân viên</button></form><div id="usersList">Đang tải...</div></div>';
   async function load(){try{let rows=await CinemaAuth.authorized("/users");const list=p.querySelector("#usersList");if(list)list.innerHTML=table(["Họ tên","Email","Vai trò","Trạng thái"],rows.map(u=>[esc(u.fullName),esc(u.email),esc(u.role),esc(u.status)]))}catch(e){notify(e.message,true)}}
   p.querySelector("#staffForm").onsubmit=async e=>{e.preventDefault();let f=e.currentTarget,b=f.querySelector("button");b.disabled=true;try{await CinemaAuth.authorized("/users/staff","POST",Object.fromEntries(new FormData(f)));f.reset();notify("Đã tạo tài khoản nhân viên.");await load()}catch(err){notify(err.message,true)}finally{b.disabled=false}};void load();return;
  }
  if(tab==="notifications"){p.innerHTML='<div class="panel"><h3>Hàng đợi gửi vé</h3><p id="notificationStatus">Đang tải...</p></div>';CinemaAuth.authorized("/notifications").then(rows=>{if(p.isConnected)p.querySelector("#notificationStatus").outerHTML=table(["Mã đơn","Trạng thái","Số lần thử","Tạo lúc"],rows.map(j=>[esc(j.reservationId),esc(j.status),esc(j.attempts),esc(dt(j.createdAt))]))}).catch(e=>{if(p.isConnected)p.querySelector("#notificationStatus").textContent=e.message});return}
  if(tab==="dashboard"){const orders=B.expire().filter(b=>b.status==="CONFIRMED");const total=orders.reduce((s,b)=>s+b.total,0);const rows=M.movies.map(m=>({title:m.title,net:orders.filter(b=>M.showtimes.find(t=>t.id===b.showtimeId)?.movieId===m.id).reduce((s,b)=>s+b.total,0)}));const max=Math.max(1,...rows.map(x=>x.net));p.innerHTML='<div class="grid"><div class="card">Doanh thu demo<p class="metric">'+money(total)+'</p></div><div class="card">Đơn xác nhận<p class="metric">'+orders.length+'</p></div><div class="card">Số vé<p class="metric">'+orders.reduce((sum,b)=>sum+b.lines.length,0)+'</p></div></div><div class="panel" style="margin-top:16px"><h3>Doanh thu theo phim</h3>'+rows.map(r=>'<p>'+esc(r.title)+' · '+money(r.net)+'</p><div class="progress"><div style="width:'+r.net/max*100+'%"></div></div>').join("")+'</div>';return}
  if(tab==="movies"){void CinemaMovies.admin(p);return;}
  if(tab==="rooms"){void CinemaRooms.admin(p);return;}
  if(tab==="shows"){void CinemaShowtimes.schedule(p);return;}
  if(tab==="prices"){void CinemaShowtimes.prices(p);return;}
 }
 return {dashboard,checkin};
})();