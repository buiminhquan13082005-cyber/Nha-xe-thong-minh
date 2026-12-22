using NhaXe.Modules.TaiKhoan.Application;
using NhaXe.SharedKernel;

namespace NhaXe.Tests.TaiKhoan;

public class TaoTaiKhoanBaoVeTests
{
    [Fact]
    public async Task TaoBaoVe_TaoVaiTroBaoVe_BamMatKhauVaBatBuocDoiLanDau()
    {
        var repo = new FakeTaiKhoanRepository();
        var kq = await new TaoTaiKhoanBaoVeUseCase(repo, new FakeHasher())
            .ThucHienAsync(new TaoTaiKhoanBaoVeLenh("Bảo vệ ca sáng", "0900 000 222", "baove@example.com"));

        var tk = Assert.Single(repo.Ds);
        Assert.Equal("BAO_VE", tk.VaiTro);
        Assert.Equal("0900000222", tk.Sdt);
        Assert.Equal("baove@example.com", tk.Email);
        Assert.True(tk.PhaiDoiMatKhau);
        Assert.StartsWith("hash:", tk.MatKhauHash);
        Assert.Equal(tk.MatKhauHash, "hash:" + kq.MatKhauTam);
        Assert.Equal("BAO_VE", kq.VaiTro);
        Assert.True(kq.PhaiDoiMatKhau);
    }

    [Fact]
    public async Task BaoVe_DangNhapBangMatKhauTam_BatBuocDoiMatKhauRoiMoiDuocDungTiep()
    {
        var repo = new FakeTaiKhoanRepository();
        repo.Ds.Add(NhaXe.Modules.TaiKhoan.Domain.TaiKhoan.TaoBaoVe(
            "Bảo vệ ca tối", "0900000225", "bao-ve-ca-toi@example.com", "hash:MatKhauTam1"));
        var dangNhap = new DangNhapUseCase(repo, new FakeHasher(), new FakeToken(), new FakeClock());

        var phienTam = await dangNhap.ThucHienAsync(new DangNhapLenh("0900000225", "MatKhauTam1"));
        Assert.Equal("BAO_VE", phienTam.VaiTro);
        Assert.True(phienTam.PhaiDoiMatKhau);

        await new DoiMatKhauUseCase(repo, new FakeHasher())
            .ThucHienAsync(0, new DoiMatKhauLenh("MatKhauTam1", "MatKhauMoi123"));
        var phienMoi = await dangNhap.ThucHienAsync(new DangNhapLenh("0900000225", "MatKhauMoi123"));
        Assert.Equal("BAO_VE", phienMoi.VaiTro);
        Assert.False(phienMoi.PhaiDoiMatKhau);
    }

    [Fact]
    public async Task TaoBaoVe_TuChoiSoDienThoaiDaTonTai()
    {
        var repo = new FakeTaiKhoanRepository();
        repo.Ds.Add(NhaXe.Modules.TaiKhoan.Domain.TaiKhoan.DangKy("Người dùng", "0900000222", "user@example.com", "hash"));
        var loi = await Assert.ThrowsAsync<LoiNghiepVu>(() => new TaoTaiKhoanBaoVeUseCase(repo, new FakeHasher())
            .ThucHienAsync(new TaoTaiKhoanBaoVeLenh("Bảo vệ", "0900000222", "bao-ve@example.com")));
        Assert.Equal("TAI_KHOAN_TRUNG", loi.Ma);
    }

    [Fact]
    public async Task TaoBaoVe_TuChoiEmailDaTonTai()
    {
        var repo = new FakeTaiKhoanRepository();
        repo.Ds.Add(NhaXe.Modules.TaiKhoan.Domain.TaiKhoan.DangKy("Người dùng", "0900000223", "bao-ve@example.com", "hash"));
        var loi = await Assert.ThrowsAsync<LoiNghiepVu>(() => new TaoTaiKhoanBaoVeUseCase(repo, new FakeHasher())
            .ThucHienAsync(new TaoTaiKhoanBaoVeLenh("Bảo vệ", "0900000224", "BAO-VE@example.com")));
        Assert.Equal("TAI_KHOAN_TRUNG", loi.Ma);
    }
}
