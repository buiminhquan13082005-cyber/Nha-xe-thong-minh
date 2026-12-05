using NhaXe.Modules.AiBienSo.Contracts;
using NhaXe.Modules.BaiXe.Domain;
using NhaXe.SharedKernel;

namespace NhaXe.Modules.BaiXe.Application;

// =====================================================================================================================
// Camera giám sát ô đỗ khu ô tô + AI PKLot (module 10):
//   1. Admin tải ảnh camera → AI khoanh các ô (trống / có xe).
//   2. Lần đầu: Admin bấm từng khung, chọn ô A1, A2... → lưu vùng vào o_do.vung_tren_anh (camera GIAM_SAT của khu).
//   3. Các lần sau: mỗi ô có vùng được ghép với khung trùng nhất (IoU) → cập nhật trạng thái ô, nguồn AI
//      (qua DatTrangThaiOUseCase.CapNhat: trạng thái thật sự đổi thì phát TrangThaiODaDoi, TimXe xử lý ô đang giữ).
//   Ô không ghép được khung nào thì GIỮ NGUYÊN trạng thái cũ (không đoán).
// =====================================================================================================================

public record KhungODoDto(int ChiSo, double X, double Y, double Rong, double Cao, bool CoXe, double DoTinCay, int? OId, string? MaO);
public record VungODto(double X, double Y, double Rong, double Cao);
/// <param name="TrangThaiAi">Trạng thái AI thấy (TRONG / CO_XE). null: ô chưa có vùng hoặc không ghép được khung nào.</param>
public record OCameraDto(int OId, string MaO, int? Hang, int? Cot, VungODto? Vung, string TrangThai, string? TrangThaiAi, double? DoTinCay, bool DaCapNhat);
public record KetQuaNhanDienODto(int KhuId, string TenKhu, int SoKhungTrong, int SoKhungCoXe, int SoOCoVung, int SoODaCapNhat,
                                 IReadOnlyList<KhungODoDto> Khung, IReadOnlyList<OCameraDto> O);

public record VungOLenh(int OId, double? X, double? Y, double? Rong, double? Cao);
/// <summary>Gán (X..Cao đủ) hoặc bỏ vùng (X null) của nhiều ô cùng lúc.</summary>
public record GanVungOLenh(IReadOnlyList<VungOLenh> DanhSach);

/// <summary>Ghép khung AI với vùng đã gán của các ô (tách riêng để unit test).</summary>
public static class GhepKhungO
{
    /// <summary>Tối thiểu trùng nhau bao nhiêu thì coi khung là của ô đó (khung AI và vùng gán thường lệch vài điểm ảnh).</summary>
    public const double NguongIou = 0.3;

    /// <summary>Mỗi ô lấy khung có IoU cao nhất (≥ NguongIou); một khung chỉ thuộc về một ô (ô trùng nhiều hơn được trước).</summary>
    public static IReadOnlyDictionary<int, int> Ghep(IReadOnlyList<KhungODo> khung, IReadOnlyList<(int OId, VungChuNhat Vung)> o)
    {
        var capDoi = new List<(int OId, int ChiSo, double Iou)>();
        foreach (var (oId, vung) in o)
            for (var i = 0; i < khung.Count; i++)
            {
                var iou = vung.Iou(new VungChuNhat(khung[i].X, khung[i].Y, khung[i].Rong, khung[i].Cao));
                if (iou >= NguongIou) capDoi.Add((oId, i, iou));
            }
        var kq = new Dictionary<int, int>();
        var daDung = new HashSet<int>();
        foreach (var c in capDoi.OrderByDescending(c => c.Iou))
            if (!kq.ContainsKey(c.OId) && daDung.Add(c.ChiSo)) kq[c.OId] = c.ChiSo;
        return kq;
    }
}

/// <summary>
/// POST /api/admin/camera-o/khu/{khuId}/nhan-dien: chạy AI trên ảnh, ghép với vùng các ô.
/// apDung = false: chỉ xem trước. apDung = true: cập nhật trạng thái các ô ghép được (nguồn AI).
/// </summary>
public class NhanDienOCameraUseCase(IPhanLoaiO ai, ICauHinhBaiQuery q, IBaiXeRepository repo, IClock clock, IPhatSuKien? phat = null)
{
    public async Task<KetQuaNhanDienODto> ThucHienAsync(int khuId, byte[]? anh, bool apDung, CancellationToken ct = default)
    {
        if (anh is not { Length: > 0 })
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "THIEU_ANH", "Chọn ảnh camera (JPEG hoặc PNG).");
        var khu = (await q.LayKhuAsync(ct)).FirstOrDefault(k => k.Id == khuId)
                  ?? throw Loi.KhongThay("KHONG_TIM_THAY_KHU", "Không tìm thấy khu.");

        var khung = await ai.NhanDienAsync(anh, ct);
        var dsO = (await q.LayOAsync(ct)).Where(o => o.KhuId == khuId).OrderBy(o => o.MaO).ToList();
        var trangThai = (await q.LayTrangThaiOAsync(ct)).ToDictionary(t => t.OId);
        var coVung = dsO.Select(o => (o.Id, Vung: VungChuNhat.TuJson(o.VungTrenAnh))).Where(x => x.Vung is not null)
                        .Select(x => (x.Id, x.Vung!)).ToList();
        var ghep = GhepKhungO.Ghep(khung, coVung);
        var oCuaKhung = ghep.ToDictionary(g => g.Value, g => g.Key);

