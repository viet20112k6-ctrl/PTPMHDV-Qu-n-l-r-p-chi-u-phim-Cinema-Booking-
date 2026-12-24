# Tiến độ thực hiện kế hoạch Cinema Booking C#/.NET 10

Cập nhật 24/12/2026. 31/33 mục hoàn thành phạm vi kế hoạch; 2 mục còn bước nghiệm thu thủ công. Không sử dụng thanh toán thật hay email thật; mức hoàn thành là của bản mẫu học tập, không phải cam kết vận hành sản xuất.

## Giai đoạn 1 — 100%

### 1. Phân tích và thiết kế
- [x] **1.1 Đặc tả yêu cầu và ca sử dụng:** 100%; 3 vai trò, quy tắc và tiêu chí nghiệm thu.
- [x] **1.2 Kiến trúc:** 100%; 9 dịch vụ C#/.NET, REST/Kafka, YARP, sơ đồ triển khai.
- [x] **1.3 CSDL:** 100%; 9 schema PostgreSQL tiếng Việt không dấu, ERD, khóa/ràng buộc; Testcontainers tạo mỗi schema hai lần đạt.
- [x] **1.4 Luồng đặt vé:** 100%; sơ đồ tuần tự giữ ghế, Saga, soát vé và hoàn/đổi.

### 2. Hạ tầng và giao diện
- [x] **2.1 Khởi tạo hạ tầng:** 100%; Docker Compose 18 thành phần, health 9 service/Gateway, Kafka, MailHog và giám sát chạy thành công trên CI Linux.
- [x] **2.2 Giao diện:** 100%; ASP.NET Core/HTML/CSS/JS, đăng nhập, menu theo vai trò và danh mục phim/lịch chiếu API thật.
- [x] **2.3 Đặt vé:** 100%; sơ đồ ghế, giữ 10 phút, giá chốt, thanh toán mô phỏng; Chrome kiểm tra đạt.
- [x] **2.4 Quầy/quản trị:** 100%; Chrome kiểm tra bán quầy, QR, form phim, rạp/phòng/ghế, lịch, giá và Dashboard.
- [x] **2.5 API/sự kiện:** 100%; OpenAPI 9 service, hợp đồng Kafka và Swagger runtime.

## Giai đoạn 2 — 100%

### 3. Xác thực và danh mục
- [x] **3.1 Xác thực:** 100%; đăng ký, đăng nhập JWT, refresh xoay vòng, đăng xuất, RBAC 3 vai trò, kiểm tra ở Gateway và service; HTTP PostgreSQL và Chrome đạt.
- [x] **3.2 Phim:** 100%; CRUD phim/thể loại, ngừng chiếu giữ lịch sử, thời lượng và phân loại; PostgreSQL và form ADMIN Chrome đạt.
- [x] **3.3 Rạp/phòng:** 100%; quản lý rạp, mẫu, phòng, tự sinh ghế, giữ ổn định mã; PostgreSQL và form tạo 12 ghế Chrome đạt.
- [x] **3.4 Suất/giá:** 100%; thời lượng theo phim, giờ Việt Nam, cấm lịch chồng phòng bằng PostgreSQL, giá theo loại ghế/giờ/ngày; Chrome tạo suất, chặn trùng và xác minh 90.000 × 1,2 + 5.000 = 113.000.

### 4. Đặt vé cốt lõi
- [x] **4.1 Giữ ghế:** 100%; Redis Lua toàn nhóm, 1–8 ghế, cặp ghế đôi, 10 phút, khóa giá và Idempotency-Key; Redis/PostgreSQL và Chrome đạt.
- [x] **4.2 Chống bán trùng:** 100%; khóa chính ghế/suất, CAS phiên bản, worker hết hạn nhả ghế và Outbox. PostgreSQL thật 1/20 thắng, Redis 1/500 thắng.
- [x] **4.3 WebSocket:** 100%; snapshot, thay đổi trạng thái, reconnect qua Gateway; HTTP thật và Chrome đạt.
- [x] **4.4 Tải k6:** 100% tiêu chí 500 lượt giữ cùng ghế: 1 HTTP 200, 499 HTTP 409, 0 lỗi bất ngờ khi làm ấm TCP trên Windows; kết nối lạnh đồng loạt từng bị từ chối, chưa kết luận tải production. Redis thật 1/500 đạt trên CI.

## Giai đoạn 3 — 99,44%

### 5. Thanh toán/Saga
- [x] **5.1 Thanh toán:** 100%; MOCK theo phạm vi kế hoạch, callback HMAC mô phỏng, chống lặp, số tiền từ đơn. PostgreSQL và Chrome đạt; không thu tiền thật.
- [x] **5.2 Saga/Outbox:** 100%; Kafka thật, Inbox chống lặp, xác nhận/hủy đơn và ghế, bù trừ thanh toán đến muộn kiểm thử TTL ngắn, retry/DLQ. Các ca HTTP hạ tầng và kho bộ nhớ đạt.
- [x] **5.3 Quầy/hóa đơn:** 100%; thu CASH mô phỏng, kiểm tra đúng nhân viên/rạp, phát hành hóa đơn một lần, Chrome tải trạng thái và hóa đơn.

