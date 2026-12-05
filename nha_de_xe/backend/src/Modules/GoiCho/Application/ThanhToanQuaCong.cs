using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using NhaXe.Modules.GoiCho.Contracts;
using NhaXe.SharedKernel;

namespace NhaXe.Modules.GoiCho.Application;

// =====================================================================================================================
// Thanh toán qua cổng (giả lập), cùng giao thức PaymentGateway của dự án Cinema:
//   1. Nhà xe tạo ĐƠN CHỜ, gọi cổng "tao-hoa-don" kèm chữ ký HMAC  → cổng kiểm chữ ký, trả mã hoá đơn + nội dung QR
//   2. Khách quét QR (giả lập: bấm nút)                              → nhà xe nhờ cổng "nguoi-dung-tra" (có chữ ký)
//   3. Cổng ký HMAC kết quả rồi gọi CALLBACK về nhà xe              → nhà xe kiểm chữ ký, số tiền, hạn đơn rồi mới
//      kích hoạt gói / ghi đã trả phí quá hạn. Callback gọi lặp lại không kích hoạt 2 lần.
// Cổng giả nằm trong cùng API (Api/Modules/CongThanhToanGia), nhưng hai bên chỉ nói chuyện qua HTTP + HMAC như hai dịch vụ
// riêng. Đổi sang VNPay/MoMo: viết cài đặt ICongThanhToan mới, phần đơn + callback giữ nguyên.
// Đường thanh toán ngay kiểu cũ (IThanhToanGateway, MuaGoiUseCase) vẫn giữ cho app điện thoại.
// =====================================================================================================================

public static class LoaiDon
{
    public const string MuaGoi = "MUA_GOI";
    public const string PhiQuaHan = "PHI_QUA_HAN";
}

public static class TrangThaiDon
{
    public const string Cho = "CHO";
    public const string DangXuLy = "DANG_XU_LY";
    public const string ThanhCong = "THANH_CONG";
    public const string ThatBai = "THAT_BAI";
    public const string Huy = "HUY";
}

/// <summary>Đơn thanh toán (bảng don_thanh_toan, V025): tạo lúc khách bấm Thanh toán, xong khi cổng gọi callback.</summary>
public class DonThanhToan
{
    public const int PhutHetHan = 10;

    public int Id { get; private set; }
    public string MaDon { get; private set; } = "";
    public int TaiKhoanId { get; private set; }
    public string Loai { get; private set; } = LoaiDon.MuaGoi;
    public int XeId { get; private set; }
    public int? GoiChoId { get; private set; }
    public int? LuotGuiId { get; private set; }
    public decimal SoTien { get; private set; }
    public string NoiDung { get; private set; } = "";
    public string TrangThai { get; private set; } = TrangThaiDon.Cho;
    public DateTime TaoLuc { get; private set; }
    public DateTime HetHanLuc { get; private set; }
    public string? MaHoaDon { get; private set; }
    public string? NoiDungQr { get; private set; }
    public string? MaGiaoDich { get; private set; }
    public DateTime? XongLuc { get; private set; }
    public string? LyDo { get; private set; }
    public int? DangKyChoId { get; private set; }

    private DonThanhToan() { } // cho EF Core

    public static DonThanhToan Tao(int taiKhoanId, string loai, int xeId, int? goiChoId, int? luotGuiId,
                                   decimal soTien, string noiDung, DateTime luc) => new()
    {
        // NX + năm tháng ngày giờ phút + 4 số ngẫu nhiên, ví dụ NX26120419053817 (cột có ràng buộc UNIQUE)
        MaDon = string.Create(CultureInfo.InvariantCulture, $"NX{luc:yyMMddHHmm}{RandomNumberGenerator.GetInt32(1000, 10000)}"),
        TaiKhoanId = taiKhoanId, Loai = loai, XeId = xeId, GoiChoId = goiChoId, LuotGuiId = luotGuiId,
        SoTien = soTien, NoiDung = noiDung, TrangThai = TrangThaiDon.Cho, TaoLuc = luc, HetHanLuc = luc.AddMinutes(PhutHetHan),
    };

