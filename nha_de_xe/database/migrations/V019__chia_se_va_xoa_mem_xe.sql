/* V019: cho phép chủ xe thay đổi chia sẻ sau khi đăng ký và xoá mềm xe; giữ lịch sử lượt gửi. */
USE NhaXeThongMinh;
GO
IF COL_LENGTH('dbo.xe', 'da_xoa') IS NULL
    ALTER TABLE dbo.xe ADD da_xoa BIT NOT NULL CONSTRAINT DF_xe_da_xoa DEFAULT 0;
IF COL_LENGTH('dbo.xe', 'xoa_luc') IS NULL
    ALTER TABLE dbo.xe ADD xoa_luc DATETIME2(0) NULL;
GO
