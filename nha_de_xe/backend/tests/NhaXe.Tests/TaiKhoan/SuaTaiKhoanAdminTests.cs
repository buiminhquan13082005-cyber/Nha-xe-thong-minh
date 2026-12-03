using NhaXe.Modules.TaiKhoan.Application;
using NhaXe.SharedKernel;
using TK = NhaXe.Modules.TaiKhoan.Domain.TaiKhoan;

namespace NhaXe.Tests.TaiKhoan;

public class SuaTaiKhoanAdminTests
{
    [Fact]
    public async Task AdminSuaThongTin_CapNhatTenSdtEmailVaChuanHoa()
    {
        var repo = new FakeTaiKhoanRepository();
        repo.Ds.Add(new TK(2, "An", "0900000002", "hash", "USER"));
        var kq = await new SuaTaiKhoanAdminUseCase(repo, new FakeClock())
            .ThucHienAsync(2, new SuaTaiKhoanAdminLenh("  Bình An  ", "0900 000 123", "AN@MAIL.COM"));
        Assert.Equal("Bình An", kq.HoTen);
        Assert.Equal("0900000123", kq.Sdt);
        Assert.Equal("an@mail.com", kq.Email);
    }

    [Fact]
    public async Task AdminSuaThongTin_BiChanNeuTrungSoDienThoai()
    {
        var repo = new FakeTaiKhoanRepository();
        repo.Ds.Add(new TK(2, "An", "0900000002", "hash", "USER"));
        repo.Ds.Add(new TK(3, "Bình", "0900000003", "hash", "USER"));
        var loi = await Assert.ThrowsAsync<LoiNghiepVu>(() =>
            new SuaTaiKhoanAdminUseCase(repo, new FakeClock()).ThucHienAsync(2,
                new SuaTaiKhoanAdminLenh("An", "0900000003", "an@mail.com")));
        Assert.Equal("TAI_KHOAN_TRUNG", loi.Ma);
    }

    [Fact]
    public async Task AdminSuaThongTin_BiChanNeuTrungEmailKhongPhanBietHoaThuong()
    {
        var repo = new FakeTaiKhoanRepository();
        repo.Ds.Add(TK.DangKy("An", "0900000002", "an@mail.com", "hash"));
        repo.Ds.Add(new TK(3, "Bình", "0900000003", "hash", "USER"));
        var loi = await Assert.ThrowsAsync<LoiNghiepVu>(() =>
            new SuaTaiKhoanAdminUseCase(repo, new FakeClock()).ThucHienAsync(3,
                new SuaTaiKhoanAdminLenh("Bình", "0900000003", "AN@MAIL.COM")));
        Assert.Equal("TAI_KHOAN_TRUNG", loi.Ma);
    }

    [Fact]
    public async Task AdminSuaThongTin_BiChanEmailSai()
    {
        var repo = new FakeTaiKhoanRepository();
        repo.Ds.Add(new TK(2, "An", "0900000002", "hash", "USER"));
        var loi = await Assert.ThrowsAsync<LoiNghiepVu>(() =>
            new SuaTaiKhoanAdminUseCase(repo, new FakeClock()).ThucHienAsync(2,
                new SuaTaiKhoanAdminLenh("An", "0900000002", "khong-phai-email")));
        Assert.Equal("EMAIL_SAI", loi.Ma);
    }
}
