// Sprint 1 mock catalog. All data is fictional and lives in this browser only.
window.CinemaMock=(()=>{
 const time=(hours)=>new Date(Date.now()+hours*3600000).toISOString();
 const movies=[
  {id:"m1",title:"Hành trình ánh sao",genre:"Phiêu lưu",duration:120,rating:"T13",description:"Một hành trình đến những vì sao và tìm lại niềm hy vọng.",icon:"✦",color:"#435585"},
  {id:"m2",title:"Một ngày thật đẹp",genre:"Hài",duration:95,rating:"P",description:"Những khoảnh khắc nhỏ làm nên tình bạn lớn.",icon:"☀",color:"#74534e"},
  {id:"m3",title:"Bí mật thành phố",genre:"Hành động",duration:110,rating:"T16",description:"Bí ẩn bất ngờ giữa một thành phố về đêm.",icon:"◆",color:"#403d68"}];
 const cinemas=[{id:"c1",name:"Cinema Việt - Hà Nam",address:"Phủ Lý, Hà Nam"}];
 const rooms=[{id:"r1",cinemaId:"c1",name:"Phòng 01",rows:8,columns:10},{id:"r2",cinemaId:"c1",name:"Phòng 02",rows:6,columns:8}];
 const showtimes=[{id:"s1",movieId:"m1",roomId:"r1",startsAt:time(2),basePrice:80000},{id:"s2",movieId:"m2",roomId:"r1",startsAt:time(5),basePrice:75000},{id:"s3",movieId:"m3",roomId:"r2",startsAt:time(3),basePrice:85000}];
 const prices=[{type:"STANDARD",surcharge:0},{type:"VIP",surcharge:20000},{type:"COUPLE",surcharge:30000}]; const roles=[{role:"CUSTOMER",name:"Khách hàng demo",email:"khach@cinema.example"},{role:"STAFF",name:"Nhân viên demo",email:"staff@cinema.example"},{role:"ADMIN",name:"Quản trị demo",email:"admin@cinema.example"}];
 function login(role){const user=roles.find(x=>x.role===role);if(!user)throw Error("Vai trò không hợp lệ");sessionStorage.setItem("cinema-mock-user",JSON.stringify(user));return user}
 function current(){try{return JSON.parse(sessionStorage.getItem("cinema-mock-user")||"null")}catch{return null}}
 function logout(){sessionStorage.removeItem("cinema-mock-user")}
 return {movies,cinemas,rooms,showtimes,prices,roles,login,current,logout};
})();