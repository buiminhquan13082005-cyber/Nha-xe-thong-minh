/* =====================================================================
   V018: mã khôi phục mật khẩu đổi sang 6 chữ số (dễ gõ từ email) nên phải chặn dò mã:
   - tai_khoan.so_lan_sai_ma_khoi_phuc: số lần nhập sai mã đang có. Sai 5 lần thì API huỷ mã,
     phải đợi 15 phút mới xin mã mới (tính từ lúc huỷ, ghi vào gui_ma_khoi_phuc_luc).
   - Huỷ mọi mã khôi phục đang chờ (mã cũ là chuỗi 64 ký tự, cách băm mới không khớp): ai đang dở thì bấm gửi mã lại.
   Không xoá tài khoản. Chạy lại nhiều lần vẫn an toàn. db-init.sh tự chạy sau nha-xe.sql.
   ===================================================================== */
USE NhaXeThongMinh;
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO
IF COL_LENGTH('dbo.tai_khoan', 'so_lan_sai_ma_khoi_phuc') IS NULL
BEGIN
    ALTER TABLE dbo.tai_khoan ADD so_lan_sai_ma_khoi_phuc INT NOT NULL
        CONSTRAINT DF_tai_khoan_so_lan_sai_ma_khoi_phuc DEFAULT 0;
    -- chỉ làm một lần, lúc thêm cột (batch sau mới thấy cột mới nên dùng SQL động)
    EXEC (N'UPDATE dbo.tai_khoan SET ma_khoi_phuc_hash = NULL, ma_khoi_phuc_het_han_luc = NULL WHERE ma_khoi_phuc_hash IS NOT NULL;');
END
GO
PRINT N'V018 đếm số lần nhập sai mã khôi phục: xong';
GO
