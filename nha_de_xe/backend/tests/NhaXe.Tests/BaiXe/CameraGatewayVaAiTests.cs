using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NhaXe.Camera;
using NhaXe.Modules.BaiXe.Contracts;
using NhaXe.Modules.BaiXe.Domain;
using NhaXe.Modules.ThongBao.Contracts;
using NhaXe.SharedKernel;

namespace NhaXe.Tests.BaiXe;

public class CameraGatewayVaAiTests
{
    [Theory]
    [InlineData("rtsp://admin:pass123@192.168.1.50:554/Streaming/Channels/101", LoaiNguonCamera.Rtsp)]
    [InlineData("rtsps://nvr.local/cam1", LoaiNguonCamera.Rtsp)]
    [InlineData("http://192.168.1.51/mjpg/video.cgi", LoaiNguonCamera.HttpMjpeg)]
    [InlineData("http://192.168.1.52/snapshot.jpg", LoaiNguonCamera.HttpSnapshot)]
    [InlineData("https://cdn.local/demo.mp4", LoaiNguonCamera.HttpVideo)]
    [InlineData("/demo/camera/khu-vao.jpg", LoaiNguonCamera.TepNoiBo)]
    [InlineData("", LoaiNguonCamera.KhongHopLe)]
    public void PhanLoaiNguonCamera_dung_loai(string url, LoaiNguonCamera mongDoi) =>
        Assert.Equal(mongDoi, PhanTichNguonCamera.PhanLoai(url));

    [Fact]
    public void AnMatKhauNguon_che_user_pass_rtsp_nhung_giu_host_va_path()
    {
        var goc = "rtsp://admin:SuperSecret@192.168.1.20:554/Streaming/Channels/101";
        var daChe = PhanTichNguonCamera.AnMatKhau(goc);
        Assert.DoesNotContain("SuperSecret", daChe);
        Assert.DoesNotContain("admin", daChe);
        Assert.Contains("192.168.1.20:554/Streaming/Channels/101", daChe);
        Assert.Equal(daChe, NhaXe.Modules.BaiXe.Domain.Camera.AnMatKhauNguon(goc));
    }

    [Fact]
    public async Task DocMotKhungJpegTuLuong_tach_dung_soi_eoi()
    {
        var duLieu = new byte[]
        {
            0x2D, 0x2D, 0x66, 0x72, 0x61, 0x6D, 0x65, 0x0D, 0x0A, // --frame\r\n
            0xFF, 0xD8, 0x11, 0x22, 0x33, 0xFF, 0xD9,             // khung JPEG 1
            0xFF, 0xD8, 0x44, 0x55, 0xFF, 0xD9                    // khung JPEG 2
        };
        using var ms = new MemoryStream(duLieu);
        var jpeg = await Go2RtcGatewayClient.DocMotKhungJpegTuLuongAsync(ms, 1024, CancellationToken.None);
        Assert.NotNull(jpeg);
        Assert.Equal(new byte[] { 0xFF, 0xD8, 0x11, 0x22, 0x33, 0xFF, 0xD9 }, jpeg);
    }

