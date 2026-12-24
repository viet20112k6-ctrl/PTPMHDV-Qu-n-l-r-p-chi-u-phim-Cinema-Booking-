# Tên tệp C# tiếng Việt

Tên tệp nguồn được chuyển sang tiếng Việt không dấu. Các kiểu C#, namespace, route HTTP, cấu trúc JSON và nghiệp vụ giữ nguyên để tương thích với các dịch vụ. Tệp khởi động Program.cs được đổi thành KhoiDong.cs; kiểu Program do trình biên dịch tạo vẫn giữ nguyên.

| Tên cũ | Tên mới |
|---|---|
| `BLL/ServiceHealth.cs` | `BLL/KiemTraSucKhoeDichVu.cs` |
| `CinemaAPI/AuthEndpoints.cs` | `CinemaAPI/ApiXacThuc.cs` |
| `CinemaAPI/BookingEndpoints.cs` | `CinemaAPI/ApiDatVe.cs` |
| `CinemaAPI/BookingExpiryWorker.cs` | `CinemaAPI/TienTrinhHetHanGiuGhe.cs` |
| `CinemaAPI/CinemaEndpoints.cs` | `CinemaAPI/ApiRapChieu.cs` |
| `CinemaAPI/ExchangeEndpoints.cs` | `CinemaAPI/ApiDoiVe.cs` |
| `CinemaAPI/MovieEndpoints.cs` | `CinemaAPI/ApiPhim.cs` |
| `CinemaAPI/NotificationEndpoints.cs` | `CinemaAPI/ApiThongBao.cs` |
| `CinemaAPI/PaymentEndpoints.cs` | `CinemaAPI/ApiThanhToan.cs` |
| `CinemaAPI/Program.cs` | `CinemaAPI/KhoiDong.cs` |
| `CinemaAPI/RefundEndpoints.cs` | `CinemaAPI/ApiHoanVe.cs` |
| `CinemaAPI/ReportEndpoints.cs` | `CinemaAPI/ApiBaoCao.cs` |
| `CinemaAPI/ReportExport.cs` | `CinemaAPI/XuatBaoCao.cs` |
| `CinemaAPI/SagaWorkers.cs` | `CinemaAPI/TienTrinhSaga.cs` |
| `CinemaAPI/ShowtimeEndpoints.cs` | `CinemaAPI/ApiSuatChieu.cs` |
| `CinemaAPI/TicketEndpoints.cs` | `CinemaAPI/ApiVe.cs` |
| `CinemaAPI/UpstreamResilienceHandler.cs` | `CinemaAPI/XuLyLoiDichVuThuongNguon.cs` |
| `CinemaAPI/WeatherForecast.cs` | `CinemaAPI/DuBaoThoiTiet.cs` |
| `CinemaAPI/Controllers/WeatherForecastController.cs` | `CinemaAPI/Controllers/DieuKhienDuBaoThoiTiet.cs` |
| `DAL/AuthRepository.cs` | `DAL/KhoXacThuc.cs` |
| `DAL/BookingRepository.cs` | `DAL/KhoDatVe.cs` |
| `DAL/CinemaRepository.cs` | `DAL/KhoRapChieu.cs` |
| `DAL/MovieRepository.cs` | `DAL/KhoPhim.cs` |
| `DAL/NotificationRepository.cs` | `DAL/KhoThongBao.cs` |
| `DAL/PaymentRepository.cs` | `DAL/KhoThanhToan.cs` |
| `DAL/PostgresDatabase.cs` | `DAL/CoSoDuLieuPostgres.cs` |
| `DAL/ReportRepository.cs` | `DAL/KhoBaoCao.cs` |
| `DAL/SagaOutbox.cs` | `DAL/HopThuSuKienSaga.cs` |
| `DAL/SeatLocks.cs` | `DAL/KhoaGhe.cs` |
| `DAL/ShowtimeRepository.cs` | `DAL/KhoSuatChieu.cs` |
| `DAL/TicketRepository.cs` | `DAL/KhoVe.cs` |
| `Gateway/Program.cs` | `Gateway/KhoiDong.cs` |
| `Gateway/RedisGatewayLimiter.cs` | `Gateway/GioiHanTanSuatRedis.cs` |
| `Model/AuthModels.cs` | `Model/MoHinhXacThuc.cs` |
| `Model/BookingModels.cs` | `Model/MoHinhDatVe.cs` |
| `Model/CinemaModels.cs` | `Model/MoHinhRapChieu.cs` |
| `Model/ExchangeModels.cs` | `Model/MoHinhDoiVe.cs` |
| `Model/MovieModels.cs` | `Model/MoHinhPhim.cs` |
| `Model/NotificationModels.cs` | `Model/MoHinhThongBao.cs` |
| `Model/PaymentModels.cs` | `Model/MoHinhThanhToan.cs` |
| `Model/RefundModels.cs` | `Model/MoHinhHoanVe.cs` |
| `Model/ReportModels.cs` | `Model/MoHinhBaoCao.cs` |
| `Model/SagaModels.cs` | `Model/MoHinhSaga.cs` |
| `Model/ServiceContract.cs` | `Model/HopDongDichVu.cs` |
| `Model/ShowtimeModels.cs` | `Model/MoHinhSuatChieu.cs` |
| `Model/TicketModels.cs` | `Model/MoHinhVe.cs` |
| `RapChieuPhim/Program.cs` | `RapChieuPhim/KhoiDong.cs` |
| `Telemetry/TelemetrySetup.cs` | `Telemetry/CauHinhGiamSat.cs` |

Hai tệp thời tiết là mẫu Visual Studio chỉ có trên máy phát triển, không phải nghiệp vụ Cinema Booking.