        var bayGio = clock.BayGio;
        var ketQuaO = new List<OCameraDto>();
        foreach (var o in dsO)
        {
            var hienTai = TrangThaiO.HienThi(trangThai.GetValueOrDefault(o.Id));
            string? aiThay = null; double? diem = null; var daCapNhat = false;
            if (ghep.TryGetValue(o.Id, out var chiSo))
            {
                aiThay = khung[chiSo].CoXe ? TrangThaiOMa.CoXe : TrangThaiOMa.Trong;
                diem = khung[chiSo].DoTinCay;
                if (apDung && aiThay != hienTai)
                {
                    await DatTrangThaiOUseCase.CapNhat(repo, phat, o.Id, aiThay, NguonTrangThai.Ai, bayGio, ct);
                    hienTai = aiThay; daCapNhat = true;
                }
            }
            var v = VungChuNhat.TuJson(o.VungTrenAnh);
            ketQuaO.Add(new OCameraDto(o.Id, o.MaO, o.Hang, o.Cot, v is null ? null : new VungODto(v.X, v.Y, v.Rong, v.Cao),
                                       hienTai, aiThay, diem, daCapNhat));
        }

        var maO = dsO.ToDictionary(o => o.Id, o => o.MaO);
        var dsKhung = khung.Select((k, i) =>
        {
            int? oId = oCuaKhung.TryGetValue(i, out var id) ? id : null;
            return new KhungODoDto(i, k.X, k.Y, k.Rong, k.Cao, k.CoXe, k.DoTinCay, oId, oId is int x ? maO[x] : null);
        }).ToList();
        return new KetQuaNhanDienODto(khu.Id, khu.Ten, khung.Count(k => !k.CoXe), khung.Count(k => k.CoXe), coVung.Count,
                                      ketQuaO.Count(o => o.DaCapNhat), dsKhung, ketQuaO);
    }
}

/// <summary>
/// PUT /api/admin/camera-o/khu/{khuId}/vung: lưu vị trí các ô trên ảnh camera. Vùng gắn với camera GIAM_SAT của khu;
/// khu chưa có camera giám sát thì tạo một camera (nguồn "tai-anh-len": ảnh do Admin tải lên, chưa nối camera thật).
/// </summary>
public class GanVungOUseCase(IBaiXeRepository repo, ICauHinhBaiQuery q)
{
    public async Task<int> ThucHienAsync(int khuId, GanVungOLenh lenh, CancellationToken ct = default)
    {
        var khu = await repo.TimKhuAsync(khuId, ct) ?? throw Loi.KhongThay("KHONG_TIM_THAY_KHU", "Không tìm thấy khu.");
        if (lenh.DanhSach is not { Count: > 0 }) return 0;

        var camId = (await q.LayCameraAsync(ct)).Where(c => c.KhuId == khuId && c.VaiTro == VaiTroCamera.GiamSat)
                                                .OrderBy(c => c.Id).Select(c => (int?)c.Id).FirstOrDefault();
        Camera camera;
        if (camId is int id) camera = await repo.TimCameraAsync(id, ct) ?? throw Loi.KhongThay("KHONG_TIM_THAY_CAMERA", "Không tìm thấy camera.");
        else
        {
            var ten = $"Giám sát ô {khu.Ten}";
            if (ten.Length > 50) ten = ten[..50];
            if (await repo.TrungTenCameraAsync(ten, null, ct)) ten = $"{(ten.Length > 40 ? ten[..40] : ten)} #{khuId}";
            camera = Camera.Tao(khuId, ten, "tai-anh-len", true);
            camera.DatVaiTro(VaiTroCamera.GiamSat);
            repo.Them(camera);
            await repo.LuuAsync(ct); // cần Id camera trước khi gán cho ô
        }

        var soO = 0;
        foreach (var v in lenh.DanhSach.DistinctBy(v => v.OId))
        {
            var o = await repo.TimOAsync(v.OId, ct) ?? throw Loi.KhongThay("KHONG_TIM_THAY_O", "Không tìm thấy ô.");
            if (o.KhuId != khuId) throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "O_KHAC_KHU", $"Ô {o.MaO} không thuộc khu này.");
            if (v.X is null) o.BoVungTrenAnh();
            else o.DatVungTrenAnh(camera, VungChuNhat.Tao(v.X.Value, v.Y ?? -1, v.Rong ?? 0, v.Cao ?? 0));
            soO++;
        }
        await repo.LuuAsync(ct);
        return soO;
    }
}

/// <summary>GET /api/admin/camera-o/khu/{khuId}: các ô của khu kèm vùng đã gán và trạng thái hiện tại (mở trang lần đầu).</summary>
public class XemVungOUseCase(ICauHinhBaiQuery q)
{
    public async Task<IReadOnlyList<OCameraDto>> ThucHienAsync(int khuId, CancellationToken ct = default)
    {
        if ((await q.LayKhuAsync(ct)).All(k => k.Id != khuId)) throw Loi.KhongThay("KHONG_TIM_THAY_KHU", "Không tìm thấy khu.");
        var trangThai = (await q.LayTrangThaiOAsync(ct)).ToDictionary(t => t.OId);
        return (await q.LayOAsync(ct)).Where(o => o.KhuId == khuId).OrderBy(o => o.MaO).Select(o =>
        {
            var v = VungChuNhat.TuJson(o.VungTrenAnh);
            return new OCameraDto(o.Id, o.MaO, o.Hang, o.Cot, v is null ? null : new VungODto(v.X, v.Y, v.Rong, v.Cao),
                                  TrangThaiO.HienThi(trangThai.GetValueOrDefault(o.Id)), null, null, false);
        }).ToList();
    }
}
