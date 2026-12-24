# Tiến độ thực hiện kế hoạch quản lý rạp chiếu phim (C#/.NET)

**Cách đọc:** [x] đã hoàn thành phạm vi mục; [ ] chưa hoàn thành hoặc còn bước kiểm thử. Không tính chức năng giả lập là nghiệp vụ thật.

## Giai đoạn 1 (tuần 1–2) — Phân tích, thiết kế và giao diện mẫu

### 1. Phân tích và thiết kế
- [x] **1.1 Đặc tả yêu cầu và ca sử dụng:** quản trị viên, nhân viên bán vé, khách hàng; quy tắc và tiêu chí nghiệm thu.
- [x] **1.2 Kiến trúc hệ thống:** phân chia 9 dịch vụ, chọn C#/.NET và vẽ sơ đồ kiến trúc.
- [x] **1.3 Thiết kế cơ sở dữ liệu:** sơ đồ ERD và cấu trúc 9 cơ sở dữ liệu PostgreSQL (tên bảng, cột, khóa và liên kết đã Việt hóa); chưa chạy lệnh tạo bảng trên máy chủ thật.
- [x] **1.4 Thiết kế luồng đặt vé:** sơ đồ tuần tự, thanh toán, soát vé, hoàn/đổi vé và cơ chế khóa ghế.

### 2. Hạ tầng và giao diện dữ liệu mẫu
- [ ] **2.1 Khởi tạo hạ tầng:** 85%: CI đã build 3 loại Docker image, cấu hình Compose hợp lệ; chưa chạy Compose toàn bộ tại máy phát triển. Kết quả mốc triển khai trước: đã có khung mã nguồn, Docker Compose, cổng API YARP. Biên dịch 0 lỗi, 0 cảnh báo; đã thử riêng dịch vụ xác thực, đặt vé và định tuyến cổng API. Chưa kiểm thử Docker, PostgreSQL, Redis, Kafka thật.
- [x] **2.2 Giao diện mẫu:** đăng nhập, phân quyền 3 vai trò, danh sách phim và lịch chiếu; đã kiểm thử trên máy.
- [x] **2.3 Đặt vé mẫu:** sơ đồ ghế JSON, giữ ghế 10 phút, thanh toán giả lập; đã kiểm thử trên máy.
- [x] **2.4 Giao diện quầy và quản trị:** 100%: Chrome trên Windows xác nhận ADMIN, STAFF, CUSTOMER, bán quầy, soát QR và dashboard; 19/19 kiểm tra. Mốc cũ: đã xây dựng bán vé, soát vé QR, quản trị và bảng tổng quan; kiểm thử logic đạt trên máy đám mây, cần kiểm thử giao diện trên máy Windows.
- [x] **2.5 Đặc tả API và sự kiện:** OpenAPI cho 9 dịch vụ và cấu trúc sự kiện Kafka; đã kiểm tra JSON, tham chiếu và tham số. Chưa phải kết quả chạy nghiệp vụ thật.

## Giai đoạn 2 (tuần 3–4) — Xác thực, danh mục và đặt vé

### 3. Xác thực và danh mục
- [x] **3.1 Đăng ký, đăng nhập và phân quyền:** 100%: Chrome đăng ký CUSTOMER, đăng nhập ADMIN/STAFF, chặn quyền ADMIN với STAFF; xác thực/refresh/RBAC PostgreSQL thật qua CI. Kết quả mốc triển khai trước: 90%: API đăng ký/đăng nhập, JWT 15 phút, refresh token xoay vòng, đăng xuất, PostgreSQL repository, phân quyền 3 vai trò tại Gateway và dịch vụ, nối giao diện. Build 0 lỗi, 0 cảnh báo; 23 kiểm thử HTTP qua Gateway với kho thử nghiệm bộ nhớ đạt. Chưa kiểm thử PostgreSQL thật và giao diện thao tác trên trình duyệt.
- [ ] **3.2 Quản lý phim:** 95%: CRUD phim/thể loại PostgreSQL thật qua CI; đã sửa ánh xạ mảng thể loại. Kết quả mốc triển khai trước: 90%: thêm/xem/sửa/ngừng chiếu phim, thêm và chọn nhiều thể loại, thời lượng và phân loại độ tuổi; kiểm tra ADMIN tại Gateway và dịch vụ, nối giao diện thật. 46/46 kiểm thử HTTP mục 3.1–3.2 với kho bộ nhớ đạt; chưa thử PostgreSQL thật và thao tác trình duyệt.
- [ ] **3.3 Quản lý rạp và phòng chiếu:** 95%: CRUD rạp/phòng/sơ đồ ghế PostgreSQL thật qua CI. Kết quả mốc triển khai trước: 90%: thêm/sửa rạp, tạo/sửa phòng, tạo mẫu sơ đồ ghế và tự sinh ghế thường/VIP/đôi, bỏ qua lối đi; bảo toàn mã ghế khi sửa phòng. Nối giao diện quản trị, phân quyền ADMIN. 69/69 HTTP qua Gateway (3.1–3.3) với kho thử nghiệm bộ nhớ đạt; chưa thử PostgreSQL thật và thao tác trình duyệt.
- [ ] **3.4 Quản lý suất chiếu:** 95%: lịch chiếu, chồng lịch và quy tắc giá PostgreSQL thật qua CI. Kết quả mốc triển khai trước: 90%: tạo/hủy suất, lấy thời lượng phim và định dạng phòng qua HTTP, chống trùng giờ bằng ràng buộc PostgreSQL, tính giá theo loại ghế/giờ/ngày/định dạng, nối giao diện. 98/98 kiểm thử HTTP 3.1–3.4 với kho bộ nhớ đạt; chưa thử PostgreSQL thật và thao tác trình duyệt.

