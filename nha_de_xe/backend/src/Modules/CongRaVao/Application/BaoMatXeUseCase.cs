using NhaXe.Modules.GoiCho.Contracts;
using NhaXe.Modules.TaiKhoan.Contracts;
using NhaXe.Modules.ThongBao.Contracts;
using NhaXe.SharedKernel;

namespace NhaXe.Modules.CongRaVao.Application;

public record BaoMatXeLenh(string? LyDo);

public static class TrangThaiBaoMat
{
    public const string ChoXuLy = "CHO_XU_LY";
    public const string DaXuLy = "DA_XU_LY";
}

/// <summary>
/// Một lần khách báo mất xe / báo sai lượt gửi (bảng bao_mat_xe, V023). Lưu lại để Admin có danh sách theo dõi
/// vụ nào chưa xử lý, ai xử lý, ghi chú gì. Mỗi lượt gửi chỉ có tối đa 1 báo cáo đang chờ (chỉ mục có lọc trong DB).
/// </summary>
public class BaoMatXe
{
    public int Id { get; set; }
    public int LuotGuiId { get; set; }
    public int XeId { get; set; }
    public string BienSo { get; set; } = "";
    public int TaiKhoanId { get; set; }
    public string LyDo { get; set; } = "";
    public string TrangThai { get; set; } = TrangThaiBaoMat.ChoXuLy;
    public DateTime TaoLuc { get; set; }
    public int? AdminXuLyId { get; set; }
    public DateTime? XuLyLuc { get; set; }
    public string? GhiChuXuLy { get; set; }

    public void DanhDauDaXuLy(int adminId, string? ghiChu, DateTime luc)
    {
        if (TrangThai == TrangThaiBaoMat.DaXuLy)
            throw new LoiNghiepVu(LoaiLoi.XungDot, "BAO_MAT_DA_XU_LY", "Báo cáo này đã được xử lý rồi.");
        var gc = string.IsNullOrWhiteSpace(ghiChu) ? null : ghiChu.Trim();
        if (gc is { Length: > 255 })
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "GHI_CHU_QUA_DAI", "Ghi chú tối đa 255 ký tự.");
        TrangThai = TrangThaiBaoMat.DaXuLy;
        AdminXuLyId = adminId;
        XuLyLuc = luc;
        GhiChuXuLy = gc;
    }
}

public interface IBaoMatXeRepository
{
    Task<bool> CoBaoCaoChoXuLyAsync(int luotGuiId, CancellationToken ct);
    /// <summary>Trong các lượt cho trước, lượt nào đang có báo cáo chờ xử lý.</summary>
    Task<IReadOnlyList<int>> LayLuotDangBaoAsync(IReadOnlyCollection<int> luotGuiIds, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<int>>(Array.Empty<int>());
    /// <summary>Số lần tài khoản đã báo kể từ tuLuc (để giới hạn số lần báo trong 24 giờ).</summary>
    Task<int> DemCuaTaiKhoanTuLucAsync(int taiKhoanId, DateTime tuLuc, CancellationToken ct);
    Task<int> DemChoXuLyAsync(CancellationToken ct);
    Task<BaoMatXe?> TimAsync(int id, CancellationToken ct);
    /// <summary>Mới nhất trước. trangThai null = tất cả.</summary>
    Task<IReadOnlyList<BaoMatXe>> LayDanhSachAsync(string? trangThai, int soDong, CancellationToken ct);
    void Them(BaoMatXe baoCao);
    Task LuuAsync(CancellationToken ct);
}

/// <summary>
/// Khách chủ động báo mất xe / báo sai từ lịch sử 30 lượt gần nhất.
/// Chống bấm lặp: một lượt đang chờ Admin xử lý thì không báo lại được, và mỗi tài khoản tối đa SoLanToiDaMoi24Gio lần / 24 giờ
/// (trước đây bấm bao nhiêu lần thì mọi Admin nhận bấy nhiêu thông báo).
/// </summary>
public class BaoMatXeUseCase(ICongQuery cong, IGoiChoModule goiCho, IThongBaoModule thongBao, IBaoMatXeRepository baoCao, IClock clock)
{
    public const int SoLanToiDaMoi24Gio = 5;

    public async Task ThucHienAsync(int taiKhoanId, int luotGuiId, BaoMatXeLenh lenh, CancellationToken ct = default)
    {
        var xe = await goiCho.LayXeDuocDungAsync(taiKhoanId, ct);
        var xeIds = xe.Select(x => x.XeId).Distinct().ToArray();
        if (xeIds.Length == 0)
            throw new LoiNghiepVu(LoaiLoi.KhongTimThay, "KHONG_TIM_THAY_LUOT", "Không tìm thấy lượt gửi gần đây.");

        var luot = (await cong.LayLuotCuaXeAsync(xeIds, 30, ct)).FirstOrDefault(x => x.Id == luotGuiId);
        if (luot is null)
            throw new LoiNghiepVu(LoaiLoi.KhongTimThay, "KHONG_TIM_THAY_LUOT", "Chỉ có thể báo mất hoặc báo sai với 30 lượt gửi gần nhất của xe bạn được quyền sử dụng.");

        var lyDo = string.IsNullOrWhiteSpace(lenh.LyDo) ? "Người dùng báo mất xe hoặc lượt ra vào sai." : lenh.LyDo.Trim();
        if (lyDo.Length > 255)
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "LY_DO_QUA_DAI", "Lý do tối đa 255 ký tự.");

