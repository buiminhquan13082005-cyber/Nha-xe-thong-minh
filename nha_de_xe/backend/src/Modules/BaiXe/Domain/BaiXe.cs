using System.Text.RegularExpressions;
using NhaXe.SharedKernel;

namespace NhaXe.Modules.BaiXe.Domain;

// Thực thể của module BaiXe: khu, ô, camera, trạng thái ô. Quy tắc nằm trong chính thực thể (không nằm ở controller hay SQL),
// không phụ thuộc EF Core: EF chỉ cần constructor rỗng private để đọc dữ liệu lên.

public class KhuVuc
{
    public const int DoDaiTenToiDa = 50;
    public int Id { get; private set; }
    public string Ten { get; private set; } = "";
    public int LoaiXeId { get; private set; }
    /// <summary>Số xe tối đa của khu (đề cương v10). Tổng các khu cùng loại nên bằng sức chứa của loại xe.</summary>
    public int SucChua { get; private set; }
    /// <summary>Mã chấm trên ảnh sơ đồ (R, S, HAM; V009). null: khu không có chấm trên ảnh.</summary>
    public string? MaSoDo { get; private set; }
    /// <summary>false: khu tạm tắt, không được chọn khi chỉ dẫn và không hiện cho người dùng (dữ liệu vẫn giữ).</summary>
    public bool DangDung { get; private set; } = true;

    public const int SucChuaToiDa = 10000;
    /// <summary>Mỗi khu xe máy chứa tối đa 80 xe (quy định của bãi).</summary>
    public const int SucChuaToiDaXeMay = 80;

    private KhuVuc() { }

    /// <param name="laXeMay">Khu xe máy thì tối đa <see cref="SucChuaToiDaXeMay"/>.</param>
    public void DatSucChua(int sucChua, bool laXeMay = false)
    {
        var toiDa = laXeMay ? SucChuaToiDaXeMay : SucChuaToiDa;
        if (sucChua < 0 || sucChua > toiDa)
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "SUC_CHUA_KHU_SAI",
                laXeMay ? $"Sức chứa khu xe máy phải từ 0 đến {toiDa} xe." : $"Sức chứa khu phải từ 0 đến {toiDa}.");
        SucChua = sucChua;
    }

    public void DatDangDung(bool dangDung) => DangDung = dangDung;

    /// <param name="loaiXeHopLe">Các loại xe đang có (hỏi GoiCho qua IGoiChoModule, vì loai_xe là bảng của GoiCho).</param>
    public static KhuVuc Tao(string? ten, int loaiXeId, IReadOnlyCollection<int> loaiXeHopLe)
    {
        var k = new KhuVuc();
        k.Sua(ten, loaiXeId, loaiXeHopLe);
        return k;
    }

    public void Sua(string? ten, int loaiXeId, IReadOnlyCollection<int> loaiXeHopLe)
    {
        var t = (ten ?? "").Trim();
        if (t.Length == 0 || t.Length > DoDaiTenToiDa)
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "TEN_KHU_SAI", $"Tên khu phải có từ 1 đến {DoDaiTenToiDa} ký tự.");
        if (!loaiXeHopLe.Contains(loaiXeId))
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "LOAI_XE_SAI", "Loại xe không hợp lệ.");
        Ten = t;
        LoaiXeId = loaiXeId;
    }
}

public class Camera
{
    public const int DoDaiLoiToiDa = 300;
    public int Id { get; private set; }
    public int KhuId { get; private set; }
    public string Ten { get; private set; } = "";
    public string NguonAnh { get; private set; } = "";
    public bool DangBat { get; private set; }
    /// <summary>
    /// KHU_VAO: camera soi hướng xe đi VÀO khu. KHU_RA: camera soi hướng xe đi RA khỏi khu (đọc biển bằng Model A + PaddleOCR).
    /// LOI_VAO_KHU: kiểu cũ, một camera dùng chung hai hướng. GIAM_SAT: nhìn ô đỗ khu ô tô (PKLot).
    /// </summary>
    public string VaiTro { get; private set; } = VaiTroCamera.GiamSat;
    /// <summary>Trạng thái kết nối thực tế của camera: CHUA_KIEM_TRA, TRUC_TUYEN, LOI_KET_NOI, MAT_KET_NOI, TAM_TAT.</summary>
    public string TrangThaiKetNoi { get; private set; } = TrangThaiKetNoiCamera.ChuaKiemTra;
    /// <summary>Thông điệp lỗi gần nhất khi không lấy được luồng/khung hình.</summary>
    public string? LoiKetNoi { get; private set; }
    /// <summary>Thời điểm nhận được khung hình thành công gần nhất.</summary>
    public DateTime? KetNoiCuoiLuc { get; private set; }
    /// <summary>Thời điểm kiểm tra kết nối / quét gần nhất.</summary>
    public DateTime? KiemTraCuoiLuc { get; private set; }
    /// <summary>Số lần lỗi liên tiếp (đạt ngưỡng thì chuyển sang MAT_KET_NOI).</summary>
    public int SoLoiLienTiep { get; private set; }

