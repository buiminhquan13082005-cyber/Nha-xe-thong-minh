using NhaXe.Modules.AiBienSo.Contracts;
using NhaXe.Modules.AiBienSo.Infrastructure;
using NhaXe.Modules.BaiXe.Application;
using NhaXe.Modules.BaiXe.Domain;
using NhaXe.SharedKernel;
using NhaXe.Tests.CongRaVao;

namespace NhaXe.Tests.BaiXe;

/// <summary>AI ô trống PKLot: giải mã đầu ra YOLO, ghép khung với vùng ô, cập nhật trạng thái ô, lưu vùng.</summary>
public class CameraOTests
{
    private static readonly DateTime T0 = new(2026, 12, 4, 8, 0, 0);

    private class FakePhanLoaiO : IPhanLoaiO
    {
        private readonly KhungODo[] khung;
        public FakePhanLoaiO(params KhungODo[] khung) => this.khung = khung;
        public Task<IReadOnlyList<KhungODo>> NhanDienAsync(byte[] anh, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<KhungODo>>(khung);
    }

    /// <summary>Kho ghi tối thiểu trên cùng danh sách với FakeCauHinhBaiQuery (đủ cho các use case camera ô).</summary>
    private class FakeRepo(FakeCauHinhBaiQuery q) : IBaiXeRepository
    {
        private int _idCamera = 100;
        public int SoLanLuu { get; private set; }
        public Task<KhuVuc?> TimKhuAsync(int id, CancellationToken ct) => Task.FromResult(q.Khu.FirstOrDefault(k => k.Id == id));
        public Task<bool> TrungTenKhuAsync(string ten, int? truId, CancellationToken ct) => Task.FromResult(false);
        public Task<int> DemOCuaKhuAsync(int khuId, CancellationToken ct) => Task.FromResult(0);
        public Task<int> DemCameraCuaKhuAsync(int khuId, CancellationToken ct) => Task.FromResult(0);
        public void Them(KhuVuc khu) { }
        public void Xoa(KhuVuc khu) { }
        public Task<ODo?> TimOAsync(int id, CancellationToken ct) => Task.FromResult(q.O.FirstOrDefault(o => o.Id == id));
        public Task<bool> TrungMaOAsync(string maO, int? truId, CancellationToken ct) => Task.FromResult(false);
        public Task<bool> TrungViTriOAsync(int khuId, int hang, int cot, int? truId, CancellationToken ct) => Task.FromResult(false);
        public void Them(ODo o) { }
        public void Xoa(ODo o) { }
        public Task<Camera?> TimCameraAsync(int id, CancellationToken ct) => Task.FromResult(q.Camera.FirstOrDefault(c => c.Id == id));
        public Task<bool> TrungTenCameraAsync(string ten, int? truId, CancellationToken ct) => Task.FromResult(q.Camera.Any(c => c.Ten == ten));
        public Task<int> DemOCuaCameraAsync(int cameraId, CancellationToken ct) => Task.FromResult(0);
        public void Them(Camera c) { FakeCongRaVaoRepository.DatId(c, ++_idCamera); q.Camera.Add(c); }
        public void Xoa(Camera c) { }
        public Task<TrangThaiO?> TimTrangThaiOAsync(int oId, CancellationToken ct) => Task.FromResult(q.TrangThai.FirstOrDefault(t => t.OId == oId));
        public void Them(TrangThaiO t) => q.TrangThai.Add(t);
        public Task LuuAsync(CancellationToken ct) { SoLanLuu++; return Task.CompletedTask; }
    }

    private static (FakeCauHinhBaiQuery q, KhuVuc khu) DuLieu(int soO = 3)
    {
        var q = new FakeCauHinhBaiQuery();
        var khu = KhuVuc.Tao("Khu ô tô", 1, [1, 2]);
        FakeCongRaVaoRepository.DatId(khu, 5);
        q.Khu.Add(khu);
        for (var i = 1; i <= soO; i++)
        {
            var o = ODo.Tao(khu, $"A0{i}", null);
            FakeCongRaVaoRepository.DatId(o, i);
            q.O.Add(o);
        }
        return (q, khu);
    }

