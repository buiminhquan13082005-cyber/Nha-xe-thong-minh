/* =====================================================================
   V027: Đồng bộ trạng thái kết nối và lỗi kết nối của camera (IP / RTSP / NVR)
   - camera.trang_thai_ket_noi: CHUA_KIEM_TRA, TRUC_TUYEN, LOI_KET_NOI, MAT_KET_NOI, TAM_TAT
   - camera.loi_ket_noi: thông điệp lỗi gần nhất khi không đọc được luồng
   - camera.ket_noi_cuoi_luc: thời điểm nhận khung hình thành công gần nhất
   - camera.kiem_tra_cuoi_luc: thời điểm kiểm tra / quét gần nhất
   - camera.so_loi_lien_tiep: số lần lỗi liên tiếp để phân biệt lỗi tạm thời và mất kết nối
   Chạy lại nhiều lần an toàn. db-init.sh tự chạy sau nha-xe.sql.
   ===================================================================== */
USE NhaXeThongMinh;
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH('dbo.camera', 'trang_thai_ket_noi') IS NULL
    ALTER TABLE dbo.camera ADD trang_thai_ket_noi VARCHAR(20) NOT NULL
        CONSTRAINT DF_camera_trang_thai_ket_noi DEFAULT 'CHUA_KIEM_TRA';
IF COL_LENGTH('dbo.camera', 'loi_ket_noi') IS NULL
    ALTER TABLE dbo.camera ADD loi_ket_noi NVARCHAR(300) NULL;
IF COL_LENGTH('dbo.camera', 'ket_noi_cuoi_luc') IS NULL
    ALTER TABLE dbo.camera ADD ket_noi_cuoi_luc DATETIME2(0) NULL;
IF COL_LENGTH('dbo.camera', 'kiem_tra_cuoi_luc') IS NULL
    ALTER TABLE dbo.camera ADD kiem_tra_cuoi_luc DATETIME2(0) NULL;
IF COL_LENGTH('dbo.camera', 'so_loi_lien_tiep') IS NULL
    ALTER TABLE dbo.camera ADD so_loi_lien_tiep INT NOT NULL
        CONSTRAINT DF_camera_so_loi_lien_tiep DEFAULT 0;
GO

IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_camera_trang_thai_ket_noi')
    ALTER TABLE dbo.camera DROP CONSTRAINT CK_camera_trang_thai_ket_noi;
ALTER TABLE dbo.camera ADD CONSTRAINT CK_camera_trang_thai_ket_noi
    CHECK (trang_thai_ket_noi IN ('CHUA_KIEM_TRA', 'TRUC_TUYEN', 'LOI_KET_NOI', 'MAT_KET_NOI', 'TAM_TAT'));
GO

UPDATE dbo.camera
SET trang_thai_ket_noi = 'TAM_TAT'
WHERE dang_bat = 0 AND trang_thai_ket_noi = 'CHUA_KIEM_TRA';
GO

PRINT N'V027 trang_thai_ket_noi camera: xong';
GO
