/* =====================================================================
   V018: SƠ ĐỒ TỪNG Ô khu ô tô (29/11)
   - Bỏ trạng thái "không rõ" (KHONG_RO): trang_thai_o chỉ còn TRONG / CO_XE. Dòng KHONG_RO cũ đổi thành TRONG.
   - trang_thai_o.nguon thêm 'USER': người dùng bấm "Tôi đã đỗ ở ô X" trên app.
   - o_do.hang, o_do.cot: vị trí ô trên sơ đồ từng ô (hàng 1 ở trên, cột 1 sát lối vào). Hai ô cùng khu không trùng vị trí.
     Ô đã có mà chưa có vị trí: xếp tạm 10 ô một hàng theo mã ô (MỘT lần, cờ 'v018_da_xep_o' trong cau_hinh);
     Admin sửa lại ở trang Quản lý bãi. Cột toa_do_so_do cũ giữ nguyên, không dùng nữa.
   - giu_o (module TimXe): giữ MỘT ô cho ô tô vừa được camera hướng vào ghi vào khu, mặc định 5 phút (cùng tham số
     phut_giu_cho_khu). Ô đang giữ hiện "Đang đỗ" (nhấp nháy). Trạng thái:
       DANG_GIU · DA_DO (đỗ đúng ô) · DO_O_KHAC (đỗ ô khác, o_thuc_te_id là ô thật) · HET_HAN · HUY (ra khỏi khu / ra cổng).
     Mỗi ô và mỗi lượt gửi chỉ có tối đa một dòng DANG_GIU (chỉ mục lọc).
   Chạy lại nhiều lần vẫn an toàn. db-init.sh tự chạy sau nha-xe.sql.
   ===================================================================== */
USE NhaXeThongMinh;
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
GO

/* 1. Bỏ KHONG_RO */
UPDATE dbo.trang_thai_o SET trang_thai = 'TRONG' WHERE trang_thai NOT IN ('TRONG', 'CO_XE');
GO
IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_tto_trang_thai' AND definition LIKE '%KHONG_RO%')
    ALTER TABLE dbo.trang_thai_o DROP CONSTRAINT CK_tto_trang_thai;
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_tto_trang_thai')
    ALTER TABLE dbo.trang_thai_o ADD CONSTRAINT CK_tto_trang_thai CHECK (trang_thai IN ('TRONG', 'CO_XE'));
GO

/* 2. Nguồn USER */
IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_tto_nguon' AND definition NOT LIKE '%USER%')
    ALTER TABLE dbo.trang_thai_o DROP CONSTRAINT CK_tto_nguon;
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_tto_nguon')
    ALTER TABLE dbo.trang_thai_o ADD CONSTRAINT CK_tto_nguon CHECK (nguon IN ('ADMIN', 'AI', 'USER'));
GO

/* 3. Vị trí ô trên sơ đồ */
IF COL_LENGTH('dbo.o_do', 'hang') IS NULL
    ALTER TABLE dbo.o_do ADD hang INT NULL;
IF COL_LENGTH('dbo.o_do', 'cot') IS NULL
    ALTER TABLE dbo.o_do ADD cot INT NULL;
GO
-- Cột vừa thêm thì ràng buộc phải ở batch sau
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_o_do_hang_cot')
    ALTER TABLE dbo.o_do ADD CONSTRAINT CK_o_do_hang_cot CHECK (
        (hang IS NULL AND cot IS NULL) OR (hang BETWEEN 1 AND 50 AND cot BETWEEN 1 AND 100));
GO
IF NOT EXISTS (SELECT 1 FROM dbo.cau_hinh WHERE khoa = 'v018_da_xep_o')
BEGIN
    ;WITH x AS (
        SELECT id, ROW_NUMBER() OVER (PARTITION BY khu_vuc_id ORDER BY ma_o) - 1 AS n
        FROM dbo.o_do WHERE hang IS NULL AND cot IS NULL
    )
    UPDATE o SET hang = x.n / 10 + 1, cot = x.n % 10 + 1
    FROM dbo.o_do o JOIN x ON x.id = o.id
    WHERE x.n < 500;  -- tối đa 50 hàng x 10 ô; khu nhiều hơn thì Admin tự đặt
    INSERT dbo.cau_hinh (khoa, gia_tri, mo_ta)
    VALUES ('v018_da_xep_o', '1', N'V018 đã xếp tạm vị trí các ô cũ (chạy lại không xếp đè vị trí Admin đã sửa)');
END
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_o_do_khu_hang_cot' AND object_id = OBJECT_ID('dbo.o_do'))
    CREATE UNIQUE INDEX UX_o_do_khu_hang_cot ON dbo.o_do (khu_vuc_id, hang, cot) WHERE hang IS NOT NULL;
GO

/* 4. Giữ từng ô (module TimXe) */
IF OBJECT_ID('dbo.giu_o') IS NULL
BEGIN
    CREATE TABLE dbo.giu_o (
        id               INT IDENTITY(1,1) NOT NULL,
        o_do_id          INT            NOT NULL,   -- ô được giữ (gợi ý)
        khu_vuc_id       INT            NOT NULL,
        luot_gui_id      INT            NOT NULL,
        bat_dau_luc      DATETIME2(0)   NOT NULL,
        het_han_luc      DATETIME2(0)   NOT NULL,
        trang_thai       VARCHAR(10)    NOT NULL CONSTRAINT DF_giu_o_trang_thai DEFAULT 'DANG_GIU',
        o_thuc_te_id     INT            NULL,       -- ô xe thật sự đỗ (DA_DO / DO_O_KHAC)
        ket_thuc_luc     DATETIME2(0)   NULL,
        CONSTRAINT PK_giu_o PRIMARY KEY (id),
        CONSTRAINT CK_giu_o_trang_thai CHECK (trang_thai IN ('DANG_GIU', 'DA_DO', 'DO_O_KHAC', 'HET_HAN', 'HUY')),
        CONSTRAINT CK_giu_o_han CHECK (het_han_luc > bat_dau_luc),
        CONSTRAINT FK_giu_o_o_do FOREIGN KEY (o_do_id, khu_vuc_id) REFERENCES dbo.o_do (id, khu_vuc_id),
        CONSTRAINT FK_giu_o_o_thuc_te FOREIGN KEY (o_thuc_te_id) REFERENCES dbo.o_do (id),
        CONSTRAINT FK_giu_o_luot_gui FOREIGN KEY (luot_gui_id) REFERENCES dbo.luot_gui (id)
    );
    -- một ô chỉ giữ cho một xe, một lượt gửi chỉ giữ một ô cùng lúc
    CREATE UNIQUE INDEX UX_giu_o_o_dang_giu ON dbo.giu_o (o_do_id) WHERE trang_thai = 'DANG_GIU';
    CREATE UNIQUE INDEX UX_giu_o_luot_dang_giu ON dbo.giu_o (luot_gui_id) WHERE trang_thai = 'DANG_GIU';
    CREATE INDEX IX_giu_o_khu_trang_thai ON dbo.giu_o (khu_vuc_id, trang_thai) INCLUDE (o_do_id, luot_gui_id, het_han_luc);
    CREATE INDEX IX_giu_o_luot ON dbo.giu_o (luot_gui_id, bat_dau_luc DESC);
END
GO

PRINT N'V018 sơ đồ từng ô ô tô (bỏ KHONG_RO, o_do.hang/cot, giu_o): xong';
GO