    [Fact]
    public void CameraDomain_chuyen_trang_thai_loi_mat_ket_noi_va_khoi_phuc()
    {
        var t0 = new DateTime(2026, 12, 22, 10, 0, 0);
        var cam = NhaXe.Modules.BaiXe.Domain.Camera.Tao(1, "Cam A Vào", "rtsp://192.168.1.10/stream1", true);
        Assert.Equal(TrangThaiKetNoiCamera.ChuaKiemTra, cam.TrangThaiKetNoi);

        Assert.False(cam.GhiKetNoiLoi("Timeout 1", t0, nguongMatKetNoi: 3));
        Assert.Equal(TrangThaiKetNoiCamera.LoiKetNoi, cam.TrangThaiKetNoi);
        Assert.Equal(1, cam.SoLoiLienTiep);

        Assert.False(cam.GhiKetNoiLoi("Timeout 2", t0.AddSeconds(2), nguongMatKetNoi: 3));
        Assert.Equal(TrangThaiKetNoiCamera.LoiKetNoi, cam.TrangThaiKetNoi);
        Assert.Equal(2, cam.SoLoiLienTiep);

        Assert.True(cam.GhiKetNoiLoi("Timeout 3", t0.AddSeconds(4), nguongMatKetNoi: 3));
        Assert.Equal(TrangThaiKetNoiCamera.MatKetNoi, cam.TrangThaiKetNoi);
        Assert.Equal(3, cam.SoLoiLienTiep);

        // Lỗi tiếp theo không kích hoạt lại cờ vừa mất kết nối
        Assert.False(cam.GhiKetNoiLoi("Timeout 4", t0.AddSeconds(6), nguongMatKetNoi: 3));
        Assert.Equal(TrangThaiKetNoiCamera.MatKetNoi, cam.TrangThaiKetNoi);

        // Kết nối lại thành công -> khôi phục
        Assert.True(cam.GhiKetNoiThanhCong(t0.AddSeconds(10)));
        Assert.Equal(TrangThaiKetNoiCamera.TrucTuyen, cam.TrangThaiKetNoi);
        Assert.Null(cam.LoiKetNoi);
        Assert.Equal(0, cam.SoLoiLienTiep);
        Assert.Equal(t0.AddSeconds(10), cam.KetNoiCuoiLuc);

        // Tắt camera -> TAM_TAT
        cam.Sua(cam.Ten, cam.NguonAnh, false);
        Assert.Equal(TrangThaiKetNoiCamera.TamTat, cam.TrangThaiKetNoi);
    }

    [Fact]
    public async Task CameraAiCoordinator_quet_dong_thoi_tat_ca_camera_va_dong_bo_loi_mat_ket_noi()
    {
        var clock = new FakeClock(new DateTime(2026, 12, 22, 12, 0, 0));
        var baiXe = new FakeBaiXeCameraModule(clock, new[]
        {
            new CameraThongTin(1, 10, "Cam Khu A Vào", VaiTroCameraCongKhai.KhuVao, true, "rtsp://10.0.0.1/s1"),
            new CameraThongTin(2, 10, "Cam Khu A Ra", VaiTroCameraCongKhai.KhuRa, true, "rtsp://10.0.0.2/s1"),
            new CameraThongTin(3, 20, "Cam Ô Đỗ B", VaiTroCameraCongKhai.GiamSat, true, "http://10.0.0.3/snap.jpg"),
            new CameraThongTin(4, 20, "Cam Mất Mạng", VaiTroCameraCongKhai.KhuVao, true, "rtsp://10.0.0.4/s1"),
            new CameraThongTin(5, 20, "Cam Đang Tắt", VaiTroCameraCongKhai.KhuVao, false, "rtsp://10.0.0.5/s1"),
        });

        var thongBao = new FakeThongBaoAdmin();
        var realtime = new FakeDayTrangThaiCamera();
        var store = new CameraTrangThaiStore();
        var ai = new FakeBoXuLyAiCamera();
        var gateway = new FakeGatewayClient(cam => cam.Id == 4
            ? new KetQuaLayKhung(null, "Mất kết nối RTSP tới 10.0.0.4", "RTSP")
            : new KetQuaLayKhung(new byte[] { 0xFF, 0xD8, 0x01, 0x02, 0xFF, 0xD9 }, null, "GO2RTC"));

        var opt = new CameraGatewayOptions { SoCameraAiDongThoi = 4, NguongLoiMatKetNoi = 2 };
        var sc = new ServiceCollection();
        sc.AddSingleton<IBaiXeModule>(baiXe);
        sc.AddSingleton<IThongBaoModule>(thongBao);
        sc.AddSingleton<ICameraTrangThaiStore>(store);
        sc.AddSingleton<IDayTrangThaiCamera>(realtime);
        sc.AddSingleton<IBoXuLyAiCamera>(ai);
        sc.AddSingleton(opt);
        sc.AddScoped<CameraDongBoTrangThaiService>();
        sc.AddLogging();
        await using var sp = sc.BuildServiceProvider();

        var coordinator = new CameraAiCoordinator(
            sp.GetRequiredService<IServiceScopeFactory>(),
            gateway,
            store,
            opt,
            clock,
            NullLogger<CameraAiCoordinator>.Instance);

        // Lần quét 1: 3 camera trực tuyến (2 biển số + 1 ô đỗ), 1 camera LOI_KET_NOI, 1 camera tắt bị bỏ qua
        var kq1 = await coordinator.QuetTatCaCameraAsync(batBuoc: true);
        Assert.Equal(4, kq1.TongCameraBat);
        Assert.Equal(4, kq1.SoCameraDaQuet);
        Assert.Equal(3, kq1.SoTrucTuyen);
        Assert.Equal(1, kq1.SoLoiHoacMatKetNoi);
        Assert.Contains(1, ai.CameraKhuDaChay);
        Assert.Contains(2, ai.CameraKhuDaChay);
        Assert.Contains(20, ai.KhuODaChay);
        Assert.DoesNotContain(5, ai.CameraKhuDaChay);
        Assert.Equal(TrangThaiKetNoiCameraCongKhai.LoiKetNoi, store.Lay(4)!.TrangThaiKetNoi);
        Assert.Empty(thongBao.TinAdmin); // mới lỗi 1 lần, chưa đạt ngưỡng 2

        // Lần quét 2: camera #4 đạt ngưỡng 2 -> MAT_KET_NOI -> gửi cảnh báo Admin và đẩy SignalR
        var kq2 = await coordinator.QuetTatCaCameraAsync(batBuoc: true);
        Assert.Equal(TrangThaiKetNoiCameraCongKhai.MatKetNoi, store.Lay(4)!.TrangThaiKetNoi);
        Assert.Single(thongBao.TinAdmin);
        Assert.Contains("mất kết nối", thongBao.TinAdmin[0], StringComparison.OrdinalIgnoreCase);
        Assert.Contains(realtime.SuKien, e => e.CameraId == 4 && e.TrangThaiKetNoi == TrangThaiKetNoiCameraCongKhai.MatKetNoi);
    }

