# Hướng dẫn cài đặt và sử dụng Cinema Booking

## 1. Yêu cầu

- .NET SDK 10.0, runtime .NET/ASP.NET Core 10.0.16 trở lên trong nhánh 10; PowerShell 7; Git.
- Docker Desktop hoặc Docker Engine có Compose v2 cho hạ tầng PostgreSQL, Redis, Kafka, MailHog. Trên Windows cần cấu hình Docker theo hướng dẫn của nhà cung cấp; không tự cài đặt nếu chưa được phép.
- Trình duyệt hiện đại, camera hoặc máy đọc QR khi thử check-in vật lý. Dùng HTTPS/loopback khi truy cập camera.
- Toàn bộ dữ liệu demo phải là giả. MOCK và CASH trong đề tài là mô phỏng, không thực hiện thu/hoàn tiền thật.

## 2. Lấy mã nguồn và build

Tại thư mục chứa README.md, docker-compose.yml và thư mục RapChieuPhim:

    dotnet --info
    dotnet restore RapChieuPhim/RapChieuPhim.slnx
    dotnet build RapChieuPhim/RapChieuPhim.slnx

Kiểm thử nhanh, không sử dụng Docker, không dùng CSDL cá nhân:

    pwsh -NoProfile -File tests/test-auth.ps1 -IncludeExport -IncludeNotifications
    dotnet run --project tests/RefundPolicyChecks
    dotnet run --project tests/ResilienceChecks

Các chế độ TTL, mất lỗi thanh toán, đổi vé, rate-limit và Testcontainers được mô tả tại docs/sprint-4/kiem-thu-tich-hop.md.

## 3. Chạy bằng Compose

Tạo .env cục bộ từ .env.example (không ghi đè .env hiện có), thay các giá trị demo bằng thông tin ngẫu nhiên, riêng biệt. Không bao giờ đưa .env lên GitHub. JWT_SIGNING_KEY, SERVICE_INTERNAL_KEY, PAYMENT_CALLBACK_KEY, TICKET_QR_KEY cần đủ 32 byte; đặt mật khẩu cơ sở dữ liệu mạnh và tài khoản bootstrap quản trị DEMO. Không dùng thông tin học tập/cá nhân thật.

    docker compose --profile observability config --quiet
    docker compose up -d --build
    docker compose ps

