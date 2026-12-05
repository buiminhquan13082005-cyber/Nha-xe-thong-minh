/* =====================================================================
   V025: đơn thanh toán qua cổng (giả lập QR, giao thức như PaymentGateway của dự án Cinema).
   - Khách bấm Thanh toán: tạo đơn CHO (hạn 10 phút) + hoá đơn ở cổng (mã QR).
   - Cổng gọi callback có chữ ký HMAC: đơn THANH_CONG, gói được kích hoạt (sp_mua_goi) hoặc ghi đã trả phí quá hạn.
   - Bảng thanh_toan cũ không đổi: sp_mua_goi / sp_thanh_toan_phi_qua_han vẫn ghi tiền vào đó như trước.
   Chạy lại nhiều lần vẫn an toàn.
   ===================================================================== */
USE NhaXeThongMinh;
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO
IF OBJECT_ID(N'dbo.don_thanh_toan', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.don_thanh_toan
    (
        id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_don_thanh_toan PRIMARY KEY,
        ma_don VARCHAR(20) NOT NULL CONSTRAINT UQ_don_thanh_toan_ma_don UNIQUE,
        tai_khoan_id INT NOT NULL CONSTRAINT FK_dtt_tai_khoan REFERENCES dbo.tai_khoan(id),
        loai VARCHAR(12) NOT NULL,
        xe_id INT NOT NULL CONSTRAINT FK_dtt_xe REFERENCES dbo.xe(id),
        goi_cho_id INT NULL CONSTRAINT FK_dtt_goi_cho REFERENCES dbo.goi_cho(id),
        luot_gui_id INT NULL CONSTRAINT FK_dtt_luot_gui REFERENCES dbo.luot_gui(id),
        so_tien DECIMAL(12,0) NOT NULL,
        noi_dung NVARCHAR(200) NOT NULL,
        trang_thai VARCHAR(12) NOT NULL CONSTRAINT DF_dtt_trang_thai DEFAULT ('CHO'),
        tao_luc DATETIME2(0) NOT NULL,
        het_han_luc DATETIME2(0) NOT NULL,
        ma_hoa_don VARCHAR(40) NULL,
        noi_dung_qr VARCHAR(200) NULL,
        ma_giao_dich VARCHAR(40) NULL,
        xong_luc DATETIME2(0) NULL,
        ly_do NVARCHAR(255) NULL,
        dang_ky_cho_id INT NULL,
        CONSTRAINT CK_dtt_loai CHECK (loai IN ('MUA_GOI', 'PHI_QUA_HAN')),
        CONSTRAINT CK_dtt_trang_thai CHECK (trang_thai IN ('CHO', 'DANG_XU_LY', 'THANH_CONG', 'THAT_BAI', 'HUY')),
        CONSTRAINT CK_dtt_so_tien CHECK (so_tien >= 0),
        CONSTRAINT CK_dtt_doi_tuong CHECK ((loai = 'MUA_GOI' AND goi_cho_id IS NOT NULL)
                                        OR (loai = 'PHI_QUA_HAN' AND luot_gui_id IS NOT NULL))
    );
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_dtt_tai_khoan_tao_luc' AND object_id = OBJECT_ID('dbo.don_thanh_toan'))
    CREATE INDEX IX_dtt_tai_khoan_tao_luc ON dbo.don_thanh_toan (tai_khoan_id, tao_luc DESC);
GO
PRINT N'V025 đơn thanh toán qua cổng: xong';
GO