    private static Camera CameraGiamSat(FakeCauHinhBaiQuery q, int khuId = 5)
    {
        var c = Camera.Tao(khuId, "Giám sát", "tai-anh-len", true);
        c.DatVaiTro(VaiTroCamera.GiamSat);
        FakeCongRaVaoRepository.DatId(c, 9);
        q.Camera.Add(c);
        return c;
    }

    // ---------------- Giải mã đầu ra YOLO ----------------

    [Fact]
    public void GiaiMaDauRa_LayLopDiemCao_DoiVeAnhGoc_NmsKhongPhanLop()
    {
        // 3 dự đoán, đầu ra [1, 6, 3]: cx, cy, w, h, điểm trống, điểm có xe (ảnh 416x416, không letterbox)
        float[] o =
        [
            100, 102, 300,   // cx
            100, 100, 300,   // cy
            40,  40,  40,    // w
            60,  60,  60,    // h
            0.9f, 0.1f, 0.1f, // space-empty
            0.1f, 0.6f, 0.2f, // space-occupied
        ];
        var kq = PkLotNhanDienO.GiaiMaDauRa(o, 2, 3, 1f, 0, 0, 416, 416, 0.25f, 0.45f);
        // khung 2 chồng khung 1 (khác lớp) bị NMS bỏ; khung 3 điểm 0.2 < 0.25 bị lọc
        var k = Assert.Single(kq);
        Assert.Equal((0, 80f, 70f, 120f, 130f), (k.Lop, k.X1, k.Y1, k.X2, k.Y2));
    }

    [Fact]
    public void GiaiMaDauRa_TruLetterbox()
    {
        // ảnh gốc 832x416 → tỉ lệ 0.5, đệm trên 104 điểm ảnh
        float[] o = [208, 208, 50, 50, 0.1f, 0.8f];
        var k = Assert.Single(PkLotNhanDienO.GiaiMaDauRa(o, 2, 1, 0.5f, 0, 104, 832, 416, 0.25f, 0.45f));
        Assert.Equal((1, 366f, 158f, 466f, 258f), (k.Lop, k.X1, k.Y1, k.X2, k.Y2));
    }

    // ---------------- Vùng ô ----------------

    [Fact]
    public void Vung_JsonQuaLaiGiuNguyen_VaChanVungRaNgoaiAnh()
    {
        var v = VungChuNhat.Tao(0.1, 0.2, 0.3, 0.25);
        Assert.Equal("[[0.1,0.2],[0.4,0.2],[0.4,0.45],[0.1,0.45]]", v.ThanhJson());
        Assert.Equal(v, VungChuNhat.TuJson(v.ThanhJson()));
        Assert.Null(VungChuNhat.TuJson("hỏng"));
        Assert.Equal("VUNG_O_SAI", Assert.Throws<LoiNghiepVu>(() => VungChuNhat.Tao(0.8, 0.1, 0.3, 0.1)).Ma);
    }

    [Fact]
    public void DoiCameraCuaO_BoVungCu()
    {
        var (q, khu) = DuLieu(1);
        var c = CameraGiamSat(q);
        var o = q.O[0];
        o.DatVungTrenAnh(c, VungChuNhat.Tao(0, 0, 0.1, 0.1));
        Assert.NotNull(o.VungTrenAnh);
        o.Sua(o.MaO, null);
        Assert.Null(o.VungTrenAnh);
        Assert.Equal("CAMERA_KHAC_KHU", Assert.Throws<LoiNghiepVu>(() => o.DatVungTrenAnh(CameraGiamSat(q, 7), VungChuNhat.Tao(0, 0, 0.1, 0.1))).Ma);
    }

