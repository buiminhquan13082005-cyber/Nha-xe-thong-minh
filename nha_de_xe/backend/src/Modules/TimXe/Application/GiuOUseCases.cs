using Microsoft.Extensions.Logging;
using NhaXe.Modules.BaiXe.Contracts;
using NhaXe.Modules.CongRaVao.Contracts;
using NhaXe.Modules.GoiCho.Contracts;
using NhaXe.Modules.ThongBao.Contracts;
using NhaXe.Modules.TimXe.Domain;
using NhaXe.SharedKernel;

namespace NhaXe.Modules.TimXe.Application;

// Sơ đồ TỪNG Ô khu ô tô (V018). Ba trạng thái trên sơ đồ: TRONG, CO_XE (lưu ở trang_thai_o của BaiXe) và DANG_DO
// (TÍNH RA: ô đang được giữ trong giu_o của TimXe). Không trả biển số; "cuaToi" chỉ đúng với xe của người đang xem.

public static class TrangThaiOSoDo
{
    public const string Trong = "TRONG";
    public const string CoXe = "CO_XE";
    public const string DangDo = "DANG_DO";
}

/// <param name="CuaToi">Ô đang giữ cho xe của mình, hoặc ô xe của mình đang đỗ.</param>
/// <param name="GiuDenLuc">Ô DANG_DO: giờ hết giữ.</param>
public record OTrenSoDoDto(int Id, string MaO, int Hang, int Cot, string TrangThai, bool CuaToi, DateTime? GiuDenLuc);
public record SoDoOKhuDto(DateTime BayGio, int KhuId, string Ten, string? MaSoDo, IReadOnlyList<OTrenSoDoDto> O);
public record DaDoOLenh(int OId);

/// <summary>
/// Giữ một ô cho ô tô vừa được camera hướng VÀO ghi vào khu. Khu chưa chia ô (không có ô nào) thì thôi.
/// Xe đang được giữ ô ở khu khác (đi sang khu khác) thì huỷ ô cũ, giữ ô mới.
/// </summary>
public class GiuOChoXe(IBaiXeModule baiXe, IGiuORepository repo, ICauHinhTimXe cauHinh, IGoiChoModule goiCho,
                       IThongBaoModule thongBao, ILogger<GiuOChoXe>? log = null)
{
    public async Task<GiuO?> ThucHienAsync(int luotGuiId, int xeId, string bienSo, int khuId, string tenKhu, DateTime bayGio, CancellationToken ct)
    {
        var cu = await repo.TimDangGiuCuaLuotAsync(luotGuiId, ct);
        if (cu is not null && cu.KhuId == khuId && cu.ConGiu(bayGio)) return cu; // camera đọc lại: giữ nguyên
        cu?.Huy(bayGio);

        var o = await baiXe.LayOCuaKhuAsync(khuId, ct);
        if (o.Count == 0) { if (cu is not null) await repo.LuuAsync(ct); return null; }
        var dangGiu = (await repo.LayDangGiuCuaKhuAsync(khuId, ct)).Where(g => g.LuotGuiId != luotGuiId).Select(g => g.OId).ToHashSet();
        var chon = QuyTacO.ChonO(o.Select(x => new QuyTacO.UngVienO(x.Id, x.MaO, x.Hang, x.Cot, x.TrangThai == TrangThaiOCongKhai.Trong)), dangGiu);
        if (chon is null) { if (cu is not null) await repo.LuuAsync(ct); return null; } // khu hết ô trống theo camera: chỉ giữ mức khu

        var phut = await cauHinh.LayAsync(KhoaCauHinh.PhutGiu, 5, ct);
        var g = GiuO.Tao(chon.Id, khuId, luotGuiId, bayGio, phut);
        repo.Them(g);
        await repo.LuuAsync(ct); // hai xe cùng lúc chọn một ô: chỉ mục UX_giu_o_o_dang_giu chặn bản sau (camera vẫn ghi khu bình thường)
        try
        {
            await thongBao.GuiNhieuAsync(await goiCho.LayNguoiDungXeAsync(xeId, ct), LoaiThongBao.Khu,
                $"Xe {bienSo}: mời đỗ vào ô {chon.MaO} ({tenKhu}). Ô được giữ cho bạn {phut} phút, đỗ xong bấm \"Tôi đã đỗ ở {chon.MaO}\".",
                new DichThongBao(HanhDongThongBao.XemOKhu, khuId), ct);
        }
        catch (Exception e) when (e is not OperationCanceledException) { log?.LogWarning(e, "Báo ô được giữ lỗi"); }
        return g;
    }

    /// <summary>Xe ra khỏi khu (camera hướng RA) hoặc ra cổng: huỷ ô đang giữ.</summary>
    public async Task HuyCuaLuotAsync(int luotGuiId, DateTime bayGio, CancellationToken ct)
    {
        var g = await repo.TimDangGiuCuaLuotAsync(luotGuiId, ct);
        if (g is null) return;
        g.Huy(bayGio);
        await repo.LuuAsync(ct);
    }
}