    /// <summary>Số tiền gửi qua cổng: VNĐ không có phần lẻ (cột DECIMAL(12,0)).</summary>
    public long SoTienDong => (long)SoTien;

    public bool DaHetHan(DateTime luc) => TrangThai == TrangThaiDon.Cho && luc >= HetHanLuc;

    public void GanHoaDon(string maHoaDon, string noiDungQr) { MaHoaDon = maHoaDon; NoiDungQr = noiDungQr; }

    public void ThanhCong(string maGiaoDich, DateTime luc, int? dangKyChoId)
    {
        TrangThai = TrangThaiDon.ThanhCong; MaGiaoDich = maGiaoDich; XongLuc = luc; DangKyChoId = dangKyChoId; LyDo = null;
    }

    public void ThatBai(string lyDo, DateTime luc, string? maGiaoDich = null)
    {
        TrangThai = TrangThaiDon.ThatBai; LyDo = lyDo.Length > 255 ? lyDo[..255] : lyDo; XongLuc = luc;
        MaGiaoDich = maGiaoDich ?? MaGiaoDich;
    }

    public void Huy(DateTime luc)
    {
        if (TrangThai != TrangThaiDon.Cho)
            throw new LoiNghiepVu(LoaiLoi.XungDot, "DON_DA_KET_THUC", "Đơn này đã kết thúc, không huỷ được.");
        TrangThai = TrangThaiDon.Huy; XongLuc = luc; LyDo = "Khách huỷ thanh toán.";
    }
}

public interface IDonThanhToanRepository
{
    Task<DonThanhToan?> TimTheoMaAsync(string maDon, CancellationToken ct);
    void Them(DonThanhToan don);
    Task LuuAsync(CancellationToken ct);
    /// <summary>Chuyển CHO → DANG_XU_LY bằng MỘT câu UPDATE có điều kiện: hai callback cùng lúc thì chỉ một cái giành được.</summary>
    Task<bool> GianhXuLyAsync(int donId, CancellationToken ct);
    /// <summary>Đọc lại từ DB (callback chạy ở yêu cầu HTTP khác vừa đổi trạng thái đơn).</summary>
    Task TaiLaiAsync(DonThanhToan don, CancellationToken ct);
}

/// <summary>Phía nhà xe gọi cổng thanh toán (như PaymentService của Cinema gọi PaymentGateway).</summary>
public interface ICongThanhToan
{
    Task<HoaDonCong> TaoHoaDonAsync(string maDon, long soTien, string noiDung, CancellationToken ct);
    /// <summary>Giả lập khách quét QR và trả tiền: cổng ký kết quả rồi gọi callback về nhà xe, xong mới trả lời.</summary>
    Task NguoiDungTraAsync(string maDon, long soTien, string maHoaDon, CancellationToken ct);
}

public record HoaDonCong(string MaHoaDon, string NoiDungQr);

/// <summary>Địa chỉ nội bộ: cổng giả và callback cùng nằm trong container API (không đi vòng qua NGINX / tên miền).</summary>
public record CauHinhThanhToan(string DiaChiCong, string DiaChiCallback);

/// <summary>
/// Khoá bí mật HMAC dùng chung giữa nhà xe và cổng (Cinema: PaymentConfig:SecretKey). Lấy từ .env THANH_TOAN_KHOA;
/// để trống (hoặc quá ngắn) thì tự sinh ngẫu nhiên mỗi lần API khởi động: vẫn chạy đúng vì cổng giả nằm cùng tiến trình.
/// </summary>
public sealed class KhoaThanhToan(string? khoaCauHinh)
{
    public bool TuSinh { get; } = string.IsNullOrWhiteSpace(khoaCauHinh) || khoaCauHinh.Trim().Length < 16;
    public string Khoa { get; } = string.IsNullOrWhiteSpace(khoaCauHinh) || khoaCauHinh.Trim().Length < 16
        ? Convert.ToHexString(RandomNumberGenerator.GetBytes(32))
        : khoaCauHinh.Trim();
}

