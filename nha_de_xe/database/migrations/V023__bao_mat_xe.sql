/* =====================================================================
   V023: lưu các lần khách báo mất xe / báo sai lượt gửi.
   - Trước đây báo mất chỉ gửi thông báo cho Admin, không lưu lại: bấm 20 lần thì Admin nhận 20 tin,
     và không có danh sách để biết vụ nào đã xử lý.
   - Mỗi lượt gửi chỉ có tối đa 1 báo cáo đang chờ (chỉ mục duy nhất có lọc). Admin xử lý xong thì báo lại được.
   Chạy lại nhiều lần vẫn an toàn.
   ===================================================================== */
USE NhaXeThongMinh;
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO
IF OBJECT_ID(N'dbo.bao_mat_xe', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.bao_mat_xe
    (
        id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_bao_mat_xe PRIMARY KEY,
        luot_gui_id INT NOT NULL CONSTRAINT FK_bao_mat_xe_luot_gui REFERENCES dbo.luot_gui(id),
        xe_id INT NOT NULL,
        bien_so VARCHAR(15) NOT NULL,
        tai_khoan_id INT NOT NULL CONSTRAINT FK_bao_mat_xe_tai_khoan REFERENCES dbo.tai_khoan(id),
        ly_do NVARCHAR(255) NOT NULL,
        trang_thai VARCHAR(10) NOT NULL CONSTRAINT DF_bao_mat_xe_trang_thai DEFAULT ('CHO_XU_LY'),
        tao_luc DATETIME2(0) NOT NULL,
        admin_xu_ly_id INT NULL,
        xu_ly_luc DATETIME2(0) NULL,
        ghi_chu_xu_ly NVARCHAR(255) NULL,
        CONSTRAINT CK_bao_mat_xe_trang_thai CHECK (trang_thai IN ('CHO_XU_LY', 'DA_XU_LY'))
    );
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_bao_mat_xe_luot_cho_xu_ly' AND object_id = OBJECT_ID('dbo.bao_mat_xe'))
    CREATE UNIQUE INDEX UX_bao_mat_xe_luot_cho_xu_ly ON dbo.bao_mat_xe (luot_gui_id) WHERE trang_thai = 'CHO_XU_LY';
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_bao_mat_xe_tai_khoan_tao_luc' AND object_id = OBJECT_ID('dbo.bao_mat_xe'))
    CREATE INDEX IX_bao_mat_xe_tai_khoan_tao_luc ON dbo.bao_mat_xe (tai_khoan_id, tao_luc);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_bao_mat_xe_trang_thai_tao_luc' AND object_id = OBJECT_ID('dbo.bao_mat_xe'))
    CREATE INDEX IX_bao_mat_xe_trang_thai_tao_luc ON dbo.bao_mat_xe (trang_thai, tao_luc DESC);
GO
PRINT N'V023 báo mất xe: xong';
GO
