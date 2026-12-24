# Cinema Booking – PTPMHDV C#/.NET

Dự án quản lý rạp chiếu phim theo Master Plan. Backend chuyển từ Java sang ASP.NET Core .NET 10, giữ cấu trúc Model – DAL – BLL – Web API. Các chức năng phát triển lần lượt theo từng commit, không đánh dấu 100% khi chưa kiểm thử.

## Cấu trúc thư mục

- `docs/sprint-1/`: SRS, kiến trúc, ERD, sơ đồ tuần tự.
- `database/`: schema riêng cho 9 service.
- `RapChieuPhim/Model`, `DAL`, `BLL`: shared model, truy cập dữ liệu, nghiệp vụ.
- `RapChieuPhim/CinemaAPI`: host ASP.NET Core có thể triển khai riêng theo service name.
- `RapChieuPhim/RapChieuPhim`: frontend ASP.NET Core.
- `RapChieuPhim/Gateway`: YARP API Gateway.

## Chạy dev

```powershell
cd RapChieuPhim
dotnet restore
dotnet build RapChieuPhim.slnx
dotnet run --project RapChieuPhim/RapChieuPhim.csproj
```
Frontend mặc định http://localhost:5080.
Gateway riêng: http://localhost:5090.
Mỗi service dùng một role và database riêng trong Compose. Cần cài Docker Desktop và cấu hình .env trước khi thử hạ tầng. Không sử dụng dữ liệu hoặc thông tin đăng nhập thật trong demo.

Xem `docs/progress.md` để biết các mục đã thực hiện và hạn chế hiện tại.
