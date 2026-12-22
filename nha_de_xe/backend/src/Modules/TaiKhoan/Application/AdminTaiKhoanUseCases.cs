using NhaXe.SharedKernel;
using NhaXe.Modules.TaiKhoan.Domain;
using TaiKhoanEntity = NhaXe.Modules.TaiKhoan.Domain.TaiKhoan;

namespace NhaXe.Modules.TaiKhoan.Application;

public record TaiKhoanAdminDto(int Id, string HoTen, string Sdt, string? Email, string VaiTro, string TrangThai,
    DateTime? DangNhapLuc, bool DangTamKhoaDangNhap, DateTime TaoLuc);

/// <summary>UC-A: Admin xem danh sách tài khoản (v10, module 1).</summary>
public class DanhSachTaiKhoanUseCase(ITaiKhoanRepository repo, IClock clock)
{
    public async Task<IReadOnlyList<TaiKhoanAdminDto>> ThucHienAsync(string? tuKhoa, string? trangThai, CancellationToken ct = default)
    {
        if (trangThai is not null and not ("HOAT_DONG" or "KHOA"))
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "TRANG_THAI_SAI", "Trạng thái chỉ là HOAT_DONG hoặc KHOA.");
        var bayGio = clock.BayGio;
        return (await repo.TimKiemAsync(tuKhoa, trangThai, ct))
            .Select(t => new TaiKhoanAdminDto(t.Id, t.HoTen, t.Sdt, t.Email, t.VaiTro, t.TrangThai, t.DangNhapLuc,
                t.KhoaDangNhapDen > bayGio, t.TaoLuc))
            .ToList();
    }
}

/// <summary>UC-A: Admin khoá / mở khoá tài khoản. Khoá thì máy đang đăng nhập bị đăng xuất ngay (phiên bị xoá).</summary>
public class KhoaTaiKhoanUseCase(ITaiKhoanRepository repo)
{
    public async Task ThucHienAsync(int adminId, int taiKhoanId, bool khoa, CancellationToken ct = default)
    {
        if (adminId == taiKhoanId)
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "KHONG_TU_KHOA", "Không tự khoá tài khoản của mình.");
        var tk = await repo.TimTheoIdAsync(taiKhoanId, ct)
            ?? throw new LoiNghiepVu(LoaiLoi.KhongTimThay, "KHONG_CO_TAI_KHOAN", "Không tìm thấy tài khoản.");
        if (khoa) tk.KhoaBoiAdmin(); else tk.MoKhoaBoiAdmin();
        await repo.LuuAsync(ct);
    }
}


public record SuaTaiKhoanAdminLenh(string HoTen, string Sdt, string Email);

/// <summary>Admin chỉnh họ tên, số điện thoại, email; kiểm tra trùng và chuẩn hoá giống đăng ký.</summary>
public class SuaTaiKhoanAdminUseCase(ITaiKhoanRepository repo, IClock clock)
{
    public async Task<TaiKhoanAdminDto> ThucHienAsync(int taiKhoanId, SuaTaiKhoanAdminLenh lenh, CancellationToken ct = default)
    {
        var tk = await repo.TimTheoIdAsync(taiKhoanId, ct)
            ?? throw new LoiNghiepVu(LoaiLoi.KhongTimThay, "KHONG_CO_TAI_KHOAN", "Không tìm thấy tài khoản.");
        var thongTin = ThongTinDangKy.ChuanHoaThongTin(lenh.HoTen, lenh.Sdt, lenh.Email);
        if (await repo.TonTaiSdtKhacAsync(thongTin.Sdt, taiKhoanId, ct) ||
            await repo.TonTaiEmailKhacAsync(thongTin.Email, taiKhoanId, ct))
            throw new LoiNghiepVu(LoaiLoi.XungDot, "TAI_KHOAN_TRUNG", "Số điện thoại hoặc email đã được tài khoản khác sử dụng.");
        tk.CapNhatThongTin(thongTin.HoTen, thongTin.Sdt, thongTin.Email);
        await repo.LuuAsync(ct);
        return new TaiKhoanAdminDto(tk.Id, tk.HoTen, tk.Sdt, tk.Email, tk.VaiTro, tk.TrangThai,
            tk.DangNhapLuc, tk.KhoaDangNhapDen is { } den && den > clock.BayGio, tk.TaoLuc);
    }
}


