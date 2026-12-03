/* V020: Lưu mẫu biển số AI đọc sai đã được Admin sửa để xuất cho nhóm AI huấn luyện. */
USE NhaXeThongMinh;
GO
IF OBJECT_ID(N'dbo.du_lieu_huan_luyen_bien_so', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.du_lieu_huan_luyen_bien_so
    (
        id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_du_lieu_huan_luyen_bien_so PRIMARY KEY,
        anh_khoa VARCHAR(120) NOT NULL,
        bien_so_ai_doc VARCHAR(15) NOT NULL,
        do_tin_cay DECIMAL(5,4) NOT NULL,
        bien_so_dung VARCHAR(15) NOT NULL,
        admin_id INT NOT NULL,
        luot_gui_id INT NULL,
        cong VARCHAR(3) NOT NULL,
        tao_luc DATETIME2(0) NOT NULL,
        CONSTRAINT CK_dl_huan_luyen_do_tin_cay CHECK (do_tin_cay >= 0 AND do_tin_cay <= 1),
        CONSTRAINT CK_dl_huan_luyen_cong CHECK (cong IN ('VAO', 'RA'))
    );
    CREATE INDEX IX_dl_huan_luyen_tao_luc ON dbo.du_lieu_huan_luyen_bien_so(tao_luc, id);
END;
GO
