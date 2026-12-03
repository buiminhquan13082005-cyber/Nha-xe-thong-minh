using System.Text.RegularExpressions;
using NhaXe.SharedKernel;

namespace NhaXe.Modules.CongRaVao.Application;

/// <summary>Một cặp nhãn AI đọc và nhãn đúng do Admin xác nhận.</summary>
public class MauBienSoHuanLuyen
{
    public int Id { get; set; }
    public string AnhKhoa { get; set; } = "";
    public string BienSoAiDoc { get; set; } = "";
    public decimal DoTinCay { get; set; }
    public string BienSoDung { get; set; } = "";
    public int AdminId { get; set; }
    public int? LuotGuiId { get; set; }
    public string Cong { get; set; } = "VAO";
    public DateTime TaoLuc { get; set; }
}

public interface IHuanLuyenBienSoRepository
{
    Task ThemAsync(MauBienSoHuanLuyen mau, CancellationToken ct);
    Task<IReadOnlyList<MauBienSoHuanLuyen>> LayTatCaAsync(CancellationToken ct);
}

public static class QuyTacHuanLuyenBienSo
{
    private static readonly Regex DinhDang = new(@"\A[0-9]{2}[A-ZĐ]{1,2}[0-9]?[0-9]{4,5}\z", RegexOptions.Compiled);

    public static string ChuanHoa(string? bienSo)
    {
        var value = Regex.Replace((bienSo ?? "").ToUpperInvariant(), @"[\s.\-]", "");
        if (!DinhDang.IsMatch(value))
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "BIEN_SO_HUAN_LUYEN_SAI", "Biển số phải đúng định dạng biển xe Việt Nam.");
        return value;
    }

    public static void KiemTraAnh(byte[]? anh, string? contentType)
    {
        if (anh is null || anh.Length == 0 || anh.Length > 5 * 1024 * 1024)
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "ANH_HUAN_LUYEN_SAI_KICH_THUOC", "Ảnh phải có dữ liệu và không quá 5 MB.");
        var png = anh.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        var jpg = anh.Length >= 3 && anh[0] == 255 && anh[1] == 216 && anh[2] == 255;
        if (!(contentType == "image/png" && png || contentType == "image/jpeg" && jpg))
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "ANH_HUAN_LUYEN_SAI_DINH_DANG", "Chỉ nhận ảnh JPEG hoặc PNG đúng định dạng.");
    }
}

/// <summary>Lưu một mẫu khi Admin sửa biển AI đọc tại cổng; không chặn thao tác mở cổng nếu lưu dataset lỗi ở phía UI.</summary>
public class LuuDuLieuHuanLuyenBienSoUseCase(IHuanLuyenBienSoRepository repo, IKhoAnhCong khoAnh, IClock clock)
{
    public async Task ThucHienAsync(int adminId, string? bienSoAiDoc, decimal? doTinCay, string? bienSoDung,
        byte[]? anh, string? contentType, int? luotGuiId, string cong, CancellationToken ct = default)
    {
        if (adminId <= 0) throw new LoiNghiepVu(LoaiLoi.KhongCoQuyen, "ADMIN_SAI", "Không xác định được Admin đang thao tác.");
        var ai = QuyTacHuanLuyenBienSo.ChuanHoa(bienSoAiDoc);
        var dung = QuyTacHuanLuyenBienSo.ChuanHoa(bienSoDung);
        if (ai == dung)
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "BIEN_SO_KHONG_THAY_DOI", "Biển số Admin xác nhận phải khác kết quả AI đọc.");
        if (doTinCay is null || doTinCay < 0 || doTinCay > 1)
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "DO_TIN_CAY_SAI", "Độ tin cậy AI phải nằm trong khoảng 0 đến 1.");
        if (cong is not ("VAO" or "RA"))
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "CONG_SAI", "Cổng chỉ được là VAO hoặc RA.");
        QuyTacHuanLuyenBienSo.KiemTraAnh(anh, contentType);

        var khoa = await khoAnh.LuuAsync(anh!, contentType!, clock.BayGio, ct);
        await repo.ThemAsync(new MauBienSoHuanLuyen
        {
            AnhKhoa = khoa,
            BienSoAiDoc = ai,
            DoTinCay = doTinCay.Value,
            BienSoDung = dung,
            AdminId = adminId,
            LuotGuiId = luotGuiId,
            Cong = cong,
            TaoLuc = clock.BayGio
        }, ct);
    }
}

public class XuatDuLieuHuanLuyenBienSoUseCase(IHuanLuyenBienSoRepository repo)
{
    public Task<IReadOnlyList<MauBienSoHuanLuyen>> ThucHienAsync(CancellationToken ct = default) => repo.LayTatCaAsync(ct);
}