    [Fact]
    public void Ghep_MoiKhungChiChoMotO_IouThapKhongGhep()
    {
        var khung = new[]
        {
            new KhungODo(0.10, 0.10, 0.10, 0.20, true, 0.9),  // trùng ô 1
            new KhungODo(0.21, 0.10, 0.10, 0.20, false, 0.8), // trùng ô 2
            new KhungODo(0.70, 0.70, 0.10, 0.10, false, 0.8), // không ô nào
        };
        var o = new List<(int, VungChuNhat)>
        {
            (1, new VungChuNhat(0.10, 0.10, 0.10, 0.20)),
            (2, new VungChuNhat(0.20, 0.10, 0.10, 0.20)),
            (3, new VungChuNhat(0.40, 0.40, 0.10, 0.10)),
        };
        var g = GhepKhungO.Ghep(khung, o);
        Assert.Equal(0, g[1]);
        Assert.Equal(1, g[2]);
        Assert.False(g.ContainsKey(3));
    }

    // ---------------- Use case ----------------

    private static NhanDienOCameraUseCase UseCase(FakeCauHinhBaiQuery q, FakePhatSuKien phat, params KhungODo[] khung) =>
        new(new FakePhanLoaiO(khung), q, new FakeRepo(q), new FakeClock { BayGio = T0 }, phat);

    [Fact]
    public async Task XemTruoc_KhongDoiTrangThai()
    {
        var (q, _) = DuLieu();
        var c = CameraGiamSat(q);
        q.O[0].DatVungTrenAnh(c, VungChuNhat.Tao(0.1, 0.1, 0.1, 0.2));
        var phat = new FakePhatSuKien();
        var kq = await UseCase(q, phat, new KhungODo(0.1, 0.1, 0.1, 0.2, true, 0.9)).ThucHienAsync(5, [1], apDung: false);

        Assert.Equal((0, 1, 1, 0), (kq.SoKhungTrong, kq.SoKhungCoXe, kq.SoOCoVung, kq.SoODaCapNhat));
        Assert.Equal(("A01", TrangThaiOMa.CoXe, TrangThaiOMa.Trong), (kq.Khung[0].MaO, kq.O[0].TrangThaiAi, kq.O[0].TrangThai));
        Assert.Empty(q.TrangThai);
        Assert.Empty(phat.DaPhat);
    }

    [Fact]
    public async Task ApDung_CapNhatOGhepDuoc_NguonAi_OKhongGhepGiuNguyen()
    {
        var (q, _) = DuLieu();
        var c = CameraGiamSat(q);
        q.O[0].DatVungTrenAnh(c, VungChuNhat.Tao(0.1, 0.1, 0.1, 0.2)); // AI thấy có xe → đổi
        q.O[1].DatVungTrenAnh(c, VungChuNhat.Tao(0.3, 0.1, 0.1, 0.2)); // AI thấy trống, đang trống → không đổi
        q.O[2].DatVungTrenAnh(c, VungChuNhat.Tao(0.6, 0.6, 0.1, 0.1)); // không có khung → giữ CO_XE cũ
        q.TrangThai.Add(TrangThaiO.Tao(3, TrangThaiOMa.CoXe, NguonTrangThai.Admin, T0.AddHours(-1)));
        var phat = new FakePhatSuKien();

        var kq = await UseCase(q, phat,
            new KhungODo(0.1, 0.1, 0.1, 0.2, true, 0.9), new KhungODo(0.3, 0.1, 0.1, 0.2, false, 0.8)).ThucHienAsync(5, [1], apDung: true);

        Assert.Equal(1, kq.SoODaCapNhat);
        var t1 = q.TrangThai.Single(t => t.OId == 1);
        Assert.Equal((TrangThaiOMa.CoXe, NguonTrangThai.Ai), (t1.TrangThai, t1.Nguon));
        Assert.DoesNotContain(q.TrangThai, t => t.OId == 2);
        Assert.Equal(TrangThaiOMa.CoXe, q.TrangThai.Single(t => t.OId == 3).TrangThai);
        Assert.Null(kq.O[2].TrangThaiAi);
        Assert.Single(phat.DaPhat);
    }

