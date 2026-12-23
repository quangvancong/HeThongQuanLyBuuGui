# Hệ thống quản lý bưu gửi

Hệ thống quản lý và tra cứu vận đơn bưu gửi xây dựng trên **ASP.NET Core 8**, **Entity Framework Core (Pomelo MySQL 8.4)**, giao tiếp nội bộ với microservice thông báo **`ThongBao.Api`**, xác thực **JWT (HS256)** và tích hợp sẵn **giao diện Web Dashboard** ngay tại cổng API chính.

## Kiến trúc solution

- **`DuLieuChung`**: Model dùng chung (`Shipment`, `ShipmentEvent`, `AppUser`, `ShipmentStatus`), quy tắc chuyển trạng thái (`ShipmentStatusRules`), bộ tính cước (`ShippingFeeCalculator`) và contract API (`SharedContracts`).
- **`QuanLyBuuGui.Api`**: API chính + giao diện web (`wwwroot/`):
  - Tra cứu vận đơn công khai, ước tính cước phí, danh mục trạng thái.
  - Đăng nhập JWT, đổi mật khẩu, phân quyền `Admin` / `Staff`.
  - CRUD bưu gửi, tìm kiếm/lọc/phân trang, cập nhật hành trình theo state machine, hủy bưu gửi, thống kê tổng quan.
  - Proxy an toàn sang `ThongBao.Api` để xem nhật ký thông báo trên dashboard mà không lộ `INTERNAL_API_KEY`.
  - Tự động chạy migration (tùy chọn `Database__AutoMigrate`) và khởi tạo tài khoản Admin ban đầu khi bảng `AppUsers` trống.
- **`ThongBao.Api`**: Microservice thông báo bảo vệ bằng header `X-Internal-Api-Key`:
  - Nhận sự kiện từ `QuanLyBuuGui.Api` (`POST /api/notifications/send`), lưu bền vững vào JSON volume (`/app/data/notifications.json`).
  - Hỗ trợ bắn webhook tùy chọn qua `Notifications__WebhookUrl`.
  - Cung cấp endpoint tra cứu lịch sử (`GET /api/notifications`) và thống kê (`GET /api/notifications/stats`).

## Chạy nhanh bằng Docker Compose

1. Tạo file `.env` từ `.env.example` và **thay toàn bộ mật khẩu/khóa bí mật** (đặc biệt `JWT_SIGNING_KEY` tối thiểu 32 ký tự, `INTERNAL_API_KEY`, `SEED_ADMIN_PASSWORD`):

```powershell
if (-not (Test-Path .env)) { Copy-Item .env.example .env }
notepad .env
```

2. Khởi chạy hệ thống:

```powershell
docker compose up --build -d
docker compose ps
```

3. Địa chỉ truy cập mặc định:
- Giao diện Web & API chính: `http://localhost:8080`
- Health checks API chính: `http://localhost:8080/health/live`, `http://localhost:8080/health/ready`
- Health checks Thông báo: `http://127.0.0.1:8081/health/live`, `http://127.0.0.1:8081/health/ready`
- MySQL (chỉ bind loopback): `127.0.0.1:3307`

## Danh sách API chính (`QuanLyBuuGui.Api`)

### Công khai (không cần đăng nhập)
| Method | Endpoint | Mô tả |
|---|---|---|
| `GET` | `/api/shipments/track/{trackingCode}` | Tra cứu vận đơn & lịch sử hành trình |
| `GET` | `/api/shipments/estimate-fee?weightKg=1.5&isExpress=true` | Ước tính cước phí |
| `GET` | `/api/shipments/statuses` | Danh mục trạng thái & luật chuyển tiếp |
| `POST` | `/api/auth/login` | Đăng nhập, trả về JWT `accessToken` |
| `GET` | `/health/live`, `/health/ready` | Kiểm tra sức khỏe dịch vụ |

### Cần đăng nhập (`Authorization: Bearer <token>`)
| Method | Endpoint | Vai trò | Mô tả |
|---|---|---|---|
| `GET` | `/api/auth/me` | Staff, Admin | Thông tin tài khoản hiện tại |
| `POST` | `/api/auth/change-password` | Staff, Admin | Đổi mật khẩu |
| `GET` | `/api/shipments` | Staff, Admin | Danh sách bưu gửi (search, status, isExpress, fromDate, toDate, page, pageSize) |
| `GET` | `/api/shipments/stats` | Staff, Admin | Thống kê tổng quan & doanh thu cước |
| `GET` | `/api/shipments/{trackingCode}` | Staff, Admin | Chi tiết bưu gửi & `allowedNextStatuses` |
| `POST` | `/api/shipments` | Staff, Admin | Tạo bưu gửi mới |
| `PUT` | `/api/shipments/{trackingCode}` | Staff, Admin | Cập nhật thông tin bưu gửi (khi chưa ở trạng thái kết thúc) |
| `POST` | `/api/shipments/{trackingCode}/events` | Staff, Admin | Thêm sự kiện & chuyển trạng thái hợp lệ |
| `POST` | `/api/shipments/{trackingCode}/cancel` | Staff, Admin | Hủy bưu gửi |
| `DELETE` | `/api/shipments/{trackingCode}` | Admin | Xóa vĩnh viễn bưu gửi |
| `GET` | `/api/notifications` | Staff, Admin | Xem lịch sử thông báo (proxy từ `ThongBao.Api`) |
| `GET` | `/api/users` | Admin | Danh sách người dùng |
| `POST` | `/api/users` | Admin | Tạo tài khoản nhân viên/quản trị |
| `PATCH` | `/api/users/{id}/status` | Admin | Khóa / mở khóa tài khoản |

## Chạy ở môi trường Development (không Docker cho API)

1. Khởi chạy MySQL (`docker compose up -d mysql`).
2. Cập nhật `Database:Password` trong `QuanLyBuuGui.Api/appsettings.Development.json` (hoặc dùng `dotnet user-secrets`).
3. Chạy `ThongBao.Api` và `QuanLyBuuGui.Api`:

```powershell
dotnet run --project ThongBao.Api
dotnet run --project QuanLyBuuGui.Api
```

Ở môi trường `Development`:
- Swagger bật tại `/swagger` cho cả hai API.
- Nếu bảng `AppUsers` trống và chưa đặt `SeedAdmin:Password`, tài khoản dev mặc định là `admin` / `Admin@123456` (có log cảnh báo; **không áp dụng** trong `Production`).

## Quản lý Migration EF Core

```powershell
dotnet ef migrations add <TenMigration> --project QuanLyBuuGui.Api
dotnet ef database update --project QuanLyBuuGui.Api
```

## Lưu ý bảo mật khi triển khai Production

- Đặt `QuanLyBuuGui.Api` sau reverse proxy có **HTTPS/TLS** (Nginx, Caddy, Cloudflare...).
- Không commit file `.env` lên Git; thay toàn bộ giá trị mặc định trong `.env.example`.
- `ThongBao.Api` và `mysql` được bind về `127.0.0.1` trong `compose.yaml` để không lộ ra ngoài Internet.
- Sao lưu định kỳ volume `buugui_mysql_data` và `buugui_notification_data`.
- `docker compose down` giữ nguyên dữ liệu; chỉ dùng `docker compose down -v` khi chủ động muốn xóa sạch dữ liệu.