    private Camera() { }

    public void DatVaiTro(string? vaiTro)
    {
        var v = (vaiTro ?? VaiTroCamera.GiamSat).Trim().ToUpperInvariant();
        if (v is not (VaiTroCamera.KhuVao or VaiTroCamera.KhuRa or VaiTroCamera.LoiVaoKhu or VaiTroCamera.GiamSat))
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "VAI_TRO_CAMERA_SAI", "Vai trò camera là KHU_VAO, KHU_RA, LOI_VAO_KHU hoặc GIAM_SAT.");
        VaiTro = v;
    }

    public static Camera Tao(int khuId, string? ten, string? nguonAnh, bool dangBat)
    {
        var c = new Camera { KhuId = khuId };
        c.Sua(ten, nguonAnh, dangBat);
        return c;
    }

    public void Sua(string? ten, string? nguonAnh, bool dangBat)
    {
        var t = (ten ?? "").Trim();
        var n = (nguonAnh ?? "").Trim();
        if (t.Length == 0 || t.Length > 50)
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "TEN_CAMERA_SAI", "Tên camera phải có từ 1 đến 50 ký tự.");
        if (n.Length == 0 || n.Length > 500)
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "NGUON_ANH_SAI", "Nguồn ảnh (URL RTSP hoặc đường dẫn ảnh mẫu) không được rỗng.");
        var doiNguon = !string.Equals(NguonAnh, n, StringComparison.Ordinal);
        var vuaBatLai = !DangBat && dangBat;
        Ten = t;
        NguonAnh = n;
        DangBat = dangBat;
        if (!dangBat)
        {
            TrangThaiKetNoi = TrangThaiKetNoiCamera.TamTat;
            LoiKetNoi = null;
            SoLoiLienTiep = 0;
        }
        else if (doiNguon || vuaBatLai || TrangThaiKetNoi == TrangThaiKetNoiCamera.TamTat)
        {
            TrangThaiKetNoi = TrangThaiKetNoiCamera.ChuaKiemTra;
            LoiKetNoi = null;
            SoLoiLienTiep = 0;
        }
    }

    /// <summary>Ghi nhận camera vừa đọc được khung hình thành công. Trả true nếu camera vừa khôi phục từ MAT_KET_NOI/LOI_KET_NOI.</summary>
    public bool GhiKetNoiThanhCong(DateTime bayGio)
    {
        var truocDoLoi = TrangThaiKetNoi is TrangThaiKetNoiCamera.MatKetNoi or TrangThaiKetNoiCamera.LoiKetNoi;
        TrangThaiKetNoi = DangBat ? TrangThaiKetNoiCamera.TrucTuyen : TrangThaiKetNoiCamera.TamTat;
        LoiKetNoi = null;
        SoLoiLienTiep = 0;
        KetNoiCuoiLuc = bayGio;
        KiemTraCuoiLuc = bayGio;
        return truocDoLoi;
    }

    /// <summary>
    /// Ghi nhận một lần kết nối/đọc khung hình lỗi. Dưới ngưỡng: LOI_KET_NOI; đạt ngưỡng: MAT_KET_NOI.
    /// Trả true nếu camera vừa chuyển từ trạng thái khác sang MAT_KET_NOI (để gửi cảnh báo một lần).
    /// </summary>
    public bool GhiKetNoiLoi(string? loi, DateTime bayGio, int nguongMatKetNoi = 3)
    {
        var truoc = TrangThaiKetNoi;
        var nguong = Math.Max(1, nguongMatKetNoi);
        SoLoiLienTiep = Math.Min(int.MaxValue - 1, SoLoiLienTiep + 1);
        var tin = string.IsNullOrWhiteSpace(loi) ? "Không thể kết nối tới luồng camera." : loi.Trim();
        LoiKetNoi = tin.Length > DoDaiLoiToiDa ? tin[..DoDaiLoiToiDa] : tin;
        KiemTraCuoiLuc = bayGio;
        TrangThaiKetNoi = !DangBat
            ? TrangThaiKetNoiCamera.TamTat
            : SoLoiLienTiep >= nguong ? TrangThaiKetNoiCamera.MatKetNoi : TrangThaiKetNoiCamera.LoiKetNoi;
        return truoc != TrangThaiKetNoiCamera.MatKetNoi && TrangThaiKetNoi == TrangThaiKetNoiCamera.MatKetNoi;
    }

    /// <summary>Che tài khoản/mật khẩu trong URL RTSP/HTTP (rtsp://user:pass@ip → rtsp://***@ip) trước khi trả về màn hình giám sát.</summary>
    public static string AnMatKhauNguon(string? nguon)
    {
        if (string.IsNullOrWhiteSpace(nguon)) return "";
        var s = nguon.Trim();
        if (!Uri.TryCreate(s, UriKind.Absolute, out var uri) || string.IsNullOrEmpty(uri.UserInfo)) return s;
        var builder = new UriBuilder(uri) { UserName = "***", Password = "" };
        return builder.Uri.GetComponents(UriComponents.AbsoluteUri, UriFormat.Unescaped).Replace(":@", "@");
    }
}