/// <summary>Ký và kiểm chữ ký HMAC-SHA256 (giống PaymentSecurity của Cinema, thêm so sánh thời gian hằng).</summary>
public static class ChuKyThanhToan
{
    public static string DuLieuTaoHoaDon(string maDon, long soTien) =>
        string.Create(CultureInfo.InvariantCulture, $"maDon={maDon}&soTien={soTien}");

    public static string DuLieuNguoiDungTra(string maDon, long soTien, string maHoaDon) =>
        string.Create(CultureInfo.InvariantCulture, $"maDon={maDon}&soTien={soTien}&maHoaDon={maHoaDon}");

    public static string DuLieuCallback(string maDon, long soTien, string maGiaoDich, string ketQua) =>
        string.Create(CultureInfo.InvariantCulture, $"maDon={maDon}&soTien={soTien}&maGiaoDich={maGiaoDich}&ketQua={ketQua}");

    public static string Ky(string duLieu, string khoa) =>
        Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(khoa), Encoding.UTF8.GetBytes(duLieu))).ToLowerInvariant();

    public static bool KiemTra(string duLieu, string? chuKy, string khoa)
    {
        if (string.IsNullOrEmpty(chuKy)) return false;
        var dung = Encoding.ASCII.GetBytes(Ky(duLieu, khoa));
        var nhan = Encoding.ASCII.GetBytes(chuKy.Trim().ToLowerInvariant());
        return CryptographicOperations.FixedTimeEquals(dung, nhan);
    }
}

public record DonThanhToanDto(string MaDon, string Loai, int XeId, decimal SoTien, string NoiDung, string TrangThai,
    DateTime TaoLuc, DateTime HetHanLuc, string? NoiDungQr, string? MaGiaoDich, string? LyDo, int? DangKyChoId)
{
    public static DonThanhToanDto Tu(DonThanhToan d) => new(d.MaDon, d.Loai, d.XeId, d.SoTien, d.NoiDung, d.TrangThai,
        d.TaoLuc, d.HetHanLuc, d.NoiDungQr, d.MaGiaoDich, d.LyDo, d.DangKyChoId);
}

/// <summary>Kết quả cổng gửi về (Cinema: PaymentCallbackRequest). KetQua: THANH_CONG hoặc THAT_BAI.</summary>
public record CallbackThanhToanLenh(string MaDon, long SoTien, string MaGiaoDich, string KetQua, string ChuKy);

/// <summary>Lấy đơn của chính người đang đăng nhập; đơn quá 10 phút chưa trả thì chuyển THAT_BAI ngay lúc đọc.</summary>
public class DonCuaToi(IDonThanhToanRepository repo, IClock clock)
{
    public async Task<DonThanhToan> LayAsync(int taiKhoanId, string maDon, CancellationToken ct)
    {
        var d = await repo.TimTheoMaAsync(maDon, ct);
        if (d is null || d.TaiKhoanId != taiKhoanId)
            throw new LoiNghiepVu(LoaiLoi.KhongTimThay, "KHONG_TIM_THAY_DON", "Không tìm thấy đơn thanh toán.");
        if (d.DaHetHan(clock.BayGio))
        {
            d.ThatBai($"Đơn đã quá {DonThanhToan.PhutHetHan} phút mà chưa thanh toán.", clock.BayGio);
            await repo.LuuAsync(ct);
        }
        return d;
    }
}

