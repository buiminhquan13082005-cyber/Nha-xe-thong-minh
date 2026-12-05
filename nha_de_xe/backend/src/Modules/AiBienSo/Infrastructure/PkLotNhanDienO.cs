using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using NhaXe.Modules.AiBienSo.Contracts;
using NhaXe.SharedKernel;

namespace NhaXe.Modules.AiBienSo.Infrastructure;

/// <summary>Một khung YOLO đã đổi về toạ độ ảnh gốc (điểm ảnh). Lop: 0 = space-empty, 1 = space-occupied.</summary>
public record KhungYolo(float X1, float Y1, float X2, float Y2, int Lop, float Diem)
{
    public float Rong => X2 - X1;
    public float Cao => Y2 - Y1;
}

/// <summary>
/// Mô hình PKLot: YOLOv8n 2 lớp (space-empty, space-occupied) bạn trong nhóm train trên Colab (models/pklot_yolov8n.onnx,
/// đầu vào 1x3x416x416, đầu ra 1x6x3549). Tiền xử lý giống Ultralytics và Model A: letterbox (viền xám 114), RGB, chia 255.
/// </summary>
public sealed class PkLotNhanDienO : IDisposable
{
    public const int KichThuoc = 416;
    private readonly InferenceSession _phien;
    private readonly string _tenDauVao;

    public PkLotNhanDienO(string duongDanOnnx, SessionOptions tuyChon)
    {
        _phien = new InferenceSession(duongDanOnnx, tuyChon);
        _tenDauVao = _phien.InputMetadata.Keys.First();
    }

    public IReadOnlyList<KhungYolo> NhanDien(AnhRgb anh, float nguong = 0.25f, float nguongIou = 0.45f)
    {
        var tl = Math.Min((float)KichThuoc / anh.Cao, (float)KichThuoc / anh.Rong);
        int rongMoi = (int)Math.Round(anh.Rong * tl), caoMoi = (int)Math.Round(anh.Cao * tl);
        int trai = (KichThuoc - rongMoi) / 2, tren = (KichThuoc - caoMoi) / 2;
        var co = anh.CatVaCo(0, 0, anh.Rong, anh.Cao, rongMoi, caoMoi);
        var t = new DenseTensor<float>([1, 3, KichThuoc, KichThuoc]);
        var buf = t.Buffer.Span;
        buf.Fill(114f / 255f);
        int mp = KichThuoc * KichThuoc;
        for (var y = 0; y < caoMoi; y++)
            for (var x = 0; x < rongMoi; x++)
            {
                int s = (y * rongMoi + x) * 3, d = (y + tren) * KichThuoc + x + trai;
                buf[d] = co.DiemAnh[s] / 255f; buf[mp + d] = co.DiemAnh[s + 1] / 255f; buf[2 * mp + d] = co.DiemAnh[s + 2] / 255f;
            }

        using var kq = _phien.Run([NamedOnnxValue.CreateFromTensor(_tenDauVao, t)]);
        var o = kq[0].AsTensor<float>();
        return GiaiMaDauRa(o.ToArray(), o.Dimensions[1] - 4, o.Dimensions[2], tl, trai, tren, anh.Rong, anh.Cao, nguong, nguongIou);
    }

