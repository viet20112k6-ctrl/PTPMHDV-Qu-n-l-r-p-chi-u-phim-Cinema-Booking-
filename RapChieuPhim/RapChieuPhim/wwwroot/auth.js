"use strict";
// API thực qua Gateway cùng origin. Token chỉ ở phiên trình duyệt, không có nút tự chọn vai trò.
window.CinemaAuth=(()=>{
 let session=null;
 const key="cinema-auth-session";
 try{session=JSON.parse(sessionStorage.getItem(key)||"null")}catch{}
 function save(value){session=value; if(value)sessionStorage.setItem(key,JSON.stringify(value));else sessionStorage.removeItem(key)}
 async function request(path,method="GET",data,token,extraHeaders={},binary=false){let r;try{r=await fetch("/api/v1"+path,{method,headers:{...(data?{"Content-Type":"application/json"}:{}),...(token?{Authorization:"Bearer "+token}:{}),...extraHeaders},...(data?{body:JSON.stringify(data)}:{})})}catch{throw Error("Không kết nối được API Gateway.")}
  if(!r.ok){let problem;try{problem=await r.json()}catch{}throw Object.assign(Error(problem?.title||(r.status===401?"Phiên đăng nhập không hợp lệ.":r.status===403?"Bạn không có quyền thực hiện.":r.status===503?"Dịch vụ chưa sẵn sàng.":"Lỗi kết nối dịch vụ ("+r.status+").")),{status:r.status})}
  return r.status===204?null:binary?r.blob():r.json();
 }
 const user=()=>session?.user?{...session.user,name:session.user.fullName}:null;
 async function authenticate(data,register){save(await request("/auth/"+(register?"register":"login"),"POST",data));return user()}
 let refreshTask=null;
 async function refresh(){if(!session)throw Error("Cần đăng nhập.");if(!refreshTask){refreshTask=request("/auth/refresh","POST",{refreshToken:session.refreshToken}).then(save).finally(()=>{refreshTask=null})}await refreshTask}
 async function authorized(path,method="GET",data,extraHeaders={},binary=false){if(!session)throw Error("Cần đăng nhập.");
  if(Date.parse(session.expiresAt)<Date.now()+30000)await refresh();
  try{return await request(path,method,data,session.accessToken,extraHeaders,binary)}catch(e){if(e.status!==401)throw e;await refresh();return request(path,method,data,session.accessToken,extraHeaders,binary)}
 }
 async function current(){if(!session)return null;try{let u=await authorized("/users/me");save({...session,user:u});return user()}catch(e){save(null);throw e}}
 async function logout(){let old=session;save(null);if(old)try{if(Date.parse(old.expiresAt)<Date.now()+30000)old=await request("/auth/refresh","POST",{refreshToken:old.refreshToken});await request("/auth/logout","POST",{refreshToken:old.refreshToken},old.accessToken)}catch{ /* phiên trình duyệt đã được xóa */ }}
 return {authenticate,current,logout,authorized,download:path=>authorized(path,"GET",undefined,{},true)};
})();