/// <summary>Lưu đơn chờ rồi xin cổng tạo hoá đơn (bước 1). Cổng lỗi thì đơn thành THAT_BAI và báo khách thử lại.</summary>
public class TaoHoaDonChoDon(IDonThanhToanRepository repo, ICongThanhToan cong, IClock clock)
{
    public async Task<DonThanhToanDto> ThucHienAsync(DonThanhToan don, CancellationToken ct)
    {
        repo.Them(don);
        await repo.LuuAsync(ct);
        try
        {
            var hd = await cong.TaoHoaDonAsync(don.MaDon, don.SoTienDong, don.NoiDung, ct);
            don.GanHoaDon(hd.MaHoaDon, hd.NoiDungQr);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            don.ThatBai("Cổng thanh toán không tạo được hoá đơn.", clock.BayGio);
            await repo.LuuAsync(ct);
            throw ex as LoiNghiepVu ?? new LoiNghiepVu(LoaiLoi.DichVuTamNgung, "CONG_THANH_TOAN_LOI",
                "Cổng thanh toán đang không phản hồi. Vui lòng thử lại sau ít phút.");
        }
        await repo.LuuAsync(ct);
        return DonThanhToanDto.Tu(don);
    }
}

/// <summary>POST /api/thanh-toan/mua-goi: kiểm tra như mua gói kiểu cũ rồi tạo đơn chờ + hoá đơn QR (chưa thu tiền).</summary>
public class TaoDonMuaGoiUseCase(IXeRepository xeRepo, IGoiChoRepository goiRepo, TaoHoaDonChoDon taoHoaDon, IClock clock)
{
    public async Task<DonThanhToanDto> ThucHienAsync(int taiKhoanId, MuaGoiLenh lenh, CancellationToken ct = default)
    {
        var xe = await xeRepo.TimAsync(lenh.XeId, ct)
                 ?? throw new LoiNghiepVu(LoaiLoi.KhongTimThay, "KHONG_TIM_THAY_XE", "Không tìm thấy xe.");
        var goi = await goiRepo.TimAsync(lenh.GoiChoId, ct)
                  ?? throw new LoiNghiepVu(LoaiLoi.KhongTimThay, "KHONG_TIM_THAY_GOI", "Không tìm thấy gói.");
        xe.KiemTraDuocMuaGoi(taiKhoanId);
        goi.KiemTraBanDuocCho(xe);
        goi.KiemTraGiaKhachThay(lenh.GiaKhachThay);

        var don = DonThanhToan.Tao(taiKhoanId, LoaiDon.MuaGoi, xe.Id, goi.Id, null, goi.Gia,
                                   $"Mua gói {goi.Ten} cho xe {xe.BienSo}", clock.BayGio);
        return await taoHoaDon.ThucHienAsync(don, ct);
    }
}

/// <summary>POST /api/thanh-toan/phi-qua-han/{xeId}: tạo đơn chờ cho số tiền nợ phí quá hạn hiện tại.</summary>
public class TaoDonPhiQuaHanUseCase(XemPhiQuaHanUseCase xemNo, TaoHoaDonChoDon taoHoaDon, IClock clock)
{
    public async Task<DonThanhToanDto> ThucHienAsync(int taiKhoanId, int xeId, CancellationToken ct = default)
    {
        var no = await xemNo.ThucHienAsync(taiKhoanId, xeId, ct)
                 ?? throw new LoiNghiepVu(LoaiLoi.XungDot, "KHONG_CON_NO", "Xe không còn nợ phí quá hạn.");
        var don = DonThanhToan.Tao(taiKhoanId, LoaiDon.PhiQuaHan, xeId, null, no.LuotGuiId, no.SoTienConNo,
                                   $"Phí quá hạn {no.SoNgayConNo} ngày", clock.BayGio);
        return await taoHoaDon.ThucHienAsync(don, ct);
    }
}

/// <summary>GET /api/thanh-toan/don/{maDon}: trang QR hỏi trạng thái đơn.</summary>
public class XemDonThanhToanUseCase(DonCuaToi donCuaToi)
{
    public async Task<DonThanhToanDto> ThucHienAsync(int taiKhoanId, string maDon, CancellationToken ct = default) =>
        DonThanhToanDto.Tu(await donCuaToi.LayAsync(taiKhoanId, maDon, ct));
}

