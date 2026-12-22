# Tài khoản và phân quyền nhân viên bảo vệ

## 1. Phạm vi

Vai trò `BAO_VE` là tài khoản nội bộ do `ADMIN` tạo. Người bảo vệ đăng nhập bằng số điện thoại và mật khẩu tạm, sau đó bắt buộc đổi mật khẩu ở lần đăng nhập đầu tiên. Tài khoản này không phải `USER`, không phải `ADMIN` và không được dùng các API quản lý hoặc nghiệp vụ dành riêng cho hai vai trò đó.

## 2. Luồng tạo tài khoản

1. Admin mở **Hệ thống → Tài khoản**.
2. Nhập họ tên, số điện thoại và email khôi phục trong khung **Tạo tài khoản nhân viên bảo vệ**.
3. Frontend gọi `POST /api/admin/tai-khoan/bao-ve`.
4. `AdminTaiKhoanController.TaoBaoVe` gọi `TaoTaiKhoanBaoVeUseCase.ThucHienAsync`.
5. Use case chuẩn hóa dữ liệu, kiểm tra trùng số điện thoại/email, tạo mật khẩu tạm ngẫu nhiên, băm BCrypt và tạo `TaiKhoan` có vai trò `BAO_VE`.
6. Repository lưu tài khoản; mật khẩu tạm chỉ trả về cho Admin một lần để chuyển cho nhân viên qua kênh an toàn.

Public registration `POST /api/auth/dang-ky` vẫn chỉ tạo `USER`; client không thể tự gửi vai trò để nâng quyền thành `BAO_VE` hoặc `ADMIN`.

## 3. Luồng đăng nhập và bắt buộc đổi mật khẩu

1. Nhân viên nhập số điện thoại và mật khẩu tại `/dang-nhap`.
2. `DangNhapUseCase` kiểm tra BCrypt và tạo JWT có claim `role=BAO_VE`.
3. Vì mật khẩu khởi tạo là mật khẩu tạm, JWT có thêm claim `pdmk=1` và kết quả đăng nhập có `phaiDoiMatKhau=true`.
4. Frontend điều hướng đến `/bao-ve`; guard route hiển thị `DoiMatKhauBatBuocPage` thay cho màn hình giám sát.
5. Backend chỉ cho phép nhóm endpoint xác thực/đổi mật khẩu và xem thông tin tài khoản trong thời gian này; các API nghiệp vụ khác bị trả `403 PHAI_DOI_MAT_KHAU`.
6. Sau khi đổi mật khẩu, phiên cũ bị đóng. Nhân viên đăng nhập lại và được đưa đến `/bao-ve`.

## 4. Quyền API

| Phạm vi | Vai trò được phép | Ghi chú |
|---|---|---|
| `POST /api/admin/tai-khoan/bao-ve` | `ADMIN` | Tạo tài khoản bảo vệ |
| `GET /api/bao-ve/bai/cau-hinh` | `ADMIN`, `BAO_VE` | Đọc danh sách khu/camera ở dạng DTO tối thiểu |
| `GET /api/bao-ve/bai/so-do` | `ADMIN`, `BAO_VE` | Đọc số xe theo khu và xe chưa định vị |
| API quản lý Admin (`/api/admin/...`) | `ADMIN` | Bảo vệ không có quyền quản trị |
| API khách (`/api/xe`, `/api/tim-xe`, `/api/ra-vao`, mua gói, nhóm gia đình...) | `USER` và endpoint có ghi `ADMIN,USER` | `BAO_VE` bị từ chối |
| `GET/PUT /api/tai-khoan/toi` | Mọi tài khoản đã đăng nhập | Nhân viên được xem và cập nhật thông tin cá nhân theo quy tắc chung |
| `/api/auth/mat-khau`, `/api/auth/dang-xuat` | Mọi tài khoản đã đăng nhập | Dùng cho đổi mật khẩu và đăng xuất |

Controller `BaoVeBaiXeController` chỉ có các action GET. DTO giám sát chỉ trả thông tin phục vụ trực bãi; không trả ID chủ xe, khoản nợ hay thông tin gói.

## 5. Điều hướng Frontend

- Sau đăng nhập, `duongMacDinh('BAO_VE')` điều hướng đến `/bao-ve`.
- `/bao-ve`, `/bao-ve/tai-khoan` và `/bao-ve/doi-mat-khau` chỉ cho role `BAO_VE`.
- `/admin/man-hinh-bao-ve` cho `ADMIN` và `BAO_VE`; các trang Admin còn lại chỉ cho `ADMIN`.
- Admin mở màn hình từ menu **Hành trình xe → Màn hình bảo vệ** hoặc nút tắt trên thanh đầu trang.
- Tại màn hình bảo vệ có nút **Tài khoản bảo vệ**; từ trang tài khoản có nút quay lại **Màn hình giám sát**. Trang đổi mật khẩu quay lại trang tài khoản.

Route guard ở React chỉ cải thiện trải nghiệm điều hướng; phân quyền thực sự được kiểm tra ở Backend bằng JWT `[Authorize(Roles = ...)]`.

## 6. Migration

`database/migrations/V026__vai_tro_bao_ve.sql` mở rộng CHECK constraint của `dbo.tai_khoan.vai_tro` để chấp nhận `ADMIN`, `USER`, `BAO_VE`. Migration có thể chạy lại an toàn. `database/nha-xe.sql` cũng được cập nhật cho database tạo mới.

Với database Docker đã tồn tại, giữ nguyên volume và chạy migration bằng:

```cmd
docker compose up -d sqlserver
docker compose run --rm db-init
docker compose up -d --build
```

Không đặt `RESET_DB=1` và không chạy `docker compose down -v` vì sẽ xóa dữ liệu hiện có.

## 7. Kiểm thử bổ sung

- Tạo tài khoản bảo vệ có role `BAO_VE`, mật khẩu BCrypt và cờ bắt buộc đổi mật khẩu.
- Từ chối tạo khi số điện thoại hoặc email bị trùng.
- Đăng nhập bằng mật khẩu tạm trả về `BAO_VE` + `PhaiDoiMatKhau=true`; sau khi đổi mật khẩu, đăng nhập mới không còn cờ này.
- Đăng ký công khai vẫn chỉ tạo `USER`.
- Admin có thể khóa/mở khóa tài khoản bảo vệ.
- Kiểm tra role trên controller tạo tài khoản, API màn hình bảo vệ; kiểm tra API bảo vệ chỉ có GET và các API User/Admin không cấp role `BAO_VE`.

## 8. Các giới hạn chưa thuộc phạm vi này

Vai trò và phân quyền tài khoản đã được tách. Việc này không tự tạo luồng video camera vật lý: cấu hình camera thật, RTSP gateway (WebRTC/HLS/MJPEG), xác thực stream và xử lý AI đồng thời nhiều camera vẫn là công việc riêng. Màn hình bảo vệ đang dùng nguồn hình đã cấu hình và API đọc số liệu/khu trong bãi.
