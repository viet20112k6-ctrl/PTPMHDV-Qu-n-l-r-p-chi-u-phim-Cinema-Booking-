# 9.3 — Kiểm thử đơn vị và tích hợp

## Kiểm thử nhanh không cần Docker

Từ thư mục gốc, chạy:

    dotnet build RapChieuPhim/RapChieuPhim.slnx
    dotnet run --project tests/RefundPolicyChecks
    dotnet run --project tests/ResilienceChecks
    pwsh -NoProfile -File tests/test-auth.ps1 -IncludeExport -IncludeNotifications
    pwsh -NoProfile -File tests/test-auth.ps1 -SagaExpiryTest
    pwsh -NoProfile -File tests/test-auth.ps1 -ExchangeExpiryTest
    pwsh -NoProfile -File tests/test-auth.ps1 -RateTest
    pwsh -NoProfile -File tests/test-auth.ps1 -SeedTest

Các tiến trình mở cổng loopback ngẫu nhiên, JWT ngẫu nhiên, dữ liệu thử bộ nhớ và bridge sự kiện riêng. Không sử dụng tiền thật hoặc CSDL thật.

## Kiểm thử hạ tầng Testcontainers

Yêu cầu .NET 10, PowerShell 7, Docker daemon hoạt động và cho phép tải image. Từ thư mục gốc:

    dotnet build RapChieuPhim/RapChieuPhim.slnx
    dotnet run --project tests/InfrastructureChecks -- .

Bộ thử tạo PostgreSQL 16, Redis 7, Kafka Confluent 7.8 trong container dùng một lần; tạo 9 CSDL riêng hậu tố _test, chạy schema hai lần, 500 lượt giữ một ghế qua Redis Lua, TTL, khóa đúng chủ, 20 giao dịch cạnh tranh ghế PostgreSQL, hủy/hết hạn/outbox, gửi/nhận Kafka. Sau đó chạy HTTP thật với PostgreSQL/Redis/Kafka cho xác thực, danh mục, giữ ghế, thanh toán MOCK/CASH demo, Saga, hóa đơn, vé, soát vé; không dùng bridge.

Container tự dọn sau khi kết thúc. Không truyền chuỗi kết nối của khách hàng. Lỗi kiểm thử trả mã thoát khác 0. Các luồng hoàn/đổi, báo cáo, SMTP vẫn cần mở rộng kiểm thử hạ tầng thật.

## Trạng thái xác minh

Project InfrastructureChecks restore và build thành công, 0 lỗi và 0 cảnh báo trên .NET 10. Kiểm thử hồi quy toàn bộ gồm SMTP demo và báo cáo: 343/343 HTTP đạt. Máy phát triển chưa có Docker daemon nên chưa chạy Testcontainers tại chỗ. Kết quả chạy bộ nhớ không thay thế kết quả hạ tầng thật. Mục 9.4 sẽ cấu hình CI để chạy hai nhóm độc lập.
Cập nhật CI 24/12/2026: lần chạy 51595931431 đạt 23/23 nhóm kiểm tra Testcontainers, trong đó 207/207 HTTP qua PostgreSQL, Redis, Kafka thật. Ba job đều xanh. Hoàn/đổi, báo cáo, SMTP trên container còn cần mở rộng.

Kết quả cuối CI 51600729613: 26/26 Testcontainers, 254/254 HTTP PostgreSQL/Redis/Kafka thật (bao gồm hoàn/đổi, SMTP loopback 3 thư có retry, báo cáo/Excel và Redis gateway 429). 345/345 HTTP bộ nhớ; 34/34 ca trình duyệt Windows. Tất cả 3 job CI thành công, smoke toàn Compose 18 thành phần.