PostgreSQL khởi tạo chín CSDL theo database/*.sql. Volume pgdata giữ dữ liệu khi dừng. Chỉ tạo lại volume trong môi trường thử cô lập và khi chủ sở hữu đã đồng ý mất dữ liệu.

| Thành phần | Địa chỉ loopback |
|---|---|
| Giao diện qua Gateway | http://localhost:5090 |
| Gateway health | http://localhost:5090/gateway-health |
| Frontend tĩnh | http://localhost:5080 |
| Auth đến Report | http://localhost:5101 đến 5109 |
| MailHog | http://localhost:8025 |
| PostgreSQL (demo) | 127.0.0.1:5433 |
| Redis (demo) | 127.0.0.1:6380 |
| Prometheus / Grafana (profile observability) | http://localhost:9090 / 3000 |

Tạo dữ liệu có tiền tố [DEMO] bằng biến môi trường SEED_ADMIN_EMAIL và SEED_ADMIN_PASSWORD của quản trị thử:

    pwsh -NoProfile -File scripts/seed-demo.ps1 -DemoOnly

Có thể chạy hai lần, không tạo trùng. Sau khi seed, xóa biến tài khoản seed khỏi phiên PowerShell và bỏ thông tin bootstrap khỏi .env khi không còn cần. Không đăng nhập bằng mật khẩu thật.

## 4. Hướng dẫn theo vai trò

### Quản trị ADMIN

Đăng nhập, mở Quản trị. Tại Phim, thêm thể loại và phim. Tại Phòng, khai báo rạp, mẫu sơ đồ ghế STANDARD/VIP/COUPLE, tạo phòng từ mẫu ghế. Tại Lịch chiếu tạo suất tương lai, lựa chọn phim và phòng; thời gian kết thúc lấy từ thời lượng phim, không cho chồng lịch trong một phòng. Tại Bảng giá thiết lập hệ số và phụ thu, ngày lễ, chính sách hoàn/đổi. Tại Tài khoản tạo STAFF gắn mã rạp. Không cấp STAFF/ADMIN qua đăng ký khách.

### Khách CUSTOMER

Đăng ký bằng địa chỉ thử (example.test), đăng nhập, chọn Phim và lịch chiếu qua API. Mở suất tương lai, chọn một đến tám ghế khả dụng; ghế COUPLE phải đủ cặp. Giữ ghế trong 10 phút, giá do server chốt. Chọn giả lập thanh toán thành công hoặc thất bại; không kết nối cổng tiền thật. Chờ đơn xác nhận, kiểm tra vé và hóa đơn, tải PDF/QR. Tại Vé của tôi xem đơn, báo giá hoàn hoặc đổi suất nếu còn đủ điều kiện. Giao diện chính chỉ hiển thị dữ liệu từ các dịch vụ API (có thể dùng kho DEMO bộ nhớ hoặc PostgreSQL khi triển khai).

### Nhân viên STAFF

Đăng nhập tài khoản do ADMIN tạo. Dùng suất đúng rạp, chọn Tại quầy, giữ ghế và xác nhận thu tiền mặt DEMO. Hóa đơn phát hành sau khi đơn xác nhận. Mở Check-in QR, quét camera hoặc nhập chuỗi QR; chỉ giá trị đúng chữ ký, đúng rạp, hợp lệ theo giờ chiếu mới được chấp nhận. Quét lại phải bị từ chối. Với hoàn tiền mặt, nhân viên xác nhận mô phỏng đã hoàn.

### Báo cáo

ADMIN mở Dashboard, chọn khoảng ngày, xem doanh thu gộp, đã hoàn, điều chỉnh đổi, thuần và số vé, biểu đồ theo phim; tải Excel 3 sheet. Đối soát tổng tiền với API.

## 5. Vận hành và xử lý lỗi

- 401: đăng nhập lại; 403: vai trò/quyền hoặc rạp không đúng; 409: ghế/lịch xung đột, trạng thái thay đổi hoặc khóa chống lặp; 429: chờ Retry-After; 503: xem sức khỏe dịch vụ và hạ tầng.
- Kiểm tra docker compose ps, docker compose logs booking payment ticket; không chia sẻ log chứa token hoặc bí mật.
- Swagger: bật API_DOCS_ENABLED=true ở demo cục bộ rồi tạo lại service; ví dụ http://localhost:5101/swagger/index.html. Postman: import collection docs/postman/CinemaBooking.postman_collection.json, chỉ điền biến thử.
- Bật TELEMETRY_ENABLED=true và GRAFANA_ADMIN_PASSWORD tại .env, chạy docker compose --profile observability up -d --build để thử giám sát.
- Dừng dịch vụ: docker compose down. Không thêm -v nếu muốn giữ dữ liệu.

## 6. Nghiệm thu

Xem docs/progress.md, GitHub Actions và bộ kiểm thử. Kết quả kho bộ nhớ không thay thế hạ tầng thật. Chưa dùng tài khoản thanh toán thật hoặc email thật; bước nộp bài do sinh viên kiểm tra và thực hiện.
### Demo không cần Docker
Sau khi build, chạy pwsh -NoProfile -File scripts/run-demo-local.ps1 -DemoOnly. Mở 127.0.0.1:5090, dùng tài khoản ADMIN demo và mật khẩu ngẫu nhiên in ở terminal. Ctrl+C để dừng; toàn bộ dữ liệu là bộ nhớ, không thanh toán hoặc email thật. [Kịch bản kiểm thử trình duyệt](sprint-4/10.2-Nghiem-thu-ban-giao.md).
