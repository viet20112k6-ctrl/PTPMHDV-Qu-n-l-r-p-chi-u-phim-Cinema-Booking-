const {chromium}=require("playwright"),assert=require("node:assert/strict");
const root=process.env.BROWSER_BASE_URL||"http://127.0.0.1:5090",u=new URL(root);
if(process.env.DEMO_ONLY!=="1"||!process.env.DEMO_ADMIN_PASSWORD||u.hostname!=="127.0.0.1"||u.protocol!=="http:"||!u.port)throw new Error("Chỉ chạy test trên demo loopback cô lập.");
(async()=>{
 const bridge=await fetch("http://127.0.0.1:"+(Number(u.port)+15)+"/__test/events");if(bridge.status!==401)throw new Error("Không có bridge demo, dừng trước khi ghi dữ liệu.");
 const browser=await chromium.launch({...(process.env.BROWSER_EXECUTABLE?{executablePath:process.env.BROWSER_EXECUTABLE}:{}),headless:true,args:["--disable-background-networking"]});
 const context=await browser.newContext({viewport:{width:1280,height:720}});await context.route("**/*",route=>new URL(route.request().url()).hostname==="127.0.0.1"||route.request().url().startsWith("blob:")?route.continue():route.abort());
 const page=await context.newPage();page.setDefaultTimeout(15000);page.on("dialog",d=>d.accept());const errors=[];page.on("pageerror",e=>errors.push(e.message));let count=0;const pass=x=>console.log("PASS "+(++count)+": "+x);
 async function orderState(state){for(let i=0;i<45;i++){await page.reload();await page.locator("#content .pill").first().waitFor();if((await page.locator("#content .pill").first().innerText())===state)return;await page.waitForTimeout(400)}throw Error("Đơn không đạt "+state)}
 try{
  // Chuẩn bị một suất thứ hai bằng tài khoản ADMIN demo, không chạm dữ liệu thật.
  const login=await page.request.post(root+"/api/v1/auth/login",{data:{email:"admin@example.test",password:process.env.DEMO_ADMIN_PASSWORD}});assert.ok(login.ok());const auth=await login.json();const headers={Authorization:"Bearer "+auth.accessToken};
  const first=(await (await page.request.get(root+"/api/v1/showtimes")).json())[0];const newShow=await page.request.post(root+"/api/v1/showtimes",{headers,data:{movieId:first.movieId,auditoriumId:first.auditoriumId,startsAt:new Date(Date.now()+3*86400000).toISOString(),basePrice:90000,format:first.format}});assert.ok(newShow.ok());const alt=await newShow.json();
  await page.goto(root+"/#register");await page.locator("input[name=fullName]").fill("Khách đổi vé DEMO");await page.locator("input[name=email]").fill("after-sale-browser@example.test");await page.locator("input[name=password]").fill("AfterSale-Demo-Only2026");await page.locator("#authForm button").click();await page.waitForURL("**/#movies");
  await page.locator("a[href='#real-seat/"+first.id+"']").first().click();await page.locator("#realSeatGrid button.available.standard").first().click();await page.locator("#realHold").click();await page.waitForURL("**/#real-checkout/*");await page.locator("#mockSuccess").click();await page.locator("#content .pill").filter({hasText:"CONFIRMED"}).waitFor();pass("Khách mua vé MOCK");
  const oldURL=page.url(),oldId=new URL(oldURL).hash.split("/")[1];
  async function exchange(failure){await page.locator("#exchangeShow").selectOption(alt.id);await page.locator("#exchangeLoad").click();await page.locator("#exchangeSeats button.standard:not([disabled])").first().click();assert.match(await page.locator("#exchangeDifference").innerText(),/20[.\s]?000/);await page.locator("#exchangeFail").setChecked(failure);await page.locator("#exchangeSubmit").click();}
  await exchange(true);await page.waitForTimeout(1500);await orderState("CONFIRMED");pass("Đổi lỗi khôi phục đơn cũ");
  await exchange(false);await orderState("EXCHANGED");await page.getByRole("link",{name:"Xem đơn mới"}).click();await page.waitForURL("**/#real-checkout/*");assert.notEqual(new URL(page.url()).hash.split("/")[1],oldId);await orderState("CONFIRMED");pass("Đổi thành công mở đơn mới, chênh lệch 20.000");
  await page.locator("#requestRefund").waitFor();await page.locator("#requestRefund").click();await orderState("REFUNDED");pass("Yêu cầu hoàn tiền và trạng thái REFUNDED từ UI");
  await page.getByRole("link",{name:"Phim & lịch chiếu",exact:true}).click();await page.locator("a[href='#real-seat/"+alt.id+"']").first().click();await page.locator("#realSeatGrid button.available.standard").first().waitFor();assert.equal(await page.locator("#realSeatGrid button.available.standard").count(),4);pass("Nhả ghế sau hoàn vé");
  assert.deepEqual(errors,[]);pass("Không lỗi JavaScript runtime");console.log("PASSED "+count+" after-sale browser checks.");
 }finally{await context.close();await browser.close();}
})().catch(e=>{console.error(e.message);process.exitCode=1});