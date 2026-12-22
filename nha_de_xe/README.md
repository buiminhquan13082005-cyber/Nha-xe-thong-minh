# Nhà xe thông minh tích hợp AI (bản viết lại theo đề cương v10)

Modular Monolith: một API ASP.NET Core trên .NET 10, chia 10 module, mỗi module có
`Contracts / Domain / Application / Infrastructure` và DbContext riêng. Thiết kế module: [`docs/kien-truc-module.md`](docs/kien-truc-module.md).

## Thư mục

| Thư mục | Nội dung |
|---|---|
| `backend/` | `NhaXe.slnx`, `src/SharedKernel` (IClock, LoiNghiepVu, sự kiện), `src/Api` (Program.cs chỉ lắp ráp, middleware lỗi, phát sự kiện), `src/Modules/` (thêm dần), `tests/NhaXe.Tests` |
| `frontend/` | React + TypeScript (Vite). `src/app` (route, khung, composition root), `src/shared` (gọi API, giao diện chung), `src/modules/` (thêm dần) |
| `database/` | `nha-xe.sql` (tạo mới: cấu hình, gói giá, sơ đồ bãi; **không có tài khoản**) + `migrations/V002..V025` (chạy lại nhiều lần vẫn an toàn; V017: 17 khu ô tô A–Q theo sơ đồ, sức chứa 0 để Admin nhập; V018: sơ đồ từng ô ô tô; V019: chia sẻ / xoá mềm xe; V020: dữ liệu huấn luyện biển số; V021: đếm nhập sai mã khôi phục; V022: cho đăng ký lại biển số của xe đã xoá; V023: lưu báo mất xe để Admin theo dõi; V024: mật khẩu tạm do Admin cấp; V025: đơn thanh toán qua cổng giả lập QR) |
| `docker/` | Dockerfile API, Dockerfile web, `nginx.conf`, `db-init.sh` |
| `models/` | File ONNX của Model A, PaddleOCR, PKLot (chép vào khi làm module AI) |
| `docs/` | Kiến trúc module, hình luồng từng module và ghi chú chức năng bổ sung (`Cap-nhat-chuc-nang-theo-danh-sach.md`) |

## Chạy bằng Docker (cách khuyên dùng)

```powershell
copy .env.example .env      # rồi đổi SA_PASSWORD, JWT_KEY và điền ADMIN_SDT, ADMIN_EMAIL, ADMIN_MAT_KHAU
docker compose up -d --build
```

- Giao diện: http://localhost:8080 . Trang "Khung dự án" hiện `API: OK (máy ...)` là đã thông.
- Swagger: http://localhost:8080/swagger
- SQL Server (SSMS): `localhost,14330`, user `sa`, mật khẩu trong `.env`
- API chạy 2 bản; gọi `/api/health` vài lần sẽ thấy `instance` đổi qua lại (NGINX chia tải).
- Tài khoản: không còn tài khoản demo. Người dùng tự **Tạo tài khoản** trên web (lưu vào bảng `tai_khoan`, mật khẩu bcrypt), đăng ký xong tự đăng nhập.
  Admin đầu tiên: API tạo lúc khởi động nếu CSDL chưa có ADMIN, theo `ADMIN_*` trong `.env` (xem log `api` nếu không đăng nhập được).
- **Nhân viên bảo vệ**: Admin mở **Hệ thống → Tài khoản** để tạo tài khoản `BAO_VE`; hệ thống sinh mật khẩu tạm một lần và bắt buộc nhân viên đổi mật khẩu sau lần đăng nhập đầu. Sau khi đăng nhập, tài khoản bảo vệ được đưa thẳng tới `/bao-ve`; tài khoản này chỉ xem màn hình giám sát/khu-camera và không có quyền Admin hoặc chức năng của USER. Hướng dẫn quyền/API/migration: [`docs/TAI-KHOAN-VA-PHAN-QUYEN-BAO-VE.md`](docs/TAI-KHOAN-VA-PHAN-QUYEN-BAO-VE.md).
- Quên mật khẩu: API gửi **mã 6 số** tới email lúc đăng ký (không xác minh email). Mặc định thư vào **Mailpit**, hộp thư giả
  xem ở http://localhost:8025 (không gửi ra ngoài). Gửi thật (VPS): điền `SMTP_*` trong `.env` theo hướng dẫn trong `.env.example`.
  Mã hiệu lực 15 phút; nhập sai 5 lần thì mã bị huỷ, 15 phút sau mới xin mã mới (chống dò mã).
- Thanh toán (web): mua gói / phí quá hạn tạo **đơn chờ 10 phút + mã QR**; bấm "Giả lập: tôi đã quét" thì cổng thanh toán giả
  (`/api/cong-thanh-toan-gia`, cùng API) ký HMAC rồi gọi callback `/api/thanh-toan/callback`, đúng thì mới kích hoạt gói.
  Khoá HMAC: `THANH_TOAN_KHOA` trong `.env` (trống thì tự sinh). App điện thoại tạm vẫn thanh toán ngay kiểu cũ.
- **VPS 2 GB RAM**: thêm `COMPOSE_FILE=docker-compose.yml:docker-compose.vps.yml` vào `.env` của VPS
  (`docker-compose.vps.yml`: 1 bản API, SQL Server tối đa 800 MB RAM, tắt Swagger).
- Xoá sạch CSDL, tạo lại từ đầu: đặt `RESET_DB=1` trong `.env` rồi `docker compose up db-init`, xong đặt lại `0` (mất mọi tài khoản đã đăng ký).

## Chạy khi code (không Docker cho API / web)

```powershell
docker compose up -d sqlserver db-init            # chỉ CSDL
cd backend;  dotnet test;  dotnet run --project src/Api --urls http://localhost:5080
cd frontend; npm install;  npm run dev            # http://localhost:5173, /api chuyển tới 5080
```

`backend/src/Api/appsettings.Development.json` có chuỗi kết nối tới `localhost,1433`; nếu dùng SQL Server trong Docker thì đổi thành
`localhost,14330` và mật khẩu trong `.env`.
Chạy API không qua Docker thì đặt biến môi trường cho admin đầu tiên trước khi `dotnet run` (PowerShell):
`$env:AdminDauTien__Sdt="09xxxxxxxx"; $env:AdminDauTien__Email="admin@..."; $env:AdminDauTien__MatKhau="..."`.

## Chức năng cập nhật theo rà soát 02/12/2026

Các phần B1, B2, B3 (ngừng/mở bán gói), B4, B5 và B6 đã được bổ sung một phần hoặc đầy đủ theo bảng ưu tiên.
Phần cấu hình phí quá hạn/ngày của B3 được để chờ quyết định của nhóm về cách áp dụng mức phí mới. B1 hiện chặn tắt chia sẻ khi có bất kỳ lượt gửi mở nào do dữ liệu chưa lưu người gửi xe. Chi tiết API, migration và các giới hạn xác minh xem tại [`docs/Cap-nhat-chuc-nang-theo-danh-sach.md`](docs/Cap-nhat-chuc-nang-theo-danh-sach.md).

## Quy trình làm một module

1. Chốt bảng API (đường dẫn, dữ liệu vào / ra).
2. Frontend chạy bằng dữ liệu giả theo bảng đó, duyệt giao diện.
3. Backend: Domain → Application → Infrastructure → Controller, kèm test.
4. Nối frontend với API thật.

Luật phụ thuộc giữa module được kiểm tự động bằng `tests/NhaXe.Tests/Chung/LuatKienTrucTests.cs`.