    [Fact]
    public async Task ThieuAnh_HoacKhuSai_BaoLoi()
    {
        var (q, _) = DuLieu();
        var uc = UseCase(q, new FakePhatSuKien());
        Assert.Equal("THIEU_ANH", (await Assert.ThrowsAsync<LoiNghiepVu>(() => uc.ThucHienAsync(5, null, false))).Ma);
        Assert.Equal("KHONG_TIM_THAY_KHU", (await Assert.ThrowsAsync<LoiNghiepVu>(() => uc.ThucHienAsync(99, [1], false))).Ma);
    }

    [Fact]
    public async Task GanVung_KhuChuaCoCamera_TaoCameraGiamSat_VaBoVung()
    {
        var (q, _) = DuLieu();
        var repo = new FakeRepo(q);
        var uc = new GanVungOUseCase(repo, q);

        var so = await uc.ThucHienAsync(5, new GanVungOLenh([new(1, 0.1, 0.1, 0.1, 0.2), new(2, 0.3, 0.1, 0.1, 0.2)]));
        Assert.Equal(2, so);
        var cam = Assert.Single(q.Camera);
        Assert.Equal((VaiTroCamera.GiamSat, 5), (cam.VaiTro, cam.KhuId));
        Assert.Equal(cam.Id, q.O[0].CameraId);
        Assert.Equal("[[0.1,0.1],[0.2,0.1],[0.2,0.3],[0.1,0.3]]", q.O[0].VungTrenAnh);

        await uc.ThucHienAsync(5, new GanVungOLenh([new(1, null, null, null, null)]));
        Assert.Null(q.O[0].VungTrenAnh);
        Assert.Single(q.Camera); // lần sau dùng lại camera đã có

        var xem = await new XemVungOUseCase(q).ThucHienAsync(5);
        Assert.Null(xem[0].Vung);
        Assert.Equal(0.3, xem[1].Vung!.X);
    }

    [Fact]
    public async Task GanVung_OKhuKhac_BiChan()
    {
        var (q, _) = DuLieu(1);
        var khac = KhuVuc.Tao("Khu B", 1, [1, 2]);
        FakeCongRaVaoRepository.DatId(khac, 6);
        q.Khu.Add(khac);
        var uc = new GanVungOUseCase(new FakeRepo(q), q);
        var loi = await Assert.ThrowsAsync<LoiNghiepVu>(() => uc.ThucHienAsync(6, new GanVungOLenh([new(1, 0.1, 0.1, 0.1, 0.1)])));
        Assert.Equal("O_KHAC_KHU", loi.Ma);
    }

    // ---------------- Mô hình thật ----------------

    [Fact]
    public async Task MoHinhPkLotThat_ChayDuoc_KhungNamTrongAnh()
    {
        var thuMuc = Path.Combine(AppContext.BaseDirectory, "models");
        using var m = new MoHinhOTrongOnnx(new TuyChonMoHinh(thuMuc));
        using var bmp = new SkiaSharp.SKBitmap(640, 480);
        bmp.Erase(new SkiaSharp.SKColor(90, 90, 90));
        var png = bmp.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100).ToArray();
        var kq = await m.NhanDienAsync(png);
        Assert.All(kq, k =>
        {
            Assert.InRange(k.X, 0, 1); Assert.InRange(k.Y, 0, 1);
            Assert.InRange(k.X + k.Rong, 0, 1.0001); Assert.InRange(k.Y + k.Cao, 0, 1.0001);
            Assert.InRange(k.DoTinCay, MoHinhOTrongOnnx.NguongDiem, 1);
        });
    }
}