    private sealed class FakeClock(DateTime bayGio) : IClock
    {
        public DateTime BayGio { get; set; } = bayGio;
    }

    private sealed class FakeGatewayClient(Func<CameraThongTin, KetQuaLayKhung> handler) : ICameraGatewayClient
    {
        public Task<bool> DongBoLuongAsync(CameraThongTin camera, CancellationToken ct = default) => Task.FromResult(true);
        public Task<KetQuaLayKhung> ChupKhungHinhAsync(CameraThongTin camera, CancellationToken ct = default) => Task.FromResult(handler(camera));
        public Task<KetQuaWebRtc> GuiWebRtcOfferAsync(CameraThongTin camera, string sdpOffer, CancellationToken ct = default) =>
            Task.FromResult(new KetQuaWebRtc(true, "v=0", null));
        public Task<HttpResponseMessage?> MoLuongMjpegAsync(CameraThongTin camera, CancellationToken ct = default) =>
            Task.FromResult<HttpResponseMessage?>(null);
    }

    private sealed class FakeBoXuLyAiCamera : IBoXuLyAiCamera
    {
        public ConcurrentBag<int> CameraKhuDaChay { get; } = new();
        public ConcurrentBag<int> KhuODaChay { get; } = new();

        public async Task<KetQuaAiCamera> XuLyCameraKhuAsync(int cameraId, byte[] anhJpeg, CancellationToken ct)
        {
            await Task.Delay(10, ct);
            CameraKhuDaChay.Add(cameraId);
            return new KetQuaAiCamera(true, "Không thấy biển số", 10);
        }

        public async Task<KetQuaAiCamera> XuLyCameraOAsync(int khuId, byte[] anhJpeg, CancellationToken ct)
        {
            await Task.Delay(10, ct);
            KhuODaChay.Add(khuId);
            return new KetQuaAiCamera(true, "Trống 5 · Có xe 3", 10);
        }
    }