public record TaoTaiKhoanBaoVeLenh(string HoTen, string Sdt, string Email);
public record TaiKhoanBaoVeMoiDto(int Id, string HoTen, string Sdt, string Email, string VaiTro, string MatKhauTam, bool PhaiDoiMatKhau);

/// <summary>Admin tạo tài khoản bảo vệ. Mật khẩu ngẫu nhiên chỉ trả về một lần; nhân viên bắt buộc đổi ngay lần đăng nhập đầu.</summary>
public class TaoTaiKhoanBaoVeUseCase(ITaiKhoanRepository repo, IPasswordHasher hasher)
{
    public async Task<TaiKhoanBaoVeMoiDto> ThucHienAsync(TaoTaiKhoanBaoVeLenh lenh, CancellationToken ct = default)
    {
        var thongTin = ThongTinDangKy.ChuanHoaThongTin(lenh.HoTen, lenh.Sdt, lenh.Email);
        if (await repo.TimTheoSdtAsync(thongTin.Sdt, ct) is not null || await repo.TonTaiEmailAsync(thongTin.Email, ct))
            throw new LoiNghiepVu(LoaiLoi.XungDot, "TAI_KHOAN_TRUNG", "Số điện thoại hoặc email đã được tài khoản khác sử dụng.");

        var matKhauTam = CapMatKhauTamUseCase.TaoMatKhauTam();
        var tk = TaiKhoanEntity.TaoBaoVe(thongTin.HoTen, thongTin.Sdt, thongTin.Email, hasher.Bam(matKhauTam));
        repo.Them(tk);
        await repo.LuuAsync(ct);
        return new TaiKhoanBaoVeMoiDto(tk.Id, tk.HoTen, tk.Sdt, thongTin.Email, tk.VaiTro, matKhauTam, tk.PhaiDoiMatKhau);
    }
}

public record MatKhauTamDto(string MatKhauTam);

/// <summary>
/// POST /api/admin/tai-khoan/{id}/mat-khau-tam: khách quên mật khẩu mà không nhận được email (không có email, mất email).
/// Nhân viên kiểm tra giấy tờ tại bãi rồi bấm nút: hệ thống tạo mật khẩu tạm, chỉ trả về MỘT lần cho Admin đọc cho khách.
/// Khách đăng nhập bằng mật khẩu tạm thì bị bắt đổi mật khẩu mới trước khi dùng tiếp (claim pdmk trong token).
/// </summary>
public class CapMatKhauTamUseCase(ITaiKhoanRepository repo, IPasswordHasher hasher)
{
    public async Task<MatKhauTamDto> ThucHienAsync(int adminId, int taiKhoanId, CancellationToken ct = default)
    {
        if (adminId == taiKhoanId)
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "KHONG_TU_CAP", "Đổi mật khẩu của chính bạn ở trang Tài khoản của tôi.");
        var tk = await repo.TimTheoIdAsync(taiKhoanId, ct)
            ?? throw new LoiNghiepVu(LoaiLoi.KhongTimThay, "KHONG_CO_TAI_KHOAN", "Không tìm thấy tài khoản.");
        var matKhau = TaoMatKhauTam();
        tk.DatMatKhauTamBoiAdmin(hasher.Bam(matKhau));
        await repo.LuuAsync(ct);
        return new MatKhauTamDto(matKhau);
    }

    // Bỏ các ký tự dễ đọc nhầm (0/o, 1/l/i): nhân viên đọc cho khách hoặc khách gõ lại không sai
    private const string BangChu = "abcdefghjkmnpqrstuvwxyz23456789";
    public const int DoDai = 10;

    public static string TaoMatKhauTam() => string.Create(DoDai, 0, (s, _) =>
    {
        for (var i = 0; i < s.Length; i++) s[i] = BangChu[System.Security.Cryptography.RandomNumberGenerator.GetInt32(BangChu.Length)];
    });
}