### 4. Chức năng đặt vé cốt lõi
- [x] **4.1 Giữ ghế tạm thời:** 100%: Chrome giữ ghế và khóa giá, giữ ghế Redis/PostgreSQL thật đạt. Kết quả mốc triển khai trước: 85%: sơ đồ ghế thật, giữ đồng thời 1–8 ghế trong 10 phút bằng Redis Lua, kiểm tra cặp ghế đôi, khóa giá và lưu đơn/PostgreSQL, khóa chống lặp, kiểm tra chủ đơn, hủy giữ và nối giao diện. 123/123 kiểm thử HTTP (3.1–4.1) với kho bộ nhớ đạt; chưa kiểm thử Redis/PostgreSQL thật, hết hạn theo thời gian thực và thao tác trình duyệt.
- [x] **4.2 Chống đặt trùng ghế:** 100%: Redis 1/500 và PostgreSQL 1/20 thắng tranh ghế, hết hạn và Outbox đạt. Kết quả mốc triển khai trước: 85%: khóa chính ghế/suất và chỉ mục đơn đang giữ; kiểm tra phiên bản đơn khi hủy, tiến trình nền dọn đơn HELD hết hạn và ghi outbox booking.expired trong giao dịch. 126/126 HTTP (cạnh tranh hai người chỉ một thành công); lượt thử TTL 3 giây riêng 104/104 xác nhận worker tự nhả ghế. Chưa thử Redis/PostgreSQL thật và tải k6.
- [x] **4.3 Cập nhật ghế tức thời:** 100%: Chrome nhận WebSocket và hiển thị ghế; WebSocket qua Gateway với PostgreSQL/Redis thật đạt. Kết quả mốc triển khai trước: 90%: WebSocket qua Gateway, gửi snapshot ban đầu và trạng thái khi ghế đổi; giao diện tự cập nhật và kết nối lại. 132/132 kiểm tra qua Gateway đạt gồm handshake, HELD và AVAILABLE. Chưa thử hạ tầng thật và trình duyệt.
- [ ] **4.4 Kiểm thử đồng thời:** 95%: Redis Lua 1/500 thắng tranh ghế, k6 HTTP làm ấm đạt; chưa đo cold burst Linux. Kết quả mốc triển khai trước: 90%: k6 v2.4.0 500 VU, 500/500 kiểm tra đạt khi khởi tạo kết nối rồi gửi đồng thời: 1 giữ thành công, 499 xung đột, 0 lỗi bất ngờ; Gateway vẫn HTTP 200. Đã tối ưu tranh khóa trước khi gọi danh mục. Kết nối TCP lạnh đồng loạt còn bị từ chối trên Windows; chưa thử Redis/PostgreSQL thật.

## Giai đoạn 3 (tuần 5–6) — Thanh toán, phát hành, soát và hoàn/đổi vé