/// <summary>POST /api/thanh-toan/don/{maDon}/huy: khách bấm Huỷ trên màn QR.</summary>
public class HuyDonThanhToanUseCase(DonCuaToi donCuaToi, IDonThanhToanRepository repo, IClock clock)
{
    public async Task<DonThanhToanDto> ThucHienAsync(int taiKhoanId, string maDon, CancellationToken ct = default)
    {
        var d = await donCuaToi.LayAsync(taiKhoanId, maDon, ct);
        d.Huy(clock.BayGio);
        await repo.LuuAsync(ct);
        return DonThanhToanDto.Tu(d);
    }
}

/// <summary>
/// POST /api/thanh-toan/don/{maDon}/gia-lap-quet: chỉ CHỦ ĐƠN bấm được. Nhà xe nhờ cổng giả "trả tiền"; cổng gọi callback
/// (NhanCallbackThanhToanUseCase) rồi mới trả lời, nên đọc lại đơn là thấy ngay kết quả.
/// </summary>
public class GiaLapQuetQrUseCase(DonCuaToi donCuaToi, IDonThanhToanRepository repo, ICongThanhToan cong)
{
    public async Task<DonThanhToanDto> ThucHienAsync(int taiKhoanId, string maDon, CancellationToken ct = default)
    {
        var d = await donCuaToi.LayAsync(taiKhoanId, maDon, ct);
        if (d.TrangThai != TrangThaiDon.Cho)
            return DonThanhToanDto.Tu(d); // đã xong / hết hạn / đã huỷ: trang QR hiện đúng trạng thái
        if (d.MaHoaDon is null)
            throw new LoiNghiepVu(LoaiLoi.XungDot, "DON_CHUA_CO_HOA_DON", "Đơn chưa có hoá đơn ở cổng thanh toán.");
        await cong.NguoiDungTraAsync(d.MaDon, d.SoTienDong, d.MaHoaDon, ct);
        await repo.TaiLaiAsync(d, ct);
        return DonThanhToanDto.Tu(d);
    }
}

