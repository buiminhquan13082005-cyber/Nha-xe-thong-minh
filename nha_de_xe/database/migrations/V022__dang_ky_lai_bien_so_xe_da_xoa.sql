/* =====================================================================
   V022: biển số của xe đã xoá mềm (V019) đăng ký lại được.
   - Trước đây UQ_xe_bien_so chặn trùng biển trên MỌI dòng, kể cả xe đã xoá: chủ xe lỡ tay xoá, hoặc bán xe cho người khác,
     thì không ai thêm lại được biển đó ("Biển số đã được đăng ký").
   - Đổi thành chỉ mục duy nhất CÓ LỌC: chỉ xe chưa xoá (da_xoa = 0) không được trùng biển. Xe đã xoá vẫn giữ nguyên dòng
     (lịch sử lượt gửi, gói đã mua vẫn tra được).
   Chạy lại nhiều lần vẫn an toàn. db-init.sh tự chạy sau nha-xe.sql (nha-xe.sql vẫn tạo UQ_xe_bien_so, migration này bỏ đi).
   ===================================================================== */
USE NhaXeThongMinh;
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO
IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = 'UQ_xe_bien_so' AND parent_object_id = OBJECT_ID('dbo.xe'))
    ALTER TABLE dbo.xe DROP CONSTRAINT UQ_xe_bien_so;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_xe_bien_so_chua_xoa' AND object_id = OBJECT_ID('dbo.xe'))
    CREATE UNIQUE INDEX UX_xe_bien_so_chua_xoa ON dbo.xe (bien_so) WHERE da_xoa = 0;
GO
PRINT N'V022 đăng ký lại biển số của xe đã xoá: xong';
GO
