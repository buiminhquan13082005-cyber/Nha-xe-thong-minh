# Cập nhật chức năng theo danh sách rà soát ngày 02/12/2026

Tài liệu này ghi lại phạm vi được bổ sung dựa trên `Danh-sach-viec-can-lam-tiep.docx` và bảng chênh lệch chức năng trong ảnh người dùng cung cấp.

## Đã bổ sung

| Mã | Chức năng | Phần đã cập nhật |
|---|---|---|
| B1 / UC-U13 | Bật/tắt chia sẻ xe sau khi thêm | API `PUT /api/xe/{xeId}/chia-se`; công tắc trên thẻ xe Web và Mobile; chỉ chủ xe thao tác. |
| B2 / UC-U03 | Người dùng tự xoá xe | API `DELETE /api/xe/{xeId}`; xoá mềm bằng `da_xoa`, `xoa_luc`; Web/Mobile có nút xác nhận; chặn khi xe trong bãi hoặc còn gói ở trạng thái `CON_HAN` với hạn tương lai; giữ lịch sử lượt gửi. |
| B3 / UC-A05 | Admin ngừng/mở bán gói | API `PUT /api/admin/goi-cho/{goiId}/dang-ban`; công tắc Đang bán trên trang Gói & giá; gói khách đã mua vẫn dùng bình thường. |
| B4 / UC-A02 | Admin sửa tài khoản | API `PUT /api/admin/tai-khoan/{id}`; sửa họ tên/SĐT/email; chuẩn hoá và kiểm tra trùng; có giao diện Sửa trên Web. |
| B5 / UC-U11 | Người dùng chủ động báo mất xe/báo sai | API `POST /api/ra-vao/luot/{id}/bao-mat`; Web/Mobile thêm thao tác trong lịch sử; chỉ nhận lượt thuộc 30 lượt gần nhất của xe mà người dùng được quyền dùng; gửi cảnh báo `NGHI_MAT` tới Admin kèm điều hướng đến lượt gửi/ảnh đối chứng. |
| B6 / UC-A08 | Lưu biển số Admin sửa làm dữ liệu huấn luyện | API lưu mẫu multipart và API xuất ZIP; lưu ảnh, biển AI đọc, độ tin cậy, biển đúng, Admin, lượt gửi, cổng, thời gian; trang Camera cổng có nút Xuất dữ liệu AI. |

## Migration

- `V019__chia_se_va_xoa_mem_xe.sql`: thêm `xe.da_xoa` và `xe.xoa_luc`.
- `V020__du_lieu_huan_luyen_bien_so.sql`: tạo bảng `du_lieu_huan_luyen_bien_so`.

Các migration được đặt trong `database/migrations` để luồng `db-init` hiện có áp dụng cùng các migration trước.

## Điểm cần nhóm chốt trước khi làm tiếp

1. **B1 – điều kiện tắt chia sẻ:** dữ liệu hiện tại không lưu người gửi xe của lượt đang mở. Vì vậy phiên bản này dùng điều kiện an toàn hơn: không cho tắt chia sẻ khi xe có bất kỳ lượt gửi mở nào. Muốn đúng chính xác quy tắc “chặn chỉ khi người khác đang gửi xe”, cần bổ sung người thực hiện gửi xe vào dữ liệu lượt gửi và cập nhật luồng cổng.
2. **B3 – phí quá hạn/ngày:** chưa thêm API/UI thay đổi `gia_qua_han_ngay`, vì tài liệu rà soát yêu cầu cả nhóm quyết định mức phí mới áp dụng cho phần phát sinh sau thời điểm đổi hay toàn bộ khoản chưa trả. Thay đổi khi chưa thống nhất có thể làm thay đổi số nợ đang hiển thị.
3. **B6 – dữ liệu ảnh:** mẫu chỉ được lưu khi có ảnh JPEG/PNG hợp lệ, biển AI đọc khác biển Admin xác nhận và thao tác cổng trả về một `luotGuiId` hợp lệ.

## Test

Đã thêm test unit cho quy tắc chia sẻ/xoá mềm, bật/tắt bán gói, sửa tài khoản và kiểm tra trùng, báo mất xe, lưu mẫu huấn luyện biển số. Theo danh sách rà soát, cần chạy lại toàn bộ test backend (421 test hiện có cộng các test mới) trên môi trường có .NET SDK và SQL Server/Docker thích hợp.

**Giới hạn xác minh trong phiên chỉnh sửa:** môi trường chỉnh sửa không có .NET SDK và Docker; việc tải npm packages cũng bị lỗi kết nối DNS tới registry. Vì vậy không tuyên bố build hoặc test đã chạy thành công. Cần chạy xác minh ở máy phát triển trước khi merge/triển khai.
