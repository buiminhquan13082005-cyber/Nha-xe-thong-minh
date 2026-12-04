/* =====================================================================
   V024: Admin cấp mật khẩu tạm cho khách quên mật khẩu mà không nhận được email.
   - tai_khoan.phai_doi_mat_khau = 1: đang dùng mật khẩu tạm. Đăng nhập xong chỉ đổi mật khẩu được,
     đổi xong (hoặc đặt lại qua email) thì về 0.
   Chạy lại nhiều lần vẫn an toàn. db-init.sh tự chạy sau nha-xe.sql.
   ===================================================================== */
USE NhaXeThongMinh;
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO
IF COL_LENGTH('dbo.tai_khoan', 'phai_doi_mat_khau') IS NULL
    ALTER TABLE dbo.tai_khoan ADD phai_doi_mat_khau BIT NOT NULL
        CONSTRAINT DF_tai_khoan_phai_doi_mat_khau DEFAULT 0;
GO
PRINT N'V024 mật khẩu tạm: xong';
GO