### 5. Thanh toán và điều phối giao dịch
- [ ] **5.1 Thanh toán:** 95%: thanh toán MOCK PostgreSQL thật qua CI. Kết quả mốc triển khai trước: 90%: tạo phiên thanh toán MOCK từ đơn của chủ tài khoản, lấy số tiền đã khóa từ Booking, chống xử lý lặp, callback HMAC mô phỏng, ghi outbox payment.succeeded/failed, nối giao diện. 153/153 kiểm tra đạt với kho bộ nhớ. Chưa chạy PostgreSQL thật; chưa xác nhận đơn/hoàn tiền vì Saga ở 5.2.
- [ ] **5.2 Xác nhận đơn qua Kafka:** 95%: Saga PostgreSQL/Redis/Kafka thật, xác nhận/hủy đơn đạt; bù trừ TTL ngắn kiểm thử bộ nhớ. Kết quả mốc triển khai trước: 85%: Outbox publisher Kafka, Inbox chống sự kiện lặp, PENDING_PAYMENT→CONFIRMED/SOLD hoặc CANCELLED/EXPIRED; bù trừ thanh toán MOCK đến muộn, retry/DLQ. 160/160 kiểm tra luồng chính, 109/109 kiểm tra hết hạn/bù trừ bằng bridge thử nghiệm bộ nhớ; chưa kiểm thử Kafka/PostgreSQL/Redis thật.
- [ ] **5.3 Hóa đơn và bán vé tại quầy:** 95%: thu tiền mặt demo và hóa đơn qua Kafka/PostgreSQL thật đạt. Kết quả mốc triển khai trước: 90%: kênh COUNTER đúng rạp, STAFF/ADMIN xác nhận thu tiền mặt mô phỏng, Saga xác nhận ghế, tạo hóa đơn một lần, xem/in hóa đơn đúng chủ tài khoản. 185/185 kiểm tra đạt với kho bộ nhớ và bridge sự kiện; chưa thử hạ tầng thật hoặc thao tác in trên trình duyệt.

### 6. Phát hành và soát vé
- [x] **6.1 Tạo vé:** 100%: Chrome tải QR/PDF hợp lệ; QR HMAC/PDF và phát vé qua Kafka/PostgreSQL thật đạt. Kết quả mốc triển khai trước: mã QR có chữ ký HMAC, in vé PDF.
- [ ] **6.2 Soát vé:** 95%: soát vé PostgreSQL thật, hai lượt đồng thời chỉ một đạt; Chrome STAFF soát QR đúng và chặn lượt lặp; chưa camera vật lý. Kết quả mốc triển khai trước: 90%: kiểm tra QR HMAC, đúng rạp, 30 phút trước chiếu tới kết thúc; UPDATE trạng thái nguyên tử và nhật ký soát duy nhất, nối giao diện máy đọc QR/camera. 220/220 kiểm tra đạt, hai lượt quét đồng thời chỉ một thành công. Chưa thử PostgreSQL/Kafka thật và camera vật lý.
- [ ] **6.3 Gửi vé:** 90%: consumer ticket.issued, hàng đợi chống lặp, SMTP demo MailHog, gửi QR/PDF tới email chủ vé, retry và trạng thái ADMIN. Kiểm thử SMTP loopback đạt 2 email thử đúng người nhận, một lỗi tạm thời tự retry, không gửi lặp; 210/210 kiểm tra. Chưa thử Kafka/PostgreSQL/MailHog Docker thật.

### 7. Hoàn và đổi vé
- [ ] **7.1 Hoàn vé:** 85%: chính sách cấu hình 24h/2h, báo giá, khóa vé REFUND_PENDING, Saga hoàn MOCK hoặc CASH sau xác nhận thủ công, chỉ nhả ghế khi hoàn thành, hủy vé. 264/264 kiểm tra + 5 kiểm tra biên đạt, chưa thử Kafka/PostgreSQL/Redis thật.
- [ ] **7.2 Đổi vé:** 85%: chọn suất/ghế mới, tính chênh lệch + phí, giữ ghế mới trước, khóa vé cũ, Saga đổi MOCK; thành công phát vé/hóa đơn mới và hủy vé cũ, lỗi hoặc quá hạn khôi phục vé cũ. 306/306 kiểm tra, 116/116 thử hết hạn/bù trừ; chưa thử hạ tầng thật, đổi CASH/VNPAY chưa hỗ trợ.

## Giai đoạn 4 (tuần 7–8) — Báo cáo, chất lượng và bàn giao

