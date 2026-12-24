# Cinema Booking – PTPMHDV C#/.NET

Dự án quản lý rạp chiếu phim theo kế hoạch thực hiện từng giai đoạn (Master Plan). Phần máy chủ chuyển từ Java sang ASP.NET Core .NET 10, giữ cấu trúc Model – DAL – BLL – Web API. Các chức năng phát triển lần lượt theo từng commit, không đánh dấu 100% khi chưa kiểm thử.

## Cấu trúc thư mục

- `docs/sprint-1/`: đặc tả yêu cầu, kiến trúc, sơ đồ cơ sở dữ liệu, sơ đồ tuần tự.
- `database/`: 9 tệp cấu trúc cơ sở dữ liệu tiếng Việt không dấu; [từ điển dữ liệu và liên kết](docs/tu-dien-du-lieu.md).
- `RapChieuPhim/Model`, `DAL`, `BLL`: mô hình dữ liệu dùng chung, truy cập dữ liệu, nghiệp vụ.
- `RapChieuPhim/CinemaAPI`: máy chủ ASP.NET Core triển khai riêng theo tên dịch vụ.
- `RapChieuPhim/RapChieuPhim`: giao diện ASP.NET Core.
- `RapChieuPhim/Gateway`: cổng API YARP.

## Chạy thử trên máy phát triển

```powershell
cd RapChieuPhim
dotnet restore
dotnet build RapChieuPhim.slnx
dotnet run --project RapChieuPhim/RapChieuPhim.csproj
```
Frontend tĩnh mặc định http://localhost:5080; để thao tác nghiệp vụ qua API cần chạy Gateway và các dịch vụ, dùng http://localhost:5090.
Cổng API riêng: http://localhost:5090.
Mỗi dịch vụ dùng một vai trò và cơ sở dữ liệu riêng trong Docker Compose. Cần cài Docker Desktop và cấu hình .env trước khi thử hạ tầng. Không sử dụng dữ liệu hoặc thông tin đăng nhập thật trong demo.

Xem [kế hoạch và tiến độ 33 mục bằng tiếng Việt](docs/progress.md) để biết công việc đã thực hiện, mục đang dở và bước kế tiếp.

[Hướng dẫn cài đặt, vận hành và sử dụng theo vai trò](docs/huong-dan-cai-dat-su-dung.md) · [Kiểm thử tích hợp](docs/sprint-4/kiem-thu-tich-hop.md) · [CI và tài liệu API](docs/sprint-4/9.4-CI-Docker-API.md).

**Demo không cần Docker:** từ thư mục gốc sau khi build, chạy pwsh -NoProfile -File scripts/run-demo-local.ps1 -DemoOnly, mở http://127.0.0.1:5090. Dữ liệu bộ nhớ và thanh toán mô phỏng; không gửi email thật. Xem [nghiệm thu trình duyệt](docs/sprint-4/10.2-Nghiem-thu-ban-giao.md).
