/* V026: tách vai trò nhân viên bảo vệ khỏi USER và ADMIN. Chạy nhiều lần an toàn. */
USE NhaXeThongMinh;
GO
IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_tai_khoan_vai_tro')
    ALTER TABLE dbo.tai_khoan DROP CONSTRAINT CK_tai_khoan_vai_tro;
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_tai_khoan_vai_tro')
    ALTER TABLE dbo.tai_khoan ADD CONSTRAINT CK_tai_khoan_vai_tro CHECK (vai_tro IN ('ADMIN', 'USER', 'BAO_VE'));
GO
PRINT N'V026 vai trò BAO_VE: xong';
GO