### 6. Vé và soát vé
- [x] **6.1 Vé:** 100%; QR HMAC, PDF, mỗi chi tiết một vé, quyền chủ vé; PostgreSQL/Kafka và tải QR/PDF Chrome đạt.
- [ ] **6.2 Soát vé:** 95%; cửa sổ giờ chiếu, đúng rạp/chữ ký; hai lượt đồng thời chỉ một thành công, Chrome STAFF QR hợp lệ và quét lại bị từ chối. Camera/máy quét vật lý chưa thử.
- [x] **6.3 Email:** 100% phạm vi demo; PostgreSQL/Kafka + SMTP loopback thực tế gửi đúng 3 thư tổng, retry lỗi giả, đính kèm QR/PDF và không lặp; MailHog Compose health đạt. Không gửi email người thật.

### 7. Hoàn/đổi
- [x] **7.1 Hoàn vé:** 100%; chính sách 24h/2h, hoàn toàn bộ/một phần, MOCK và CASH xác nhận thủ công, khóa/hủy vé và nhả ghế sau hoàn. CI thật và Chrome hoàn vé/nhả ghế đạt.
- [x] **7.2 Đổi vé:** 100% phạm vi MOCK; giữ ghế mới trước, chênh lệch và phí, đổi lỗi giữ vé cũ, thành công phát vé/hóa đơn mới, hết hạn/bù trừ. CI thật và Chrome đổi thất bại/thành công với chênh lệch 20.000 đồng đạt. CASH/VNPAY và độ bền sau gián đoạn bất thường là hướng mở rộng.

## Giai đoạn 4 — 99,17%

### 8. Báo cáo
- [x] **8.1 Doanh thu:** 100%; ledger Kafka/PostgreSQL theo phim/suất/ngày chống lặp. Đối soát CI thật gộp 480.000, hoàn 200.000, điều chỉnh -70.000, thuần 210.000 đồng.
- [x] **8.2 Dashboard:** 100%; lọc ngày, biểu đồ, bảng tổng hợp, Excel 3 sheet; đối soát CI thật và tải Excel Chrome, demo hai vé thuần 160.000 đồng.

### 9. Chất lượng và vận hành
- [x] **9.1 Rate limit/chịu lỗi:** 100%; Redis Lua chia sẻ giữa Gateway (15 giữ ghế/phút/tài khoản mặc định, 30 auth/IP, 1000 Gateway/IP), 429 Retry-After, 503 khi Redis lỗi; demo fallback bộ nhớ. Hai Gateway 3/20 lượt được phép, TTL/hai tài khoản tách biệt; HTTP 429 thật. Retry chỉ GET/HEAD, circuit breaker và telemetry test đạt.
- [x] **9.2 Dữ liệu mẫu/giám sát:** 100%; seed hai lần không trùng, OpenTelemetry trace/metric, Collector nhận metric HTTP, Prometheus scrape, Grafana health trong Compose thật.
- [x] **9.3 Kiểm thử:** 100%; 26/26 kiểm tra Testcontainers, bao gồm 254/254 HTTP PostgreSQL/Redis/Kafka thật đến hoàn/đổi, SMTP loopback, báo cáo và giới hạn tần suất. 345/345 HTTP bộ nhớ; ca TTL/lỗi/rate/seed riêng; 34/34 Chrome (19 chính, 9 quản trị, 6 hoàn/đổi).
- [x] **9.4 Swagger/Postman/CI/Docker:** 100%; Swagger runtime HTTP 200, Postman 15 yêu cầu JSON, GitHub Actions 3 job xanh gồm smoke test Compose 18 thành phần, 3 loại image Docker.

### 10. Bàn giao
- [x] **10.1 Báo cáo/hướng dẫn:** 100%; Word C#/.NET 10 15 trang, phụ lục ảnh demo, hướng dẫn cài đặt/vận hành và 3 vai trò. Bản Word cũ giữ nguyên, thông tin sinh viên/giảng viên để người dùng điền.
- [ ] **10.2 Nghiệm thu/bàn giao:** 95%; 34/34 Chrome, 254/254 HTTP hạ tầng thật, 10 slide bảo vệ, 54,2 giây video quay giao diện 1280×720 không audio. Còn sinh viên rà soát bìa và nộp bài; không tự nộp thay.

## Bằng chứng

- [CI đầy đủ 3 job, Compose + Redis phân tán](https://github.com/viet20112k6-ctrl/PTPMHDV-Qu-n-l-r-p-chi-u-phim-Cinema-Booking-/actions/runs/51600729613): build sạch, 254 HTTP, 26 Testcontainers, hồi quy 345 và 111/118/105/104 nhóm riêng.
- [CI mở rộng hoàn/đổi, SMTP, báo cáo](https://github.com/viet20112k6-ctrl/PTPMHDV-Qu-n-l-r-p-chi-u-phim-Cinema-Booking-/actions/runs/51599270522).
- [CI smoke Compose đầy đủ](https://github.com/viet20112k6-ctrl/PTPMHDV-Qu-n-l-r-p-chi-u-phim-Cinema-Booking-/actions/runs/51599805982).
- Mã kiểm thử: tests/test-auth.ps1, tests/InfrastructureChecks, tests/browser, tests-k6. Dữ liệu demo không phải dữ liệu rạp thực.

Mỗi mốc có commit riêng. Bí mật, tệp Office/video cá nhân chỉ giữ cục bộ, không đưa lên GitHub. Hệ thống không tự triển khai công khai hay thực hiện thanh toán thật.