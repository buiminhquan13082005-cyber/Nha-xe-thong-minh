using NhaXe.Modules.TaiKhoan.Application;
using NhaXe.SharedKernel;
using TK = NhaXe.Modules.TaiKhoan.Domain.TaiKhoan;

namespace NhaXe.Tests.TaiKhoan;

/// <summary>Admin cấp mật khẩu tạm cho khách không nhận được email khôi phục (V024).</summary>
public class MatKhauTamTests
{
    private static (FakeTaiKhoanRepository repo, DangNhapUseCase dn) Tao()
    {
        var repo = new FakeTaiKhoanRepository();
        repo.Ds.Add(new TK(1, "Admin", "0900000001", "hash:admin1234", "ADMIN"));
        repo.Ds.Add(new TK(2, "An", "0900000002", "hash:matkhaucu1", "USER"));
        return (repo, new DangNhapUseCase(repo, new FakeHasher(), new FakeToken(), new FakeClock()));
    }

    [Fact]
    public async Task CapMatKhauTam_DangXuatMayCu_DangNhapBangMatKhauTam_PhaiDoiMatKhau_DoiXongThiHet()
    {
        var (repo, dn) = Tao();
        await dn.ThucHienAsync(new DangNhapLenh("0900000002", "matkhaucu1"));
        var phienCu = repo.Ds[1].PhienHienTai!;

        var kq = await new CapMatKhauTamUseCase(repo, new FakeHasher()).ThucHienAsync(1, 2);
        Assert.Equal(CapMatKhauTamUseCase.DoDai, kq.MatKhauTam.Length);
        Assert.False(await new TaiKhoanModule(repo).PhienConHieuLucAsync(2, phienCu)); // máy đang dùng bị đăng xuất
        await Assert.ThrowsAsync<LoiNghiepVu>(() => dn.ThucHienAsync(new DangNhapLenh("0900000002", "matkhaucu1"))); // mật khẩu cũ hết dùng

        var dangNhap = await dn.ThucHienAsync(new DangNhapLenh("0900000002", kq.MatKhauTam));
        Assert.True(dangNhap.PhaiDoiMatKhau);

        await new DoiMatKhauUseCase(repo, new FakeHasher()).ThucHienAsync(2, new DoiMatKhauLenh(kq.MatKhauTam, "matkhaumoi1"));
        Assert.False(repo.Ds[1].PhaiDoiMatKhau);
        Assert.False((await dn.ThucHienAsync(new DangNhapLenh("0900000002", "matkhaumoi1"))).PhaiDoiMatKhau);
    }

    [Fact]
    public async Task KhongTuCap_KhongCapChoAdmin_KhongCapKhiTaiKhoanDangKhoa()
    {
        var (repo, _) = Tao();
        repo.Ds.Add(new TK(3, "Admin 2", "0900000003", "hash:x", "ADMIN"));
        var uc = new CapMatKhauTamUseCase(repo, new FakeHasher());
        Assert.Equal("KHONG_TU_CAP", (await Assert.ThrowsAsync<LoiNghiepVu>(() => uc.ThucHienAsync(1, 1))).Ma);
        Assert.Equal("KHONG_DAT_LAI_ADMIN", (await Assert.ThrowsAsync<LoiNghiepVu>(() => uc.ThucHienAsync(1, 3))).Ma);

        await new KhoaTaiKhoanUseCase(repo).ThucHienAsync(1, 2, khoa: true);
        Assert.Equal("TAI_KHOAN_KHOA", (await Assert.ThrowsAsync<LoiNghiepVu>(() => uc.ThucHienAsync(1, 2))).Ma);
        Assert.Equal("hash:matkhaucu1", repo.Ds[1].MatKhauHash);
        Assert.False(repo.Ds[1].PhaiDoiMatKhau);
    }

    [Fact]
    public void MatKhauTam_DuDoDai_KhongCoKyTuDeNham_MoiLanMotKhac()
    {
        var ds = Enumerable.Range(0, 50).Select(_ => CapMatKhauTamUseCase.TaoMatKhauTam()).ToList();
        foreach (var m in ds)
        {
            Assert.Equal(CapMatKhauTamUseCase.DoDai, m.Length);
            Assert.False(m.Any(ch => "0o1li".Contains(ch)), m);
        }
        Assert.Equal(ds.Count, ds.Distinct().Count());
    }
}
