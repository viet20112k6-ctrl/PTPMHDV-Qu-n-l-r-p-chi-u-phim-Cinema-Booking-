"use strict";
window.CinemaMovies=(()=>{
 async function get(path){let r=await fetch("/api/v1"+path);if(!r.ok)throw Error("Không tải được danh mục phim ("+r.status+").");return r.json()}
 const list=()=>get("/movies"),genres=()=>get("/genres");
 async function catalog(container,counter=false){try{
  const [movies,gs,initial]=await Promise.all([list(),genres(),get("/movies/search?page=1&pageSize=10")]);if(!container.isConnected)return;
  container.innerHTML='<form id="movieSearch" class="panel"><div class="row"><label>Tìm phim<input name="keyword" maxlength="200" placeholder="Nhập tên phim"></label><label>Thể loại<select name="genreId"><option value="">Tất cả thể loại</option>'+gs.map(g=>'<option value="'+esc(g.id)+'">'+esc(g.name)+'</option>').join("")+'</select></label></div><button type="submit">Tìm kiếm</button> <button class="secondary" type="reset">Xóa bộ lọc</button></form><section id="movieResults" aria-live="polite"></section>';
  const form=container.querySelector("#movieSearch"),results=container.querySelector("#movieResults");
  let filters={keyword:"",genreId:""},serial=0;
  function draw(result){
   const pages=Math.max(1,Math.ceil(result.totalItems/result.pageSize));
   results.innerHTML='<p class="muted">Tìm thấy '+esc(result.totalItems)+' phim · Trang '+esc(result.page)+'/'+esc(pages)+'</p>'+(result.data.length?'<div class="grid">'+result.data.map(m=>'<article class="card"><span class="tag">'+esc(m.rating)+'</span> <span class="tag">'+esc(gs.filter(g=>m.genreIds.includes(g.id)).map(g=>g.name).join(", "))+'</span><h3>'+esc(m.title)+'</h3><p class="muted">'+esc(m.durationMinutes)+' phút · '+esc(m.description)+'</p></article>').join("")+'</div>':'<p class="muted">Không tìm thấy phim phù hợp.</p>')+'<p><button type="button" class="secondary" id="previousMoviePage" '+(result.page<=1?"disabled":"")+'>Trang trước</button> <button type="button" class="secondary" id="nextMoviePage" '+(result.page>=pages?"disabled":"")+'>Trang sau</button></p>';
   results.querySelector("#previousMoviePage").onclick=()=>void load(result.page-1);
   results.querySelector("#nextMoviePage").onclick=()=>void load(result.page+1);
  }
  async function load(page){const requestId=++serial;const qs=new URLSearchParams({page:String(page),pageSize:"10",keyword:filters.keyword});if(filters.genreId)qs.set("genreId",filters.genreId);try{const result=await get("/movies/search?"+qs);if(requestId===serial&&results.isConnected)draw(result)}catch(e){if(requestId===serial&&results.isConnected)results.textContent=e.message}}
  form.onsubmit=e=>{e.preventDefault();const values=new FormData(form);filters={keyword:String(values.get("keyword")||""),genreId:String(values.get("genreId")||"")};void load(1)};
  form.onreset=()=>{filters={keyword:"",genreId:""};void load(1)};
  draw(initial);
  const shows=document.createElement("section");shows.innerHTML='<h3>Lịch chiếu thật</h3><div>Đang tải...</div>';container.append(shows);void CinemaShowtimes.catalog(shows.querySelector("div"),movies,counter);
 }catch(e){if(container.isConnected)container.textContent=e.message}}
 async function admin(p){try{
  const [movies,gs]=await Promise.all([list(),genres()]);
  if(!p.isConnected)return;
  function draw(m={}){p.innerHTML='<div class="panel"><h3>'+(m.id?"Sửa phim":"Thêm phim")+'</h3><form id="movieForm"><label>Tên phim<input name="title" required maxlength="200" value="'+esc(m.title)+'"></label><label>Mô tả<textarea name="description" maxlength="5000">'+esc(m.description)+'</textarea></label><div class="row"><label>Thời lượng (phút)<input type="number" name="durationMinutes" min="30" max="400" required value="'+(m.durationMinutes||120)+'"></label><label>Phân loại độ tuổi<input name="rating" required maxlength="12" value="'+esc(m.rating||"P")+'"></label></div><fieldset><legend>Thể loại (chọn ít nhất một)</legend>'+gs.map(g=>'<label><input type="checkbox" name="genreIds" value="'+esc(g.id)+'" '+(m.genreIds?.includes(g.id)?"checked":"")+'> '+esc(g.name)+'</label>').join("")+'</fieldset><button>Lưu phim</button> '+(m.id?'<button type="button" class="secondary" id="newMovie">Thêm mới</button>':'')+'</form><hr><form id="genreForm"><label>Thêm thể loại<input name="name" required maxlength="80"></label><button>Tạo thể loại</button></form><hr><h3>Danh sách phim</h3>'+movies.map(x=>'<p>'+esc(x.title)+' · '+x.durationMinutes+' phút · '+esc(x.rating)+' <button class="secondary" data-edit="'+x.id+'">Sửa</button> <button type="button" class="secondary" data-delete="'+x.id+'">Ngừng chiếu</button></p>').join("")+'</div>';
   p.querySelector("#movieForm").onsubmit=async e=>{e.preventDefault();const f=e.currentTarget,d=new FormData(f),b=f.querySelector("button");b.disabled=true;try{await CinemaAuth.authorized("/movies"+(m.id?"/"+m.id:""),m.id?"PUT":"POST",{title:d.get("title"),description:d.get("description"),durationMinutes:Number(d.get("durationMinutes")),rating:d.get("rating"),genreIds:d.getAll("genreIds")});notify("Đã lưu phim thật.");await admin(p)}catch(err){notify(err.message,true)}finally{b.disabled=false}};
   p.querySelector("#genreForm").onsubmit=async e=>{e.preventDefault();const f=e.currentTarget,b=f.querySelector("button");b.disabled=true;try{await CinemaAuth.authorized("/genres","POST",Object.fromEntries(new FormData(f)));notify("Đã thêm thể loại.");await admin(p)}catch(err){notify(err.message,true)}finally{b.disabled=false}};
   p.querySelector("#newMovie")?.addEventListener("click",()=>draw());p.querySelectorAll("[data-edit]").forEach(b=>b.onclick=()=>draw(movies.find(x=>x.id===b.dataset.edit)));
   p.querySelectorAll("[data-delete]").forEach(b=>b.onclick=async()=>{if(!confirm("Ngừng chiếu phim này? Lịch sử vẫn được giữ."))return;b.disabled=true;try{await CinemaAuth.authorized("/movies/"+b.dataset.delete,"DELETE");notify("Đã ngừng chiếu phim.");await admin(p)}catch(e){notify(e.message,true);b.disabled=false}});
  }draw();
 }catch(e){if(p.isConnected)p.textContent=e.message}}
 return {catalog,admin};
})();