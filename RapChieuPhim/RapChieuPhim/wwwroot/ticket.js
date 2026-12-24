"use strict";
window.CinemaTickets=(()=>{
 async function list(container,reservationId){try{
  const tickets=await CinemaAuth.authorized("/tickets/by-reservation/"+reservationId);
  if(!container.isConnected)return;
  container.innerHTML='<h3>Vé đã phát hành</h3>'+(tickets.length?tickets.map(t=>'<article class="card"><h3>'+esc(t.movieTitle)+'</h3><p>'+esc(t.cinemaName)+' · '+esc(t.roomName)+' · Ghế '+esc(t.seatLabel)+'</p><p>'+esc(dt(t.startsAt))+' · '+esc(t.status)+'</p><button class="secondary" data-qr="'+t.id+'">Xem QR</button> <button class="secondary" data-pdf="'+t.id+'">Tải PDF vé</button><div id="qr-'+t.id+'" aria-live="polite"></div></article>').join(""):'<p>Đang chờ phát hành vé.</p><button id="retryTickets">Kiểm tra lại</button>');
  container.querySelector("#retryTickets")?.addEventListener("click",()=>list(container,reservationId));
  container.querySelectorAll("[data-qr]").forEach(b=>b.onclick=async()=>{try{let blob=await CinemaAuth.download("/tickets/"+b.dataset.qr+"/qr");let url=URL.createObjectURL(blob);let img=new Image();img.alt="QR vé";img.width=200;img.onload=()=>URL.revokeObjectURL(url);img.onerror=()=>URL.revokeObjectURL(url);img.src=url;container.querySelector("#qr-"+b.dataset.qr).replaceChildren(img)}catch(e){notify(e.message,true)}});
  container.querySelectorAll("[data-pdf]").forEach(b=>b.onclick=async()=>{try{let blob=await CinemaAuth.download("/tickets/"+b.dataset.pdf+"/pdf");let url=URL.createObjectURL(blob),a=document.createElement("a");a.href=url;a.download="ve-"+b.dataset.pdf+".pdf";a.click();setTimeout(()=>URL.revokeObjectURL(url),1000)}catch(e){notify(e.message,true)}});
 }catch(e){if(container.isConnected)container.textContent=e.message}}
 return {list};
})();