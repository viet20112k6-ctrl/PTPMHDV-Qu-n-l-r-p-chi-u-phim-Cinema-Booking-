// UI-only simulation. Do not use this for production lock or payment.
window.CinemaBookings=(()=>{
 const M=window.CinemaMock, key="cinema-mock-orders-v1";let templates;
 const load=()=>{try{return JSON.parse(localStorage.getItem(key)||"[]")}catch{return []}},save=rows=>localStorage.setItem(key,JSON.stringify(rows));
 const uid=()=>crypto.randomUUID?.()||String(Date.now())+"-"+Math.random().toString(16).slice(2);
 function expire(){let rows=load(),changed=false;for(const b of rows)if(b.status==="HELD"&&b.expiresAt<=Date.now()){b.status="EXPIRED";changed=true}if(changed)save(rows);return rows}
 async function layout(roomId){if(!templates){const r=await fetch("/seat-templates.json");if(!r.ok)throw Error("Không tải được template");templates=await r.json()}return templates[roomId]}
 async function seatMap(showtimeId){let t=M.showtimes.find(s=>s.id===showtimeId);if(!t)throw Error("Suất chiếu không tồn tại");let rows=await layout(t.roomId);if(!rows)throw Error("Template không tồn tại");let orders=expire();let taken=new Map();orders.filter(b=>b.showtimeId===showtimeId&&["HELD","CONFIRMED"].includes(b.status)).forEach(b=>b.lines.forEach(s=>taken.set(s.id,b.status==="HELD"?"HELD":"SOLD")));
 return rows.flatMap((row,y)=>row.map((type,x)=>({id:String(y+1)+"-"+String(x+1),label:String.fromCharCode(65+y)+String(x+1).padStart(2,"0"),row:y+1,column:x+1,type,price:t.basePrice+(type==="VIP"?20000:type==="COUPLE"?30000:0),status:taken.get(String(y+1)+"-"+String(x+1))||"AVAILABLE"}))).filter(s=>s.type!=="AISLE")}
 async function hold(email,showtimeId,ids,channel="ONLINE"){const map=await seatMap(showtimeId),rows=expire(),seats=map.filter(s=>ids.includes(s.id));if(seats.length!==ids.length||seats.length<1||seats.length>8)throw Error("Chọn từ 1–8 ghế khác nhau");if(seats.some(s=>s.status!=="AVAILABLE"))throw Error("Ghế đã giữ/bán");if(channel==="ONLINE"&&rows.some(b=>b.user===email&&b.showtimeId===showtimeId&&b.status==="HELD"))throw Error("Bạn đã giữ ghế cho suất này");for(const s of seats.filter(x=>x.type==="COUPLE"))if(!seats.some(x=>x.row===s.row&&x.column===(s.column%2?s.column+1:s.column-1)))throw Error("Phải chọn đủ cặp ghế đôi");const b={id:uid().slice(0,12),showtimeId,user:email,channel,lines:seats,total:seats.reduce((a,x)=>a+x.price,0),expiresAt:Date.now()+600000,status:"HELD"};rows.push(b);save(rows);return b}
 function get(id,email){let b=expire().find(x=>x.id===id&&x.user===email);if(!b)throw Error("Đơn không tồn tại");return b}
 function list(email){return expire().filter(x=>x.user===email).reverse()}
 function pay(id,email,success){let rows=expire(),b=rows.find(x=>x.id===id&&x.user===email);if(!b||b.status!=="HELD")throw Error("Đơn không còn giữ ghế");b.status=success?"CONFIRMED":"CANCELLED";if(success)b.ticketCode="DEMO-"+uid().slice(0,8).toUpperCase();save(rows);return b}
 function cancel(id,email){return pay(id,email,false)}
 return {seatMap,hold,get,list,pay,cancel,expire};
})();