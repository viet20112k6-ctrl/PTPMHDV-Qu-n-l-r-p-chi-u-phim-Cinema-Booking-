"use strict";
window.CinemaRealBooking=(()=>{
 let stream=null,reconnect=null,streamGeneration=0;
 function stopStream(){streamGeneration++;if(reconnect){clearTimeout(reconnect);reconnect=null}if(stream){stream.onclose=null;stream.onerror=null;stream.close();stream=null}}
 const get=async path=>{const r=await fetch("/api/v1"+path);if(!r.ok)throw Error("Không tải được sơ đồ ghế ("+r.status+").");return r.json()};
 async function seats(showId,counter=false){
  try{let all=await get("/showtimes/"+showId+"/seat-map");if(!route().startsWith("real-seat/"+showId))return;
   const selected=new Set();let lastSelection="",key="";
   target.innerHTML=title("Chọn ghế thật","Giữ 10 phút; tối đa 8 ghế, ghế đôi chọn theo cặp.")+'<div class="split"><div class="panel"><p id="liveState" class="muted" aria-live="polite">Đang kết nối cập nhật ghế...</p><div class="screen">MÀN HÌNH</div><div class="legend"><span class="seat">Thường</span><span class="seat vip">VIP</span><span class="seat couple">Đôi</span><span class="seat held">Đã giữ/bán</span></div><div class="seat-wrap"><div class="seat-grid" id="realSeatGrid"></div></div></div><aside class="panel"><p id="realChosen">Chưa chọn ghế</p><p id="realTotal" class="metric">0 ₫</p><button id="realHold" disabled>Giữ ghế thật</button></aside></div>';
   const grid=$("#realSeatGrid"),button=$("#realHold");grid.style.gridTemplateColumns="repeat("+Math.max(1,...all.map(s=>s.column))+",minmax(35px,1fr))";
   function redraw(){grid.innerHTML=all.map(s=>'<button class="seat '+esc(s.type.toLowerCase())+' '+esc(s.status.toLowerCase())+' '+(selected.has(s.seatId)?"selected":"")+'" data-seat="'+s.seatId+'" style="grid-column:'+s.column+';grid-row:'+s.row+'" '+(s.status!=="AVAILABLE"?"disabled":"")+' title="'+esc(money(s.price))+'">'+esc(s.label)+'</button>').join("");const chosen=all.filter(s=>selected.has(s.seatId));$("#realChosen").textContent=chosen.map(s=>s.label).join(", ")||"Chưa chọn ghế";$("#realTotal").textContent=money(chosen.reduce((sum,s)=>sum+s.price,0));button.disabled=!chosen.length;
    grid.querySelectorAll("[data-seat]").forEach(b=>b.onclick=()=>{const s=all.find(x=>x.seatId===b.dataset.seat);const group=s.type==="COUPLE"?all.filter(x=>x.pairId===s.pairId):[s];if(group.some(x=>x.status!=="AVAILABLE"))return notify("Ghế đôi không còn đủ cặp.",true);if(selected.has(s.seatId))group.forEach(x=>selected.delete(x.seatId));else if(selected.size+group.filter(x=>!selected.has(x.seatId)).length<=8)group.forEach(x=>selected.add(x.seatId));else return notify("Tối đa 8 ghế.",true);redraw()})
   }redraw();
   const generation=++streamGeneration;let delay=1000;
   function connect(){if(generation!==streamGeneration||!route().startsWith("real-seat/"+showId))return;
    const protocol=location.protocol==="https:"?"wss:":"ws:";
    stream=new WebSocket(protocol+"//"+location.host+"/api/v1/showtimes/"+showId+"/seat-stream");
    stream.onopen=()=>{delay=1000;const n=$("#liveState");if(n)n.textContent="Đang cập nhật ghế trực tiếp."};
    stream.onmessage=e=>{if(generation!==streamGeneration)return;try{const message=JSON.parse(e.data);if(message.showtimeId!==showId||message.type!=="seat-state"||!Array.isArray(message.seats))return;
     const statuses=new Map(message.seats.map(s=>[s.seatId,s.status]));all=all.map(s=>({...s,status:statuses.get(s.seatId)||s.status}));
     let changed=false;for(const seat of all.filter(s=>selected.has(s.seatId)&&s.status!=="AVAILABLE")){changed=true;selected.delete(seat.seatId);if(seat.pairId)all.filter(x=>x.pairId===seat.pairId).forEach(x=>selected.delete(x.seatId))}
     redraw();if(changed)notify("Một ghế vừa được người khác giữ, vui lòng chọn lại.",true);
    }catch{}};
    stream.onclose=()=>{if(generation!==streamGeneration)return;const n=$("#liveState");if(n)n.textContent="Mất kết nối cập nhật ghế, đang kết nối lại...";reconnect=setTimeout(connect,delay);delay=Math.min(delay*2,10000)};
    stream.onerror=()=>{const n=$("#liveState");if(n)n.textContent="Đang khôi phục kết nối cập nhật ghế..."};
   }connect();
   button.onclick=async()=>{button.disabled=true;const ids=[...selected].sort(),digest=ids.join(",");if(digest!==lastSelection){lastSelection=digest;key=crypto.randomUUID()}try{const r=await CinemaAuth.authorized("/bookings/hold","POST",{showtimeId:showId,seatIds:ids,channel:counter?"COUNTER":"ONLINE"},{"Idempotency-Key":key});location.hash="real-checkout/"+r.id}catch(e){notify(e.message,true);button.disabled=false}};
  }catch(e){target.innerHTML=title("Không tải được sơ đồ ghế thật");notify(e.message,true)}
 }
 async function checkout(id){
  try{let r=await CinemaAuth.authorized("/bookings/"+id);if(route()!=="real-checkout/"+id)return;
   target.innerHTML=title("Đơn "+r.id,"Giá đã chốt từ máy chủ")+'<div class="panel"><span class="pill">'+esc(r.status)+'</span>'+r.items.map(i=>'<p>'+esc(i.label)+' · '+money(i.lockedPrice)+'</p>').join("")+'<h3>Tổng tiền: '+money(r.total)+'</h3><p id="realRemaining"></p>'+ (["HELD","PENDING_PAYMENT"].includes(r.status)?(r.status==="HELD"?'<button class="secondary" id="realCancel">Hủy giữ ghế</button>':'')+'<div id="mockPay"><p class="muted">Thanh toán mô phỏng, không thu tiền thật.</p><button id="mockSuccess">Giả lập thành công</button> <button class="secondary" id="mockFail">Giả lập thất bại</button><p id="mockPayStatus" aria-live="polite"></p></div>':'')+'</div>';
   if(["HELD","PENDING_PAYMENT"].includes(r.status)){let lastCheck=0,checking=false;const update=()=>{if(!checking&&Date.now()-lastCheck>2000){checking=true;lastCheck=Date.now();CinemaAuth.authorized("/bookings/"+id).then(next=>{if(route()==="real-checkout/"+id&&next.status!==r.status){clearInterval(timer);timer=null;void checkout(id)}}).catch(()=>{}).finally(()=>checking=false)}let ms=Math.max(0,Date.parse(r.expiresAt)-Date.now());$("#realRemaining").textContent="Còn "+Math.floor(ms/60000)+":"+String(Math.floor(ms/1000)%60).padStart(2,"0");if(!ms){clearInterval(timer);timer=null;void checkout(id)}};update();if(Date.parse(r.expiresAt)>Date.now())timer=setInterval(update,1000);
    const cash=r.channel==="COUNTER";const storage="cinema-mock-payment-"+id;let payRef;try{payRef=JSON.parse(sessionStorage.getItem(storage)||"null")}catch{}
    if(!payRef&&r.paymentId)payRef={id:r.paymentId,key:crypto.randomUUID()};if(cash){$("#mockSuccess").textContent="Xác nhận thu tiền mặt (demo)";$("#mockFail").hidden=true;$("#mockPay").querySelector("p").textContent="Bán vé tại quầy, tiền mặt mô phỏng."}
    async function pay(success){if(cash&&!confirm("Xác nhận thu đủ "+money(r.total)+" tiền mặt (demo)?"))return;const a=$("#mockSuccess"),b=$("#mockFail"),status=$("#mockPayStatus");a.disabled=b.disabled=true;try{
     if(!payRef){payRef={key:crypto.randomUUID()};sessionStorage.setItem(storage,JSON.stringify(payRef))}
     let p=payRef.id?await CinemaAuth.authorized("/payments/"+payRef.id):await CinemaAuth.authorized("/payments","POST",{reservationId:id,method:cash?"CASH":"MOCK"},{"Idempotency-Key":payRef.key});
     payRef.id=p.id;sessionStorage.setItem(storage,JSON.stringify(payRef));
     if(p.status==="PENDING")p=await CinemaAuth.authorized("/payments/"+p.id+(cash?"/cash-complete":"/mock-complete"),"POST",cash?undefined:{success});
     if(p.status==="SUCCESS"){status.textContent="Thanh toán mô phỏng thành công. Đang chờ Saga xác nhận đơn.";return}
     status.textContent="Kết quả: "+p.status+". Chưa thu tiền thật.";if(p.status==="FAILED"){status.textContent="Thanh toán thất bại; đang chờ Saga nhả ghế.";a.disabled=b.disabled=true}
    }catch(e){notify(e.message,true);a.disabled=b.disabled=false}}
    $("#mockSuccess").onclick=()=>pay(true);$("#mockFail").onclick=()=>pay(false);
    if(payRef?.id)try{let p=await CinemaAuth.authorized("/payments/"+payRef.id);if(p.status==="SUCCESS"&&$("#mockPayStatus")){$("#mockPayStatus").textContent="Thanh toán mô phỏng thành công; đang chờ xác nhận đơn.";$("#mockSuccess").disabled=$("#mockFail").disabled=true}}catch{}
    const cancel=$("#realCancel");if(cancel)cancel.onclick=async()=>{try{await CinemaAuth.authorized("/bookings/"+id+"/hold","DELETE");await render()}catch(e){notify(e.message,true)}};
   }
   if(r.status==="CONFIRMED"){
    const tickets=document.createElement("section");tickets.className="panel";target.append(tickets);void CinemaTickets.list(tickets,r.id);const box=document.createElement("section");box.className="panel";box.innerHTML="<h3>Hóa đơn</h3><p>Đang tải hóa đơn...</p>";target.append(box);
    try{const inv=await CinemaAuth.authorized("/invoices/by-reservation/"+r.id);if(box.isConnected){box.innerHTML="<h3>Hóa đơn "+esc(inv.id)+"</h3><p>Đơn "+esc(inv.reservationId)+"</p><p>Ngày phát hành "+esc(dt(inv.issuedAt))+"</p><p>Tổng tiền "+money(inv.total)+"</p><button id='printInvoice'>In hóa đơn</button>";box.querySelector("button").onclick=()=>window.print()}}catch(e){if(box.isConnected)box.innerHTML='<h3>Hóa đơn</h3><p>Đang chờ phát hành hóa đơn.</p><button id="reloadInvoice">Kiểm tra lại</button>';box.querySelector("button")?.addEventListener("click",()=>checkout(id))}
   }   if(r.status==="CONFIRMED"){
    const refund=document.createElement("section");refund.className="panel";refund.innerHTML='<h3>Hoàn vé</h3><p id="refundQuote">Đang kiểm tra chính sách...</p><button id="requestRefund" disabled>Yêu cầu hoàn vé</button>';target.append(refund);
    try{const quote=await CinemaAuth.authorized("/bookings/"+r.id+"/refund-quote");if(refund.isConnected){refund.querySelector("p").textContent=quote.reason+" Số tiền: "+money(quote.amount);const b=refund.querySelector("button");b.disabled=quote.amount<=0;b.onclick=async()=>{if(!confirm("Yêu cầu hoàn "+money(quote.amount)+"? Vé sẽ bị khóa trong lúc chờ."))return;b.disabled=true;try{const storage="cinema-refund-"+r.id;let key=sessionStorage.getItem(storage);if(!key){key=crypto.randomUUID();sessionStorage.setItem(storage,key)}await CinemaAuth.authorized("/bookings/"+r.id+"/refund","POST",undefined,{"Idempotency-Key":key});await checkout(r.id)}catch(e){notify(e.message,true);b.disabled=false}}}}catch(e){if(refund.isConnected)refund.querySelector("p").textContent=e.message}
   }
   if(r.status==="REFUND_PENDING"){
    const pending=document.createElement("section");pending.className="panel";pending.innerHTML='<h3>Đang xử lý hoàn vé</h3><p>Vé bị khóa, ghế chưa được giải phóng.</p><button id="refundRefresh">Kiểm tra lại</button>';target.append(pending);pending.querySelector("button").onclick=()=>checkout(r.id);
    if(r.channel==="COUNTER"&&user&&["ADMIN","STAFF"].includes(user.role))try{const refund=await CinemaAuth.authorized("/payments/refunds/by-reservation/"+r.id);if(refund.status==="PENDING"&&pending.isConnected){const button=document.createElement("button");button.textContent="Xác nhận đã hoàn "+money(refund.amount)+" tiền mặt (demo)";pending.append(button);button.onclick=async()=>{if(confirm("Xác nhận hoàn tiền mặt mô phỏng?"))try{await CinemaAuth.authorized("/payments/refunds/"+refund.id+"/cash-complete","POST");await checkout(r.id)}catch(e){notify(e.message,true)}}}}catch{}
   }   if(r.status==="CONFIRMED"){const exchange=document.createElement("section");exchange.className="panel";target.append(exchange);void CinemaExchange.form(exchange,r)}
   if(["EXCHANGE_PENDING","EXCHANGED"].includes(r.status)){const exchange=document.createElement("section");exchange.className="panel";target.append(exchange);void CinemaExchange.status(exchange,r.id)}  }catch(e){target.innerHTML=title("Không tìm thấy đơn");notify(e.message,true)}
 }
 async function list(container){try{const rows=await CinemaAuth.authorized("/bookings/me");if(!container.isConnected)return;container.innerHTML=rows.length?rows.map(b=>'<article class="card"><span class="pill">'+esc(b.status)+'</span><p>Ghế '+esc(b.items.map(i=>i.label).join(", "))+'</p><p>'+money(b.total)+'</p><a class="button secondary" href="#real-checkout/'+b.id+'">Xem đơn thật</a></article>').join(""):'<p>Chưa có đơn thật.</p>'}catch(e){container.textContent=e.message}}
 return {seats,checkout,list,stopStream};
})();