        if (await baoCao.CoBaoCaoChoXuLyAsync(luot.Id, ct))
            throw LoiDaBao();
        var bayGio = clock.BayGio;
        if (await baoCao.DemCuaTaiKhoanTuLucAsync(taiKhoanId, bayGio.AddHours(-24), ct) >= SoLanToiDaMoi24Gio)
            throw new LoiNghiepVu(LoaiLoi.QuaNhieuLan, "BAO_MAT_QUA_NHIEU",
                $"Bạn đã báo {SoLanToiDaMoi24Gio} lần trong 24 giờ qua. Nếu khẩn cấp, hãy liên hệ trực tiếp nhân viên bãi xe.");

        var ttXe = xe.First(x => x.XeId == luot.XeId);
        var bc = new BaoMatXe
        {
            LuotGuiId = luot.Id, XeId = luot.XeId, BienSo = ttXe.BienSo, TaiKhoanId = taiKhoanId, LyDo = lyDo, TaoLuc = bayGio,
        };
        baoCao.Them(bc);
        await baoCao.LuuAsync(ct); // lưu trước: gửi thông báo lỗi thì báo cáo vẫn nằm trong danh sách của Admin

        await thongBao.GuiChoMoiAdminAsync(LoaiThongBao.NghiMat,
            $"Tài khoản #{taiKhoanId} báo mất xe / báo sai lượt gửi {ttXe.BienSo}. Lượt #{luot.Id}. Lý do: {lyDo}",
            new DichThongBao(HanhDongThongBao.XuLyCongRa, luot.Id), ct);
    }

    public static LoiNghiepVu LoiDaBao() => new(LoaiLoi.XungDot, "DA_BAO_MAT",
        "Lượt gửi này đã được báo và Admin đang kiểm tra. Bạn không cần báo lại.");
}

/// <summary>Một dòng trong danh sách báo mất xe của Admin, kèm tên và số điện thoại người báo để liên hệ.</summary>
public record BaoMatXeDto(int Id, int LuotGuiId, int XeId, string BienSo, int TaiKhoanId, string NguoiBao, string SdtNguoiBao,
    string LyDo, string TrangThai, DateTime TaoLuc, string? AdminXuLy, DateTime? XuLyLuc, string? GhiChuXuLy);

public record XuLyBaoMatXeLenh(string? GhiChu);

/// <summary>GET /api/admin/bao-mat-xe?trangThai=CHO_XU_LY|DA_XU_LY: 200 báo cáo mới nhất.</summary>
public class DanhSachBaoMatXeUseCase(IBaoMatXeRepository repo, ITaiKhoanModule taiKhoan)
{
    public async Task<IReadOnlyList<BaoMatXeDto>> ThucHienAsync(string? trangThai, CancellationToken ct = default)
    {
        if (trangThai is not null and not (TrangThaiBaoMat.ChoXuLy or TrangThaiBaoMat.DaXuLy))
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "TRANG_THAI_SAI", "Trạng thái chỉ là CHO_XU_LY hoặc DA_XU_LY.");
        return await TaoDtoAsync(await repo.LayDanhSachAsync(trangThai, 200, ct), taiKhoan, ct);
    }

    internal static async Task<IReadOnlyList<BaoMatXeDto>> TaoDtoAsync(IReadOnlyList<BaoMatXe> ds, ITaiKhoanModule taiKhoan, CancellationToken ct)
    {
        var ids = ds.Select(x => x.TaiKhoanId).Concat(ds.Where(x => x.AdminXuLyId.HasValue).Select(x => x.AdminXuLyId!.Value)).Distinct().ToList();
        var lh = ids.Count == 0 ? new Dictionary<int, ThongTinLienHe>() : await taiKhoan.LayLienHeAsync(ids, ct);
        return ds.Select(x => new BaoMatXeDto(x.Id, x.LuotGuiId, x.XeId, x.BienSo, x.TaiKhoanId,
                lh.GetValueOrDefault(x.TaiKhoanId)?.HoTen ?? $"Tài khoản #{x.TaiKhoanId}", lh.GetValueOrDefault(x.TaiKhoanId)?.Sdt ?? "",
                x.LyDo, x.TrangThai, x.TaoLuc,
                x.AdminXuLyId is int a ? lh.GetValueOrDefault(a)?.HoTen ?? $"Admin #{a}" : null, x.XuLyLuc, x.GhiChuXuLy))
            .ToList();
    }
}

/// <summary>PUT /api/admin/bao-mat-xe/{id}/xu-ly: Admin đánh dấu đã xử lý, kèm ghi chú (đã gọi khách, xe vẫn trong bãi...).</summary>
public class XuLyBaoMatXeUseCase(IBaoMatXeRepository repo, ITaiKhoanModule taiKhoan, IClock clock)
{
    public async Task<BaoMatXeDto> ThucHienAsync(int adminId, int id, XuLyBaoMatXeLenh lenh, CancellationToken ct = default)
    {
        var bc = await repo.TimAsync(id, ct)
                 ?? throw new LoiNghiepVu(LoaiLoi.KhongTimThay, "KHONG_TIM_THAY_BAO_MAT", "Không tìm thấy báo cáo mất xe.");
        bc.DanhDauDaXuLy(adminId, lenh.GhiChu, clock.BayGio);
        await repo.LuuAsync(ct);
        return (await DanhSachBaoMatXeUseCase.TaoDtoAsync([bc], taiKhoan, ct))[0];
    }
}

/// <summary>Số báo cáo đang chờ: số đỏ cạnh mục "Báo mất xe" trên menu Admin.</summary>
public class DemBaoMatChoXuLyUseCase(IBaoMatXeRepository repo)
{
    public Task<int> ThucHienAsync(CancellationToken ct = default) => repo.DemChoXuLyAsync(ct);
}
