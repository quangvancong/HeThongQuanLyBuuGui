# Hệ thống quản lý bưu gửi

## Hiện trạng

Repository hiện có hai ASP.NET Core 8 API (`QuanLyBuuGui.Api` và `ThongBao.Api`), thư viện dùng chung và MySQL. Các API vẫn là scaffold mẫu; chưa có model, migration hay luồng nghiệp vụ bưu gửi. Cấu hình triển khai bên dưới giúp chạy các dịch vụ hiện có, không thay thế phần nghiệp vụ còn thiếu.

## Yêu cầu

- Docker Engine và Docker Compose plugin.
- Nếu chưa có `.env`, tạo từ `.env.example`; kiểm tra và thay các giá trị mật khẩu trước khi triển khai.

Không đưa `.env` thật lên Git. MySQL chỉ bind vào loopback máy chủ; API được mở trên các cổng cấu hình trong `.env`.
Các API hiện chưa có xác thực và vẫn chứa endpoint mẫu, vì vậy không nên công khai trực tiếp ra Internet hoặc dùng để xử lý dữ liệu thật.

## Chạy bằng Docker Compose

Từ thư mục gốc repository:

```powershell
if (-not (Test-Path .env)) { Copy-Item .env.example .env }
# Kiểm tra .env và thay mật khẩu mẫu trước khi chạy
docker compose up --build -d
docker compose ps
```

Mặc định:

- API quản lý bưu gửi: `http://localhost:8080`
- API thông báo: `http://localhost:8081`
- MySQL: chỉ truy cập từ máy chủ tại `127.0.0.1:3307`

Kiểm tra API chính và kết nối cơ sở dữ liệu:

```powershell
Invoke-RestMethod http://localhost:8080/health/live
Invoke-RestMethod http://localhost:8080/health/ready
```

`/health/ready` trả về HTTP 503 nếu API không kết nối được MySQL. Swagger chỉ bật trong môi trường Development. Có thể xem log bằng `docker compose logs -f api notification-api mysql`.

## Cấu hình và lưu ý triển khai

- `Database__*` được lấy từ `.env` qua Compose; ứng dụng không chứa mật khẩu mặc định.
- Dữ liệu MySQL được giữ trong volume `buugui_mysql_data`. Sao lưu volume/cơ sở dữ liệu trước khi nâng cấp hoặc xóa môi trường.
- Hiện chưa có migration hay schema nghiệp vụ; cần bổ sung và áp dụng migration trước khi dùng cho dữ liệu bưu gửi thực tế.
- Compose mở API bằng HTTP. Khi triển khai ra Internet, đặt sau reverse proxy có TLS, giới hạn truy cập theo hạ tầng của bạn và quản lý `.env`/mật khẩu bằng secret store.
- `docker compose down` giữ dữ liệu. Chỉ dùng `docker compose down -v` khi chủ động muốn xóa toàn bộ dữ liệu MySQL.