public static class TrangThaiKetNoiCamera
{
    public const string ChuaKiemTra = "CHUA_KIEM_TRA";
    public const string TrucTuyen = "TRUC_TUYEN";
    public const string LoiKetNoi = "LOI_KET_NOI";
    public const string MatKetNoi = "MAT_KET_NOI";
    public const string TamTat = "TAM_TAT";
}

public static class VaiTroCamera
{
    public const string KhuVao = "KHU_VAO";
    public const string KhuRa = "KHU_RA";
    public const string LoiVaoKhu = "LOI_VAO_KHU";
    public const string GiamSat = "GIAM_SAT";
}

public class ODo
{
    private static readonly Regex MauMaO = new(@"^[A-Z][A-Z0-9]{1,9}$", RegexOptions.Compiled);

    public int Id { get; private set; }
    public int KhuId { get; private set; }
    public int? CameraId { get; private set; }
    public string MaO { get; private set; } = "";
    public string MaQr { get; private set; } = "";
    /// <summary>Hàng của ô trên sơ đồ từng ô (1 = hàng trên cùng). null: chưa đặt vị trí (V018).</summary>
    public int? Hang { get; private set; }
    /// <summary>Cột của ô trên sơ đồ (1 = sát lối vào). Hàng và cột luôn cùng có hoặc cùng trống.</summary>
    public int? Cot { get; private set; }
    /// <summary>
    /// Vị trí ô trên ảnh camera giám sát (cột vung_tren_anh, JSON đa giác tỉ lệ 0..1: [[x1,y1],[x2,y1],[x2,y2],[x1,y2]]).
    /// Admin gán một lần trên trang Camera ô đỗ; AI PKLot ghép khung nhận diện với vùng này. Có vùng thì phải có CameraId.
    /// </summary>
    public string? VungTrenAnh { get; private set; }