/// <summary>
/// Nghe TrangThaiODaDoi của BaiXe (PKLot / Admin báo ô có xe):
/// 1. Ô đó đang giữ cho xe nào → xe đó đã đỗ đúng ô (DA_DO).
/// 2. Không, nhưng khu đang giữ ô cho xe khác → ĐOÁN xe được giữ sớm nhất đã đỗ nhầm vào ô này (DO_O_KHAC), báo người dùng
///    để họ sửa nếu sai. PKLot không đọc biển nên đây chỉ là đoán.
/// Người dùng tự báo (nguồn USER) thì bỏ qua: use case xác nhận đã xử lý giữ ô rồi.
/// </summary>
public class NgheTrangThaiO(IGiuORepository repo, ICongRaVaoModule cong, IGoiChoModule goiCho, IBaiXeModule baiXe,
                            IThongBaoModule thongBao, IClock clock, ILogger<NgheTrangThaiO>? log = null) : INghe<TrangThaiODaDoi>
{
    public async Task XuLyAsync(TrangThaiODaDoi e, CancellationToken ct)
    {
        if (e.TrangThai != TrangThaiOCongKhai.CoXe || e.Nguon == NguonTrangThaiCongKhai.NguoiDung) return;
        var bayGio = clock.BayGio;
        var dangGiu = (await repo.LayDangGiuCuaKhuAsync(e.KhuId, ct)).Where(g => g.ConGiu(bayGio)).ToList();
        var g = dangGiu.FirstOrDefault(x => x.OId == e.OId) ?? dangGiu.OrderBy(x => x.BatDauLuc).ThenBy(x => x.Id).FirstOrDefault();
        if (g is null) return;
        var oGiu = g.OId;
        var khac = g.DaDo(e.OId, bayGio);
        await repo.LuuAsync(ct);

        try
        {
            var luot = (await cong.LayLuotGuiDangMoAsync(ct)).FirstOrDefault(l => l.LuotGuiId == g.LuotGuiId);
            if (luot is null) return;
            var bien = (await goiCho.LayTinhTrangXeAsync(new[] { luot.XeId }, ct)).GetValueOrDefault(luot.XeId)?.BienSo ?? "";
            var o = await baiXe.LayOCuaKhuAsync(e.KhuId, ct);
            string Ma(int id) => o.FirstOrDefault(x => x.Id == id)?.MaO ?? $"#{id}";
            var noiDung = khac
                ? $"Xe {bien}: camera thấy ô {Ma(e.OId)} vừa có xe trong khi ô {Ma(oGiu)} vẫn trống, hệ thống đoán bạn đã đỗ ở {Ma(e.OId)}. "
                  + "Nếu sai, mở sơ đồ khu và chọn đúng ô bạn đỗ."
                : $"Xe {bien}: đã đỗ vào ô {Ma(e.OId)}.";
            await thongBao.GuiNhieuAsync(await goiCho.LayNguoiDungXeAsync(luot.XeId, ct), LoaiThongBao.Khu, noiDung,
                new DichThongBao(HanhDongThongBao.XemOKhu, e.KhuId), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { log?.LogWarning(ex, "Báo đã đỗ ô lỗi"); }
    }
}

/// <summary>Các lượt gửi đang mở của những xe tài khoản được dùng.</summary>
internal static class LuotCuaToi
{
    public static async Task<IReadOnlyList<LuotGuiDangMo>> LayAsync(IGoiChoModule goiCho, ICongRaVaoModule cong, int taiKhoanId, CancellationToken ct)
    {
        var xe = await goiCho.LayXeDuocDungAsync(taiKhoanId, ct);
        if (xe.Count == 0) return Array.Empty<LuotGuiDangMo>();
        return (await cong.LayLuotGuiDangMoCuaXeAsync(xe.Select(x => x.XeId).ToList(), ct)).Values.ToList();
    }
}

/// <summary>
/// GET /api/khu/{khuId}/o: sơ đồ từng ô của một khu. taiKhoanId null (Admin): không đánh dấu ô của ai.
/// Người dùng chỉ xem được khu đang dùng.
/// </summary>
public class LaySoDoOKhuUseCase(IBaiXeModule baiXe, IGiuORepository repo, IGoiChoModule goiCho, ICongRaVaoModule cong, IClock clock)
{
    public async Task<SoDoOKhuDto> ThucHienAsync(int khuId, int? taiKhoanId, CancellationToken ct = default)
    {
        var khu = (await baiXe.LayKhuAsync(ct)).FirstOrDefault(k => k.Id == khuId);
        if (khu is null || (taiKhoanId is not null && !khu.DangDung))
            throw new LoiNghiepVu(LoaiLoi.KhongTimThay, "KHONG_TIM_THAY_KHU", "Không tìm thấy khu.");
        var bayGio = clock.BayGio;
        var o = await baiXe.LayOCuaKhuAsync(khuId, ct);
        var giu = (await repo.LayDangGiuCuaKhuAsync(khuId, ct)).Where(g => g.ConGiu(bayGio)).GroupBy(g => g.OId).ToDictionary(g => g.Key, g => g.First());

        var luotCuaToi = new HashSet<int>();
        var oDoCuaToi = new HashSet<int>();
        if (taiKhoanId is int tk)
        {
            luotCuaToi = (await LuotCuaToi.LayAsync(goiCho, cong, tk, ct)).Select(l => l.LuotGuiId).ToHashSet();
            foreach (var g in (await repo.LayGanNhatAsync(luotCuaToi, ct)).Values)
                if (g.KhuId == khuId && g.ODangDo is int od) oDoCuaToi.Add(od);
        }

        var viTri = QuyTacO.ViTriVe(o.Select(x => new QuyTacO.UngVienO(x.Id, x.MaO, x.Hang, x.Cot, x.TrangThai == TrangThaiOCongKhai.Trong)));
        var ds = o.Select(x =>
        {
            var (h, c) = viTri[x.Id];
            var g = giu.GetValueOrDefault(x.Id);
            // Ô có xe thắng ô đang giữ (camera đã thấy xe đỗ; tác vụ nghe sự kiện sẽ kết thúc giữ ngay sau đó)
            if (x.TrangThai == TrangThaiOCongKhai.CoXe)
                return new OTrenSoDoDto(x.Id, x.MaO, h, c, TrangThaiOSoDo.CoXe, oDoCuaToi.Contains(x.Id), null);
            if (g is not null)
                return new OTrenSoDoDto(x.Id, x.MaO, h, c, TrangThaiOSoDo.DangDo, luotCuaToi.Contains(g.LuotGuiId), g.HetHanLuc);
            return new OTrenSoDoDto(x.Id, x.MaO, h, c, TrangThaiOSoDo.Trong, false, null);
        }).OrderBy(x => x.Hang).ThenBy(x => x.Cot).ToList();
        return new SoDoOKhuDto(bayGio, khu.Id, khu.Ten, khu.MaSoDo, ds);
    }
}

/// <summary>
/// "Tôi đã đỗ ở ô X" (POST /api/tim-xe/da-do-o). Xe của mình đang được giữ ô trong khu đó → kết thúc giữ (đúng ô: DA_DO,
/// ô khác: DO_O_KHAC). Hệ thống đã đoán ô (giữ đã kết thúc) → sửa lại ô theo người dùng. Ô thành CO_XE (nguồn USER).
/// Ô đang giữ cho xe khác thì không nhận.
/// </summary>
public class XacNhanDaDoOUseCase(IBaiXeModule baiXe, IGiuORepository repo, IGoiChoModule goiCho, ICongRaVaoModule cong, IClock clock)
{
    public async Task<string> ThucHienAsync(int taiKhoanId, int oId, CancellationToken ct = default)
    {
        var o = await baiXe.LayOAsync(oId, ct) ?? throw new LoiNghiepVu(LoaiLoi.KhongTimThay, "KHONG_TIM_THAY_O", "Không tìm thấy ô.");
        var bayGio = clock.BayGio;
        var luot = await LuotCuaToi.LayAsync(goiCho, cong, taiKhoanId, ct);
        if (luot.Count == 0) throw new LoiNghiepVu(LoaiLoi.XungDot, "XE_KHONG_TRONG_BAI", "Xe của bạn không ở trong bãi.");
        var ids = luot.Select(l => l.LuotGuiId).ToHashSet();

        var dangGiuKhu = (await repo.LayDangGiuCuaKhuAsync(o.KhuId, ct)).Where(g => g.ConGiu(bayGio)).ToList();
        if (dangGiuKhu.Any(g => g.OId == oId && !ids.Contains(g.LuotGuiId)))
            throw new LoiNghiepVu(LoaiLoi.XungDot, "O_DANG_GIU_CHO_XE_KHAC", $"Ô {o.MaO} đang giữ cho xe khác. Kiểm tra lại mã ô bạn đỗ.");

        var cuaToi = dangGiuKhu.Where(g => ids.Contains(g.LuotGuiId)).OrderByDescending(g => g.BatDauLuc).FirstOrDefault();
        if (cuaToi is not null) cuaToi.DaDo(oId, bayGio);
        else
        {
            var ganNhat = (await repo.LayGanNhatAsync(ids, ct)).Values.Where(g => g.KhuId == o.KhuId && g.ODangDo is not null)
                .OrderByDescending(g => g.BatDauLuc).FirstOrDefault();
            if (ganNhat is not null) ganNhat.SuaODaDo(oId);
            else if (!luot.Any(l => l.ViTriKhuId == o.KhuId))
                throw new LoiNghiepVu(LoaiLoi.XungDot, "XE_KHONG_O_KHU", "Xe của bạn chưa được ghi ở khu này, chưa xác nhận ô được.");
        }
        await repo.LuuAsync(ct);
        await baiXe.NguoiDungBaoDaDoAsync(oId, ct);
        return $"Đã ghi xe của bạn đỗ ở ô {o.MaO}.";
    }
}
