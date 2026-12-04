using NhaXe.Modules.TaiKhoan.Domain;
using NhaXe.SharedKernel;
using TK = NhaXe.Modules.TaiKhoan.Domain.TaiKhoan;

namespace NhaXe.Modules.TaiKhoan.Application;

/// <summary>Thông tin của tài khoản đang đăng nhập, cho trang "Tài khoản".</summary>
public record ThongTinCuaToiDto(int Id, string HoTen, string Sdt, string? Email, string VaiTro, DateTime TaoLuc);

/// <summary>MatKhauHienTai chỉ bắt buộc khi đổi email.</summary>
public record CapNhatThongTinCuaToiLenh(string HoTen, string Email, string? MatKhauHienTai = null);

/// <summary>GET /api/tai-khoan/toi: xem thông tin tài khoản của chính mình.</summary>
public class XemThongTinCuaToiUseCase(ITaiKhoanRepository repo)
{
    public async Task<ThongTinCuaToiDto> ThucHienAsync(int id, CancellationToken ct = default) =>
        TaoDto(await repo.TimTheoIdAsync(id, ct) ?? throw KhongCoTaiKhoan());

    internal static ThongTinCuaToiDto TaoDto(TK tk) => new(tk.Id, tk.HoTen, tk.Sdt, tk.Email, tk.VaiTro, tk.TaoLuc);

    internal static LoiNghiepVu KhongCoTaiKhoan() =>
        new(LoaiLoi.KhongTimThay, "KHONG_CO_TAI_KHOAN", "Không tìm thấy tài khoản.");
}

/// <summary>
/// PUT /api/tai-khoan/toi: người dùng tự sửa họ tên và email. Số điện thoại là tên đăng nhập nên không sửa ở đây (Admin sửa được).
/// Đổi email phải nhập đúng mật khẩu hiện tại: email là nơi nhận mã khôi phục, nên ai mượn được máy đang đăng nhập
/// mà đổi được email sang email của họ thì sẽ chiếm luôn tài khoản bằng "Quên mật khẩu".
/// </summary>
public class CapNhatThongTinCuaToiUseCase(ITaiKhoanRepository repo, IPasswordHasher hasher)
{
    public async Task<ThongTinCuaToiDto> ThucHienAsync(int id, CapNhatThongTinCuaToiLenh lenh, CancellationToken ct = default)
    {
        var ten = ThongTinDangKy.ChuanHoaHoTen(lenh.HoTen);
        var email = ThongTinDangKy.ChuanHoaEmail(lenh.Email);
        var tk = await repo.TimTheoIdAsync(id, ct) ?? throw XemThongTinCuaToiUseCase.KhongCoTaiKhoan();
        if (email != tk.Email)
        {
            if (string.IsNullOrEmpty(lenh.MatKhauHienTai) || !hasher.KiemTra(lenh.MatKhauHienTai, tk.MatKhauHash))
                throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "SAI_MAT_KHAU", "Đổi email cần nhập đúng mật khẩu hiện tại.");
            if (await repo.TonTaiEmailKhacAsync(email, id, ct))
                throw new LoiNghiepVu(LoaiLoi.XungDot, "EMAIL_TRUNG", "Email này đã được tài khoản khác sử dụng.");
        }
        tk.CapNhatThongTinCaNhan(ten, email);
        await repo.LuuAsync(ct);
        return XemThongTinCuaToiUseCase.TaoDto(tk);
    }
}