    /// <summary>Gán vùng của ô trên ảnh camera (camera phải cùng khu).</summary>
    public void DatVungTrenAnh(Camera camera, VungChuNhat vung)
    {
        if (camera.KhuId != KhuId)
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "CAMERA_KHAC_KHU", "Camera phải thuộc cùng khu với ô.");
        CameraId = camera.Id;
        VungTrenAnh = vung.ThanhJson();
    }

    public void BoVungTrenAnh() => VungTrenAnh = null;

    public const int HangToiDa = 50;
    public const int CotToiDa = 100;

    private ODo() { }

    public static ODo Tao(KhuVuc khu, string? maO, Camera? camera)
    {
        var o = new ODo { KhuId = khu.Id };
        o.Sua(maO, camera);
        return o;
    }

    /// <summary>Mã ô viết hoa, bắt đầu bằng chữ (A01, B12). Mã QR dán tại ô suy ra từ mã ô. Camera phải cùng khu với ô.</summary>
    public void Sua(string? maO, Camera? camera)
    {
        var ma = (maO ?? "").Trim().ToUpperInvariant();
        if (!MauMaO.IsMatch(ma))
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "MA_O_SAI", "Mã ô gồm 2 đến 10 ký tự chữ / số, bắt đầu bằng chữ, ví dụ A01.");
        if (camera is not null && camera.KhuId != KhuId)
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "CAMERA_KHAC_KHU", "Camera phải thuộc cùng khu với ô.");
        MaO = ma;
        MaQr = "QR-" + ma;
        if (camera?.Id != CameraId) VungTrenAnh = null; // vùng vẽ trên ảnh của camera cũ không còn đúng
        CameraId = camera?.Id;
    }

    /// <summary>Vị trí ô trên sơ đồ từng ô. Cả hai null: bỏ vị trí. Chỉ có một trong hai, hoặc ngoài khoảng: báo lỗi.
    /// Trùng vị trí với ô khác cùng khu là việc của use case (cần dữ liệu cả khu).</summary>
    public void DatViTri(int? hang, int? cot)
    {
        if (hang is null && cot is null) { Hang = null; Cot = null; return; }
        if (hang is null || cot is null)
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "VI_TRI_O_SAI", "Nhập cả hàng và cột của ô (hoặc bỏ trống cả hai).");
        if (hang < 1 || hang > HangToiDa || cot < 1 || cot > CotToiDa)
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "VI_TRI_O_SAI", $"Hàng từ 1 đến {HangToiDa}, cột từ 1 đến {CotToiDa}.");
        Hang = hang; Cot = cot;
    }
}

public static class TrangThaiOMa
{
    public const string Trong = "TRONG";
    public const string CoXe = "CO_XE";
    /// <summary>Chỉ hai trạng thái lưu (V018 bỏ KHONG_RO). "Đang đỗ" trên sơ đồ là trạng thái TÍNH RA từ bảng giu_o của TimXe.</summary>
    public static readonly IReadOnlyCollection<string> HopLe = new[] { Trong, CoXe };
}

public static class NguonTrangThai
{
    public const string Admin = "ADMIN";
    public const string Ai = "AI";
    /// <summary>Người dùng bấm "Tôi đã đỗ ở ô X" trên app (V018).</summary>
    public const string NguoiDung = "USER";
}

/// <summary>Trạng thái mới nhất của một ô và ai báo (Admin đặt tay, AI ô trống, hoặc người dùng xác nhận đã đỗ).</summary>
public class TrangThaiO
{
    public int OId { get; private set; }
    public string TrangThai { get; private set; } = TrangThaiOMa.Trong;
    public string Nguon { get; private set; } = NguonTrangThai.Admin;
    public DateTime CapNhatLuc { get; private set; }

    private TrangThaiO() { }

    public static TrangThaiO Tao(int oId, string trangThai, string nguon, DateTime bayGio)
    {
        var t = new TrangThaiO { OId = oId };
        t.CapNhat(trangThai, nguon, bayGio);
        return t;
    }

    public void CapNhat(string? trangThai, string nguon, DateTime bayGio)
    {
        if (trangThai is null || !TrangThaiOMa.HopLe.Contains(trangThai))
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "TRANG_THAI_O_SAI", "Trạng thái ô phải là TRONG hoặc CO_XE.");
        TrangThai = trangThai;
        Nguon = nguon;
        CapNhatLuc = bayGio;
    }

    /// <summary>
    /// Trạng thái đem ra hiển thị: đúng trạng thái đã lưu (bỏ "không rõ" theo yêu cầu 29/11). Ô chưa ai báo thì coi là trống.
    /// Lưu ý: AI ngừng báo (camera hỏng) thì ô vẫn giữ trạng thái cuối; Admin xem "cập nhật lúc" ở trang Quản lý bãi.
    /// </summary>
    public static string HienThi(TrangThaiO? t) => t?.TrangThai ?? TrangThaiOMa.Trong;
}

/// <summary>
/// Đường ngắn nhất trên đồ thị lối đi (Dijkstra, cạnh vô hướng, trọng số = mét). Dùng để chọn khu gần cổng nhất
/// và vẽ đường dẫn từ cổng tới khu (đề cương v10, UC-U18, UC-U22). Không phụ thuộc DB: test được bằng dữ liệu giả.
/// </summary>
public static class DuongNganNhat
{
    public record Canh(int A, int B, double DoDai);

