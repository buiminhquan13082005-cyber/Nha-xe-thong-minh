using System.Net.Mail;
using System.Text;
using System.Text.RegularExpressions;
using NhaXe.SharedKernel;

namespace NhaXe.Modules.TaiKhoan.Domain;

public static class ThongTinDangKy
{
    /// <summary>
    /// Đưa SĐT người dùng gõ về dạng lưu trong DB: bỏ dấu cách, chấm, gạch, ngoặc ("0912 345 678", "0912.345.678")
    /// và đổi đầu số quốc tế +84 / 84 thành 0. Không kiểm tra định dạng: đăng nhập dùng hàm này để tra cứu,
    /// SĐT sai định dạng thì đơn giản là không tìm thấy (cùng thông báo với sai mật khẩu).
    /// </summary>
    public static string BoKyTuPhanCach(string? sdt)
    {
        var so = Regex.Replace(sdt ?? "", @"[\s.\-()]", "");
        if (so.StartsWith("+84")) so = "0" + so[3..];
        else if (so.StartsWith("84") && so.Length == 11) so = "0" + so[2..];
        return so;
    }

    public static string ChuanHoaSdt(string? sdt)
    {
        var value = BoKyTuPhanCach(sdt);
        if (!Regex.IsMatch(value, @"\A0[0-9]{9}\z"))
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "SDT_SAI", "Số điện thoại phải gồm 10 chữ số, bắt đầu bằng 0.");
        return value;
    }

    public static string ChuanHoaHoTen(string? hoTen)
    {
        var ten = hoTen?.Trim() ?? "";
        if (ten.Length is < 2 or > 100)
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "HO_TEN_SAI", "Họ tên phải từ 2 đến 100 ký tự.");
        return ten;
    }

    /// <summary>Email lưu chữ thường, bỏ khoảng trắng hai đầu.</summary>
    public static string ChuanHoaEmail(string? email)
    {
        var mail = email?.Trim().ToLowerInvariant() ?? "";
        if (mail.Length > 255 || !MailAddress.TryCreate(mail, out var addr) || addr.Address != mail || !mail.Contains('.'))
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "EMAIL_SAI", "Nhập địa chỉ email hợp lệ để khôi phục mật khẩu.");
        return mail;
    }

    public static (string HoTen, string Sdt, string Email) ChuanHoaThongTin(string? hoTen, string? sdt, string? email)
    {
        var ten = ChuanHoaHoTen(hoTen);
        var mail = ChuanHoaEmail(email);
        return (ten, ChuanHoaSdt(sdt), mail);
    }

    public static (string HoTen, string Sdt, string Email) ChuanHoa(string? hoTen, string? sdt, string? email, string? matKhau)
    {
        KiemTraMatKhau(matKhau);
        return ChuanHoaThongTin(hoTen, sdt, email);
    }

    public static void KiemTraMatKhau(string? matKhau)
    {
        if (string.IsNullOrWhiteSpace(matKhau) || matKhau.Length is < 8 or > 64 || Encoding.UTF8.GetByteCount(matKhau) > 72)
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "MAT_KHAU_YEU", "Mật khẩu phải từ 8 đến 64 ký tự và không quá 72 byte UTF-8.");
    }
}