/// <summary>
/// POST /api/thanh-toan/callback (không cần đăng nhập, như ngân hàng gọi về): chỉ tin khi chữ ký HMAC đúng.
/// Kiểm tra: chữ ký → đơn có thật → số tiền đúng bằng đơn → đơn còn hạn → giành quyền xử lý (chống gọi lặp) → kích hoạt.
/// Kích hoạt bị từ chối (vừa hết chỗ, giá vừa đổi, nợ đã đổi...) thì đơn THAT_BAI và coi như đã hoàn tiền (giả lập).
/// </summary>
public class NhanCallbackThanhToanUseCase(
    IDonThanhToanRepository repo, KhoaThanhToan khoa, IXeRepository xeRepo, IGoiChoRepository goiRepo,
    IDangKyChoStore dangKy, XemPhiQuaHanUseCase xemNo, IPhiQuaHanStore phi, IClock clock, IPhatSuKien? phat = null)
{
    public async Task ThucHienAsync(CallbackThanhToanLenh lenh, CancellationToken ct = default)
    {
        if (!ChuKyThanhToan.KiemTra(ChuKyThanhToan.DuLieuCallback(lenh.MaDon, lenh.SoTien, lenh.MaGiaoDich, lenh.KetQua), lenh.ChuKy, khoa.Khoa))
            throw new LoiNghiepVu(LoaiLoi.KhongCoQuyen, "CHU_KY_SAI", "Chữ ký không hợp lệ: kết quả thanh toán bị nghi giả mạo.");

        var d = await repo.TimTheoMaAsync(lenh.MaDon, ct)
                ?? throw new LoiNghiepVu(LoaiLoi.KhongTimThay, "KHONG_TIM_THAY_DON", "Không tìm thấy đơn thanh toán.");
        if (d.TrangThai == TrangThaiDon.ThanhCong) return; // cổng gọi lại lần 2: đã xử lý rồi, không kích hoạt thêm
        if (d.TrangThai != TrangThaiDon.Cho)
            throw new LoiNghiepVu(LoaiLoi.XungDot, "DON_DA_KET_THUC", "Đơn đã kết thúc (huỷ, hết hạn hoặc thất bại).");
        if (lenh.SoTien != d.SoTienDong)
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "SAI_SO_TIEN", "Số tiền thanh toán không khớp với đơn.");

        var bayGio = clock.BayGio;
        if (d.DaHetHan(bayGio))
        {
            d.ThatBai($"Đơn đã quá {DonThanhToan.PhutHetHan} phút mà chưa thanh toán.", bayGio, lenh.MaGiaoDich);
            await repo.LuuAsync(ct);
            throw new LoiNghiepVu(LoaiLoi.XungDot, "DON_HET_HAN", "Đơn đã hết hạn.");
        }
        if (lenh.KetQua != TrangThaiDon.ThanhCong)
        {
            d.ThatBai("Cổng thanh toán báo giao dịch không thành công.", bayGio, lenh.MaGiaoDich);
            await repo.LuuAsync(ct);
            return;
        }
        if (!await repo.GianhXuLyAsync(d.Id, ct)) return; // callback khác đang / đã xử lý đơn này

        try
        {
            var dangKyChoId = d.Loai == LoaiDon.MuaGoi ? await KichHoatGoiAsync(d, ct) : await GhiDaTraPhiAsync(d, ct);
            d.ThanhCong(lenh.MaGiaoDich, bayGio, dangKyChoId);
            await repo.LuuAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var lyDo = ex is LoiNghiepVu l ? l.Message : "Lỗi hệ thống khi kích hoạt.";
            d.ThatBai($"{lyDo} Tiền đã được hoàn lại (giả lập).", bayGio, lenh.MaGiaoDich);
            await repo.LuuAsync(ct);
            if (ex is not LoiNghiepVu) throw;
            return;
        }

        // Lưu xong mới báo: cổng ra đang chờ thanh toán thì mở barrier (CongRaVao nghe sự kiện này)
        if (d.Loai == LoaiDon.PhiQuaHan && phat is not null && d.LuotGuiId is int luot)
            await phat.PhatAsync(new DaTraPhiQuaHan(luot, d.XeId, d.TaiKhoanId, bayGio), ct);
    }

    private async Task<int?> KichHoatGoiAsync(DonThanhToan d, CancellationToken ct)
    {
        var xe = await xeRepo.TimAsync(d.XeId, ct)
                 ?? throw new LoiNghiepVu(LoaiLoi.KhongTimThay, "KHONG_TIM_THAY_XE", "Không tìm thấy xe.");
        var goi = await goiRepo.TimAsync(d.GoiChoId ?? 0, ct)
                  ?? throw new LoiNghiepVu(LoaiLoi.KhongTimThay, "KHONG_TIM_THAY_GOI", "Không tìm thấy gói.");
        xe.KiemTraDuocMuaGoi(d.TaiKhoanId);
        goi.KiemTraBanDuocCho(xe);
        goi.KiemTraGiaKhachThay(d.SoTien); // Admin vừa đổi giá trong lúc khách quét: không kích hoạt với giá khác
        return (await dangKy.MuaGoiAsync(d.TaiKhoanId, xe.Id, goi.Id, ct)).DangKyChoId; // sp_mua_goi: chặn hết chỗ / còn nợ
    }

    private async Task<int?> GhiDaTraPhiAsync(DonThanhToan d, CancellationToken ct)
    {
        var no = await xemNo.ThucHienAsync(d.TaiKhoanId, d.XeId, ct)
                 ?? throw new LoiNghiepVu(LoaiLoi.XungDot, "KHONG_CON_NO", "Xe không còn nợ phí quá hạn.");
        if (no.LuotGuiId != d.LuotGuiId || no.SoTienConNo != d.SoTien)
            throw new LoiNghiepVu(LoaiLoi.XungDot, "NO_DA_THAY_DOI", "Số tiền nợ đã thay đổi, vui lòng tạo đơn mới.");
        await phi.ThanhToanAsync(d.TaiKhoanId, no.LuotGuiId, ct);
        return null;
    }
}