    private sealed class FakeDayTrangThaiCamera : IDayTrangThaiCamera
    {
        public ConcurrentBag<TrangThaiCameraRuntimeDto> SuKien { get; } = new();
        public Task DayTrangThaiAsync(TrangThaiCameraRuntimeDto trangThai, CancellationToken ct = default)
        {
            SuKien.Add(trangThai);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeThongBaoAdmin : IThongBaoModule
    {
        public List<string> TinAdmin { get; } = new();
        public Task GuiAsync(int taiKhoanId, string loai, string noiDung, DichThongBao? dich = null, CancellationToken ct = default) => Task.CompletedTask;
        public Task GuiNhieuAsync(IEnumerable<int> taiKhoanIds, string loai, string noiDung, DichThongBao? dich = null, CancellationToken ct = default) => Task.CompletedTask;
        public Task GuiChoMoiAdminAsync(string loai, string noiDung, DichThongBao? dich = null, CancellationToken ct = default)
        {
            lock (TinAdmin) TinAdmin.Add(noiDung);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeBaiXeCameraModule : IBaiXeModule
    {
        private readonly IClock _clock;
        private readonly ConcurrentDictionary<int, NhaXe.Modules.BaiXe.Domain.Camera> _cams = new();

        public FakeBaiXeCameraModule(IClock clock, IEnumerable<CameraThongTin> ds)
        {
            _clock = clock;
            foreach (var item in ds)
            {
                var c = NhaXe.Modules.BaiXe.Domain.Camera.Tao(item.KhuId, item.Ten, item.NguonAnh, item.DangBat);
                c.DatVaiTro(item.VaiTro);
                typeof(NhaXe.Modules.BaiXe.Domain.Camera).GetProperty("Id")!.SetValue(c, item.Id);
                _cams[item.Id] = c;
            }
        }

        public Task CapNhatTrangThaiOAsync(int oId, string trangThai, CancellationToken ct = default) => Task.CompletedTask;
        public Task<IReadOnlyList<KhuThongTin>> LayKhuAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<KhuThongTin>>(Array.Empty<KhuThongTin>());
        public Task<CameraThongTin?> LayCameraAsync(int cameraId, CancellationToken ct = default) =>
            Task.FromResult(_cams.TryGetValue(cameraId, out var c) ? ToDto(c) : null);
        public Task<IReadOnlyList<CameraThongTin>> LayTatCaCameraAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<CameraThongTin>>(_cams.Values.OrderBy(x => x.Id).Select(ToDto).ToList());
        public Task<DuongDiDto?> TimDuongAsync(int khuId, CancellationToken ct = default) =>
            Task.FromResult<DuongDiDto?>(null);

        public Task<KetQuaCapNhatTrangThaiCamera?> CapNhatTrangThaiKetNoiCameraAsync(
            int cameraId, bool thanhCong, string? loi, int nguongMatKetNoi = 3, CancellationToken ct = default)
        {
            if (!_cams.TryGetValue(cameraId, out var c)) return Task.FromResult<KetQuaCapNhatTrangThaiCamera?>(null);
            lock (c)
            {
                var truoc = c.TrangThaiKetNoi;
                var loiTruoc = c.LoiKetNoi;
                bool vuaMat = false, vuaKhoiPhuc = false;
                if (thanhCong) vuaKhoiPhuc = c.GhiKetNoiThanhCong(_clock.BayGio);
                else vuaMat = c.GhiKetNoiLoi(loi, _clock.BayGio, nguongMatKetNoi);
                var thayDoi = truoc != c.TrangThaiKetNoi || !string.Equals(loiTruoc, c.LoiKetNoi, StringComparison.Ordinal);
                return Task.FromResult<KetQuaCapNhatTrangThaiCamera?>(
                    new KetQuaCapNhatTrangThaiCamera(ToDto(c), thayDoi, vuaMat, vuaKhoiPhuc));
            }
        }

        private static CameraThongTin ToDto(NhaXe.Modules.BaiXe.Domain.Camera c) =>
            new(c.Id, c.KhuId, c.Ten, c.VaiTro, c.DangBat, c.NguonAnh,
                c.TrangThaiKetNoi, c.LoiKetNoi, c.KetNoiCuoiLuc, c.KiemTraCuoiLuc, c.SoLoiLienTiep);
    }
}
