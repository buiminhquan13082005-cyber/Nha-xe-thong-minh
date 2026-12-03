using NhaXe.Modules.TaiKhoan.Application;
using NhaXe.Modules.TaiKhoan.Infrastructure;

namespace NhaXe.Tests.TaiKhoan;

/// <summary>Kiểm tra việc băm mật khẩu thật bằng BCrypt trước khi ghi qua repository.</summary>
public class BaoMatMatKhauTests
{
    [Fact]
    public void Bcrypt_TaoHashKhacNhauVaXacThucDuocMatKhau()
    {
        var hasher = new BcryptPasswordHasher();

        var hash1 = hasher.Bam("MatKhauAnToan123");
        var hash2 = hasher.Bam("MatKhauAnToan123");

        Assert.NotEqual(hash1, hash2); // BCrypt tự sinh salt riêng
        Assert.DoesNotContain("MatKhauAnToan123", hash1);
        Assert.True(hasher.KiemTra("MatKhauAnToan123", hash1));
        Assert.False(hasher.KiemTra("MatKhauSai123", hash1));
    }

    [Fact]
    public async Task DangKy_LuuHashBcryptThayViMatKhauGoc()
    {
        var repo = new FakeTaiKhoanRepository();
        var hasher = new BcryptPasswordHasher();
        const string matKhauGoc = "MatKhauAnToan123";

        await new DangKyUseCase(repo, hasher).ThucHienAsync(
            new("Nguyễn An", "0912345678", "an@example.com", matKhauGoc));

        var taiKhoan = Assert.Single(repo.Ds);
        Assert.NotEqual(matKhauGoc, taiKhoan.MatKhauHash);
        Assert.DoesNotContain(matKhauGoc, taiKhoan.MatKhauHash);
        Assert.True(hasher.KiemTra(matKhauGoc, taiKhoan.MatKhauHash));
        Assert.StartsWith("$2", taiKhoan.MatKhauHash); // định dạng BCrypt
    }
}
