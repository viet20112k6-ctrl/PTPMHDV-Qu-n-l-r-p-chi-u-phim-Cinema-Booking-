# Đối chiếu bài mẫu và áp dụng vào Cinema Booking

## Phân tích tài liệu tham khảo

Đọc mã nguồn và cấu trúc sáu kho nén do người học cung cấp, không chạy mã mẫu hoặc sử dụng cấu hình, dữ liệu, thông tin cá nhân của người khác.

| Bài mẫu | Kỹ thuật đáng chú ý | Áp dụng vào dự án Cinema Booking |
|---|---|---|
| BTL_cinema_API | Controller – Business – Repository – Model; CRUD phim; lọc tên/thể loại; metadata phân trang | Tách riêng IMovieBusiness/MovieBusiness ở BLL; thêm tìm kiếm phân trang, giữ API CRUD đã có |
| ADO.NET | SqlCommand, stored procedure tham số hóa, transaction | Giữ Dapper/Npgsql và transaction PostgreSQL hiện hữu; không đổi DB sang SQL Server |
| BanOto | Đăng ký DI theo interface, JWT, phân tách trách nhiệm | DI theo interface tại BLL và DAL; giữ JWT và phân quyền hiện hữu |
| Dapper V1/V2 | Dapper, exception middleware, versioning, rate limit, health check, Redis, logging | Các thành phần tương đương đã có trong dự án; dùng câu SQL tham số hóa cho tìm kiếm |
| EF CORE | DbContext, mô hình quan hệ, tìm kiếm và phân trang | Tham khảo cách phân trang, không đưa EF vào chỉ để thay Dapper đang hoạt động |
| Gateway2 | Gateway Ocelot, JWT, điều phối API | Giữ YARP của .NET 10, route movies/{**rest} đã hỗ trợ tìm kiếm |

## Luồng nghiệp vụ mới

Client / Swagger → Gateway (YARP) → MovieEndpoints → IMovieBusiness → IMovieRepository → PostgreSQL (Dapper) hoặc kho bộ nhớ thử nghiệm → MoviePage.

- GET /api/v1/movies/search?keyword=Hành%20trình&page=1&pageSize=10
- Có thể truyền genreId (UUID) để lọc theo thể loại. Giao diện danh mục phim có ô nhập tên, chọn thể loại, xóa bộ lọc và nút chuyển trang. Phần lịch chiếu tiếp tục hoạt động độc lập.
- Trả totalItems, page, pageSize, data; chỉ phim ACTIVE. Tìm tên không phân biệt hoa/thường, không coi ký tự % hoặc _ là wildcard.
- page mặc định 1, pageSize mặc định 10, giới hạn pageSize 100. Tham số không hợp lệ trả 400.
- PostgreSQL thực hiện đếm và truy vấn trang trong cùng snapshot; không tải toàn bộ bảng rồi mới phân trang.
- API GET /api/v1/movies cũ vẫn trả mảng để tương thích với giao diện, API ghi vẫn yêu cầu ADMIN.
- Mẫu Cinema dùng Controller MVC; dự án dùng Minimal API, tương đương ở tầng HTTP. Không sao chép nguyên lớp hoặc mẫu dữ liệu, không đổi cấu trúc chín dịch vụ.

## Kiểm thử

Chạy dotnet build RapChieuPhim/RapChieuPhim.slnx và pwsh -NoProfile -File tests/test-auth.ps1 -IncludeMovies. Các ca mới kiểm tra lọc tên/thể loại, metadata, trang rỗng, giá trị không hợp lệ và không trả phim RETIRED. Kết quả trên bản thử nghiệm: build 0 lỗi, 0 cảnh báo; 55/55 ca API riêng phim/xác thực; 352/352 ca HTTP hồi quy bộ nhớ; 7/7 kiểm tra tìm kiếm trên Chrome headless. Kiểm thử PostgreSQL thật sẽ do CI chạy trên cơ sở dữ liệu thử riêng.

## Gợi ý trình bày báo cáo

Mẫu Word hướng đến bốn chương: Tổng quan; Cơ sở lý thuyết; Phân tích và thiết kế; Triển khai, kiểm thử, đóng gói. Phần minh họa cần trình bày ba chức năng tiêu biểu từ giao diện đến API, BLL, DAL, cơ sở dữ liệu (xem phim và tra cứu, đặt ghế vé, thanh toán/soát vé), kèm bảng đầu vào/kỳ vọng/kết quả kiểm thử. Không dùng nội dung mẫu có tên sinh viên, lời cam đoan, số liệu hoặc ảnh của người khác. Phân biệt thanh toán và email mô phỏng với triển khai thực tế.