### 8. Báo cáo doanh thu
- [ ] **8.1 Tổng hợp doanh thu:** 90%: consumer Kafka sổ bút toán doanh thu chống lặp, tổng theo phim/suất/ngày, trừ tiền hoàn và điều chỉnh đổi, phân quyền ADMIN. 329/329 kiểm tra, đối soát gross 510.000 – refund 200.000 – điều chỉnh 140.000 = net 170.000 trên dữ liệu thử; chưa thử Kafka/PostgreSQL thật.
- [ ] **8.2 Bảng tổng quan doanh thu:** 95%: Chrome đối soát 160.000 đồng và tải Excel thành công; dashboard quản trị lọc ngày, thẻ tổng gộp/hoàn/đổi/thuần/vé, biểu đồ theo phim, bảng phim/suất/ngày và xuất Excel ClosedXML 3 sheet. 333/333 kiểm tra; số tiền trong Excel khớp API, chưa thử hạ tầng thật/trình duyệt.

### 9. Chất lượng và vận hành
- [ ] **9.1 Bảo vệ và chịu lỗi API:** 95%: biên dịch và các bộ kiểm thử resilience/rate-limit đạt trên CI Linux. Kết quả mốc triển khai trước: 90%: giới hạn giữ ghế theo tài khoản (15/phút mặc định), auth theo IP, 429 JSON/Retry-After, retry chỉ GET/HEAD và circuit breaker 5 lỗi/15 giây, thử hồi phục. 103/103 kiểm tra HTTP + 6/6 kiểm tra resilience đạt; chưa thử hạ tầng triển khai thật.
- [ ] **9.2 Dữ liệu mẫu và giám sát:** 85%: seed DEMO API chạy hai lần không trùng; OpenTelemetry traces/metrics ở Gateway/Frontend/services, collector OTLP, Prometheus và Grafana profile. 102/102 kiểm tra seed, metric/trace đạt, YAML 18 dịch vụ hợp lệ; chưa chạy stack Docker thật.
- [ ] **9.3 Kiểm thử:** 90%: bổ sung Testcontainers PostgreSQL/Redis/Kafka, 9 schema, cạnh tranh ghế, TTL, Outbox, Kafka và bộ HTTP end-to-end không bridge; biên dịch 0 lỗi và 0 cảnh báo. 343/343 kiểm tra HTTP bộ nhớ (bao gồm SMTP demo và báo cáo) đạt. CI Linux chạy 23/23 kiểm tra hạ tầng và 207/207 HTTP thật đến soát vé; chưa mở rộng hoàn/đổi/báo cáo/SMTP trên container.
- [ ] **9.4 Tài liệu, tích hợp tự động và đóng gói:** 95%: Swagger UI từ OpenAPI runtime, Postman 15 yêu cầu, cấu hình CI 3 job, Docker Compose 18 dịch vụ và Dockerfiles; ghim gói mật mã đã vá. YAML/JSON hợp lệ; cả 3 job CI xanh, build 3 loại image, 345/345 HTTP bộ nhớ (và 111/118/105/104 các nhóm riêng). Chưa chạy toàn bộ Compose ở máy phát triển.

### 10. Bàn giao
- [ ] **10.1 Báo cáo và hướng dẫn:** 95%: hướng dẫn cài đặt, vận hành, sử dụng theo 3 vai trò; báo cáo Word C#/.NET 10 riêng 11 trang đã kết xuất và kiểm tra. Bản Word gốc giữ nguyên, sinh viên điền bìa và rà soát trước nộp.
- [ ] **10.2 Nghiệm thu:** 90%: Chrome 19/19, demo local, slide 10 trang, video 54,2 giây đã kiểm tra; sinh viên điền bìa và nộp bài. Bổ sung kiểm thử container hoàn/đổi/SMTP/báo cáo đang chạy.

Mỗi mục có commit riêng. Dữ liệu riêng tư và bí mật cấu hình không đưa lên GitHub. Tên công nghệ, định danh mã nguồn và đường dẫn kỹ thuật giữ nguyên để dễ đối chiếu.

## Bằng chứng CI 24/12/2026
Lượt chạy https://github.com/viet20112k6-ctrl/PTPMHDV-Qu-n-l-r-p-chi-u-phim-Cinema-Booking-/actions/runs/51595931431 trên commit e38e4a745bb917797338c38a864bf5fed1f443c0: ba job thành công. Testcontainers 23 kiểm tra (gồm 207 HTTP với PostgreSQL/Redis/Kafka thật); hồi quy 345 HTTP bộ nhớ, Saga hết hạn 111, đổi hết hạn 118, rate-limit 105, seed 104; build sạch và 3 loại image Docker. Kho bộ nhớ không thay kiểm thử container ở luồng còn thiếu.
