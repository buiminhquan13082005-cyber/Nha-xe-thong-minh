using NhaXe.Modules.GoiCho.Domain;
using NhaXe.SharedKernel;
using GoiChoEntity = NhaXe.Modules.GoiCho.Domain.GoiCho;

namespace NhaXe.Tests.GoiCho;

public class QuanLyXeSauDangKyTests
{
    private static Xe TaoXe(bool chiaSe = true) => Xe.DangKyMoi(10, 1, BienSo.Tao("30A-123.45"), chiaSe, new DateTime(2026, 12, 1));

    [Fact]
    public void ChuXe_BatTatChiaSeSauKhiThemXe()
    {
        var xe = TaoXe();
        xe.DoiChiaSeNhom(10, false, dangTrongBai: false);
        Assert.False(xe.ChiaSeNhom);
        xe.DoiChiaSeNhom(10, true, dangTrongBai: false);
        Assert.True(xe.ChiaSeNhom);
    }

    [Fact]
    public void NguoiKhac_KhongDuocDoiChiaSe()
    {
        var loi = Assert.Throws<LoiNghiepVu>(() => TaoXe().DoiChiaSeNhom(11, false, false));
        Assert.Equal("KHONG_PHAI_CHU_XE", loi.Ma);
    }

    [Fact]
    public void KhongDuocThuHoiChiaSeKhiXeDangTrongBai()
    {
        var loi = Assert.Throws<LoiNghiepVu>(() => TaoXe().DoiChiaSeNhom(10, false, dangTrongBai: true));
        Assert.Equal("XE_DANG_TRONG_BAI_KHONG_THE_TAT_CHIA_SE", loi.Ma);
    }

    [Fact]
    public void ChuXe_XoaMemXe_KhiKhongConLuotVaGoi()
    {
        var xe = TaoXe();
        xe.XoaMem(10, dangTrongBai: false, coGoiConHan: false, new DateTime(2026, 12, 2));
        Assert.True(xe.DaXoa);
        Assert.NotNull(xe.XoaLuc);
        Assert.False(xe.ChiaSeNhom);
        Assert.False(xe.DuocDungBoi(10, []));
    }

    [Theory]
    [InlineData(true, false, "XE_TRONG_BAI")]
    [InlineData(false, true, "XE_CON_GOI")]
    public void KhongDuocXoaKhiXeDangGuiHoacConGoi(bool dangTrongBai, bool conGoi, string ma)
    {
        var loi = Assert.Throws<LoiNghiepVu>(() => TaoXe().XoaMem(10, dangTrongBai, conGoi, new DateTime(2026, 12, 2)));
        Assert.Equal(ma, loi.Ma);
    }

    [Fact]
    public void Admin_DungGoiKhongLamVoHieuGoiDaMuaChiNgungBan()
    {
        var goi = new GoiChoEntity(1, 1, "Gói tháng", 30, 300000);
        goi.DoiTrangThaiBan(false);
        Assert.False(goi.DangBan);
        goi.DoiTrangThaiBan(true);
        Assert.True(goi.DangBan);
    }
}