    /// <summary>Khoảng cách từ nút nguồn tới mọi nút đi tới được, và nút đi trước trên đường ngắn nhất.</summary>
    public static (IReadOnlyDictionary<int, double> KhoangCach, IReadOnlyDictionary<int, int> Truoc) Tinh(int nguon, IEnumerable<Canh> canh)
    {
        var ke = new Dictionary<int, List<(int, double)>>();
        foreach (var c in canh)
        {
            if (c.DoDai <= 0) continue;
            (ke.TryGetValue(c.A, out var a) ? a : ke[c.A] = new()).Add((c.B, c.DoDai));
            (ke.TryGetValue(c.B, out var b) ? b : ke[c.B] = new()).Add((c.A, c.DoDai));
        }
        var kc = new Dictionary<int, double> { [nguon] = 0 };
        var truoc = new Dictionary<int, int>();
        var hang = new PriorityQueue<int, double>();
        hang.Enqueue(nguon, 0);
        while (hang.TryDequeue(out var u, out var d))
        {
            if (d > kc[u]) continue; // bản cũ trong hàng đợi
            foreach (var (v, w) in ke.GetValueOrDefault(u) ?? new())
            {
                var moi = d + w;
                if (kc.TryGetValue(v, out var cu) && cu <= moi) continue;
                kc[v] = moi; truoc[v] = u; hang.Enqueue(v, moi);
            }
        }
        return (kc, truoc);
    }

    /// <summary>Danh sách nút từ nguồn tới đích; null khi không đi tới được.</summary>
    public static IReadOnlyList<int>? Duong(int nguon, int dich, IReadOnlyDictionary<int, int> truoc)
    {
        if (nguon == dich) return new[] { nguon };
        if (!truoc.ContainsKey(dich)) return null;
        var ds = new List<int> { dich };
        while (ds[^1] != nguon) ds.Add(truoc[ds[^1]]);
        ds.Reverse();
        return ds;
    }
}

/// <summary>Hình chữ nhật trên ảnh camera, tỉ lệ 0..1 theo chiều rộng / cao ảnh (không phụ thuộc độ phân giải camera).</summary>
public record VungChuNhat(double X, double Y, double Rong, double Cao)
{
    public static VungChuNhat Tao(double x, double y, double rong, double cao)
    {
        if (!(x >= 0 && y >= 0 && rong > 0.002 && cao > 0.002 && x + rong <= 1.0001 && y + cao <= 1.0001))
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "VUNG_O_SAI", "Vùng ô trên ảnh phải nằm trong ảnh (toạ độ 0..1).");
        return new VungChuNhat(Math.Round(x, 4), Math.Round(y, 4), Math.Round(rong, 4), Math.Round(cao, 4));
    }

    public string ThanhJson()
    {
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        string D(double v) => Math.Round(v, 4).ToString("0.####", ci);
        double x2 = X + Rong, y2 = Y + Cao;
        return $"[[{D(X)},{D(Y)}],[{D(x2)},{D(Y)}],[{D(x2)},{D(y2)}],[{D(X)},{D(y2)}]]";
    }

    /// <summary>Đọc đa giác JSON (lấy hình chữ nhật bao quanh). null: không có vùng hoặc JSON hỏng.</summary>
    public static VungChuNhat? TuJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            var diem = System.Text.Json.JsonSerializer.Deserialize<double[][]>(json);
            if (diem is null || diem.Length < 2 || diem.Any(d => d.Length < 2)) return null;
            double x1 = diem.Min(d => d[0]), y1 = diem.Min(d => d[1]), x2 = diem.Max(d => d[0]), y2 = diem.Max(d => d[1]);
            return x2 > x1 && y2 > y1 ? new VungChuNhat(Math.Round(x1, 4), Math.Round(y1, 4), Math.Round(x2 - x1, 4), Math.Round(y2 - y1, 4)) : null;
        }
        catch (System.Text.Json.JsonException) { return null; }
    }

    public double Iou(VungChuNhat b)
    {
        var ix = Math.Max(0, Math.Min(X + Rong, b.X + b.Rong) - Math.Max(X, b.X));
        var iy = Math.Max(0, Math.Min(Y + Cao, b.Y + b.Cao) - Math.Max(Y, b.Y));
        var giao = ix * iy;
        return giao / (Rong * Cao + b.Rong * b.Cao - giao + 1e-12);
    }
}