    /// <summary>
    /// Đầu ra YOLOv8 [1, 4 + soLop, n]: cx, cy, w, h rồi điểm từng lớp. Lấy lớp điểm cao nhất, lọc ngưỡng, đổi về ảnh gốc,
    /// NMS KHÔNG phân lớp (một ô chỉ là trống HOẶC có xe, hai khung chồng nhau khác lớp thì giữ khung điểm cao).
    /// Tách riêng để unit test không cần mô hình.
    /// </summary>
    public static IReadOnlyList<KhungYolo> GiaiMaDauRa(float[] o, int soLop, int n, float tl, int trai, int tren, int rong, int cao,
                                                      float nguong, float nguongIou)
    {
        var ds = new List<KhungYolo>();
        for (var i = 0; i < n; i++)
        {
            int lop = 0; var diem = o[4 * n + i];
            for (var c = 1; c < soLop; c++)
                if (o[(4 + c) * n + i] > diem) { diem = o[(4 + c) * n + i]; lop = c; }
            if (diem < nguong) continue;
            float cx = o[i], cy = o[n + i], w = o[2 * n + i], h = o[3 * n + i];
            ds.Add(new KhungYolo(
                Math.Clamp((cx - w / 2 - trai) / tl, 0, rong), Math.Clamp((cy - h / 2 - tren) / tl, 0, cao),
                Math.Clamp((cx + w / 2 - trai) / tl, 0, rong), Math.Clamp((cy + h / 2 - tren) / tl, 0, cao), lop, diem));
        }
        var giu = new List<KhungYolo>();
        foreach (var k in ds.OrderByDescending(k => k.Diem))
            if (giu.All(g => Iou(g, k) < nguongIou)) giu.Add(k);
        return giu;
    }

    public static float Iou(KhungYolo a, KhungYolo b)
    {
        var ix = Math.Max(0, Math.Min(a.X2, b.X2) - Math.Max(a.X1, b.X1));
        var iy = Math.Max(0, Math.Min(a.Y2, b.Y2) - Math.Max(a.Y1, b.Y1));
        var giao = ix * iy;
        return giao / (a.Rong * a.Cao + b.Rong * b.Cao - giao + 1e-9f);
    }

    public void Dispose() => _phien.Dispose();
}

/// <summary>
/// Cài đặt IPhanLoaiO: nạp pklot_yolov8n.onnx một lần (lười, chỉ nhớ khi nạp THÀNH CÔNG giống MoHinhDocBienSoOnnx),
/// giới hạn số ảnh chạy cùng lúc để không chiếm hết CPU của VPS 2 nhân.
/// </summary>
public sealed class MoHinhOTrongOnnx(TuyChonMoHinh tuyChon) : IPhanLoaiO, IDisposable
{
    public const float NguongDiem = 0.25f; // giống lúc bạn train chạy demo (parking_demo/*.json: confidence_threshold 0.25)
    private PkLotNhanDienO? _moHinh;
    private readonly object _khoaNap = new();
    private readonly SemaphoreSlim _gioiHan = new(1);

    private PkLotNhanDienO LayMoHinh()
    {
        lock (_khoaNap)
        {
            if (_moHinh is not null) return _moHinh;
            if (!File.Exists(tuyChon.PkLot)) throw new FileNotFoundException($"Thiếu file mô hình: {tuyChon.PkLot}");
            using var so = new SessionOptions { IntraOpNumThreads = 2, GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL };
            return _moHinh = new PkLotNhanDienO(tuyChon.PkLot, so);
        }
    }

    public async Task<IReadOnlyList<KhungODo>> NhanDienAsync(byte[] anh, CancellationToken ct = default)
    {
        var img = AnhRgb.GiaiMa(anh);
        await _gioiHan.WaitAsync(ct);
        try
        {
            PkLotNhanDienO m;
            try { m = LayMoHinh(); }
            catch (Exception ex) when (ex is FileNotFoundException or OnnxRuntimeException)
            { throw new LoiNghiepVu(LoaiLoi.XungDot, "AI_O_TRONG_KHONG_SAN_SANG", "Chưa nạp được mô hình ô trống (models/pklot_yolov8n.onnx)."); }
            var khung = await Task.Run(() => m.NhanDien(img, NguongDiem), ct);
            return khung.Select(k => new KhungODo(
                Math.Round(k.X1 / img.Rong, 4), Math.Round(k.Y1 / img.Cao, 4),
                Math.Round(k.Rong / img.Rong, 4), Math.Round(k.Cao / img.Cao, 4),
                k.Lop == 1, Math.Round(k.Diem, 3))).ToList();
        }
        finally { _gioiHan.Release(); }
    }

    public void Dispose() => _moHinh?.Dispose();
}
