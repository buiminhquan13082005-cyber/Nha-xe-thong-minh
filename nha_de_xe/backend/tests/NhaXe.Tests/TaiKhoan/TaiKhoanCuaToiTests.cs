using NhaXe.Modules.TaiKhoan.Application;
using NhaXe.SharedKernel;
using TK = NhaXe.Modules.TaiKhoan.Domain.TaiKhoan;

namespace NhaXe.Tests.TaiKhoan;

/// <summary>Trang "Tài khoản" của người dùng: xem thông tin, tự sửa họ tên và email.</summary>
public class TaiKhoanCuaToiTests
{
    // Tài khoản tạo bằng DangKy có Id = 0 và email an@mail.com, mật khẩu "matkhau123" (FakeHasher: "hash:" + mật khẩu)
    private static FakeTaiKhoanRepository Tao()
    {
        var repo = new FakeTaiKhoanRepository();
        repo.Ds.Add(TK.DangKy("An", "0900000002", "an@mail.com", "hash:matkhau123"));
        return repo;
    }

    private static CapNhatThongTinCuaToiUseCase Sua(FakeTaiKhoanRepository repo) => new(repo, new FakeHasher());

    [Fact]
    public async Task Xem_TraVeThongTinCuaChinhMinh()
    {
        var tt = await new XemThongTinCuaToiUseCase(Tao()).ThucHienAsync(0);
        Assert.Equal("An", tt.HoTen);
        Assert.Equal("0900000002", tt.Sdt);
        Assert.Equal("an@mail.com", tt.Email);
        Assert.Equal("USER", tt.VaiTro);
    }

    [Fact]
    public async Task DoiTen_GiuEmail_KhongCanMatKhau()
    {
        var repo = Tao();
        var kq = await Sua(repo).ThucHienAsync(0, new CapNhatThongTinCuaToiLenh("  Bình An  ", " AN@mail.com "));
        Assert.Equal("Bình An", kq.HoTen);
        Assert.Equal("an@mail.com", kq.Email);
        Assert.Equal("0900000002", repo.Ds[0].Sdt);
    }

    [Fact]
    public async Task DoiEmail_SaiHoacThieuMatKhau_BiChanVaKhongDoi()
    {
        var repo = Tao();
        foreach (var mk in new string?[] { null, "", "sai-mat-khau" })
        {
            var loi = await Assert.ThrowsAsync<LoiNghiepVu>(() =>
                Sua(repo).ThucHienAsync(0, new CapNhatThongTinCuaToiLenh("An", "moi@mail.com", mk)));
            Assert.Equal("SAI_MAT_KHAU", loi.Ma);
        }
        Assert.Equal("an@mail.com", repo.Ds[0].Email);
    }

    [Fact]
    public async Task DoiEmail_DungMatKhau_LuuEmailChuThuong()
    {
        var repo = Tao();
        var kq = await Sua(repo).ThucHienAsync(0, new CapNhatThongTinCuaToiLenh("An", "Moi@Mail.com", "matkhau123"));
        Assert.Equal("moi@mail.com", kq.Email);
        Assert.Equal("moi@mail.com", repo.Ds[0].Email);
    }

    [Fact]
    public async Task DoiEmail_TrungTaiKhoanKhac_BiChan()
    {
        var repo = Tao();
        repo.Ds.Add(new TK(3, "Bình", "0900000003", "hash:matkhau123", "USER"));
        var loi = await Assert.ThrowsAsync<LoiNghiepVu>(() =>
            Sua(repo).ThucHienAsync(3, new CapNhatThongTinCuaToiLenh("Bình", "AN@mail.com", "matkhau123")));
        Assert.Equal("EMAIL_TRUNG", loi.Ma);
        Assert.Null(repo.Ds[1].Email);
    }

    [Theory]
    [InlineData("A", "an@mail.com", "HO_TEN_SAI")]
    [InlineData("An", "khong-phai-email", "EMAIL_SAI")]
    public async Task DuLieuSai_BaoLoiRo(string ten, string email, string ma)
    {
        var loi = await Assert.ThrowsAsync<LoiNghiepVu>(() =>
            Sua(Tao()).ThucHienAsync(0, new CapNhatThongTinCuaToiLenh(ten, email, "matkhau123")));
        Assert.Equal(ma, loi.Ma);
    }
}
