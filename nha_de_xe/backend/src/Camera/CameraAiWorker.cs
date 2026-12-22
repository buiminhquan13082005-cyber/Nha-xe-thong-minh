using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NhaXe.Modules.BaiXe.Contracts;
using NhaXe.SharedKernel;

namespace NhaXe.Camera;

public record KetQuaAiCamera(bool ThanhCong, string TomTat, int ThoiGianMs);

public record KetQuaQuetDongThoiDto(
    int TongCameraBat,
    int SoCameraDaQuet,
    int SoTrucTuyen,
    int SoLoiHoacMatKetNoi,
    IReadOnlyList<TrangThaiCameraRuntimeDto> ChiTiet);

/// <summary>Cổng DIP để NhaXe.Camera gọi vào pipeline AI của TimXe (biển số khu) và BaiXe (ô trống PKLot).</summary>
public interface IBoXuLyAiCamera
{
    Task<KetQuaAiCamera> XuLyCameraKhuAsync(int cameraId, byte[] anhJpeg, CancellationToken ct);
    Task<KetQuaAiCamera> XuLyCameraOAsync(int khuId, byte[] anhJpeg, CancellationToken ct);
}

/// <summary>
/// Điều phối quét kết nối & nhận diện AI ĐỒNG THỜI trên tất cả camera đang bật.
/// - Mỗi camera có khoá riêng tránh chồng chéo; nhiều camera chạy song song với độ song song giới hạn (SoCameraAiDongThoi).
/// - Camera KHU_VAO / KHU_RA / LOI_VAO_KHU chạy AI đọc biển (Model A + PaddleOCR).
/// - Camera GIAM_SAT chạy AI nhận diện ô trống/có xe (PKLot).
/// - Mọi lỗi kết nối / mất kết nối đều được đồng bộ vào DB, SignalR và cảnh báo Admin.
/// </summary>
public sealed class CameraAiCoordinator
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ICameraGatewayClient _gateway;
    private readonly ICameraTrangThaiStore _store;
    private readonly CameraGatewayOptions _opt;
    private readonly IClock _clock;
    private readonly ILogger<CameraAiCoordinator> _log;
    private readonly ConcurrentDictionary<int, byte> _dangChay = new();
    private readonly ConcurrentDictionary<int, DateTime> _lanQuetCuoi = new();

    public CameraAiCoordinator(
        IServiceScopeFactory scopes,
        ICameraGatewayClient gateway,
        ICameraTrangThaiStore store,
        CameraGatewayOptions opt,
        IClock clock,
        ILogger<CameraAiCoordinator> log)
    {
        _scopes = scopes;
        _gateway = gateway;
        _store = store;
        _opt = opt;
        _clock = clock;
        _log = log;
    }

    public async Task<KetQuaQuetDongThoiDto> QuetTatCaCameraAsync(bool batBuoc, CancellationToken ct = default)
    {
        IReadOnlyList<CameraThongTin> dsCamera;
        using (var scope = _scopes.CreateScope())
        {
            var baiXe = scope.ServiceProvider.GetRequiredService<IBaiXeModule>();
            dsCamera = await baiXe.LayTatCaCameraAsync(ct);
        }

        var bayGio = _clock.BayGio;
        var cameraBat = dsCamera.Where(c => c.DangBat).ToList();
        var canQuet = cameraBat.Where(c => batBuoc || DenLuotQuet(c, bayGio)).ToList();

        var ketQua = new ConcurrentBag<TrangThaiCameraRuntimeDto>();
        var songSong = Math.Max(1, _opt.SoCameraAiDongThoi);

        await Parallel.ForEachAsync(canQuet, new ParallelOptions
        {
            MaxDegreeOfParallelism = songSong,
            CancellationToken = ct
        }, async (cam, token) =>
        {
            if (!_dangChay.TryAdd(cam.Id, 0)) return;
            try
            {
                _lanQuetCuoi[cam.Id] = bayGio;
                var tt = await XuLyMotCameraAsync(cam, chayAi: true, token);
                if (tt is not null) ketQua.Add(tt);
            }
            finally
            {
                _dangChay.TryRemove(cam.Id, out _);
            }
        });

        var danhSach = ketQua.OrderBy(x => x.CameraId).ToList();
        return new KetQuaQuetDongThoiDto(
            cameraBat.Count,
            danhSach.Count,
            danhSach.Count(x => x.TrangThaiKetNoi == TrangThaiKetNoiCameraCongKhai.TrucTuyen),
            danhSach.Count(x => x.TrangThaiKetNoi is TrangThaiKetNoiCameraCongKhai.LoiKetNoi or TrangThaiKetNoiCameraCongKhai.MatKetNoi),
            danhSach);
    }

    public async Task<TrangThaiCameraRuntimeDto?> KiemTraMotCameraAsync(int cameraId, CancellationToken ct = default)
    {
        CameraThongTin? cam;
        using (var scope = _scopes.CreateScope())
        {
            var baiXe = scope.ServiceProvider.GetRequiredService<IBaiXeModule>();
            cam = await baiXe.LayCameraAsync(cameraId, ct);
        }
        if (cam is null) return null;
        return await XuLyMotCameraAsync(cam, chayAi: false, ct);
    }

    private bool DenLuotQuet(CameraThongTin cam, DateTime bayGio)
    {
        if (!_lanQuetCuoi.TryGetValue(cam.Id, out var cuoi)) return true;
        var chuKy = cam.VaiTro == VaiTroCameraCongKhai.GiamSat
            ? Math.Max(2, _opt.ChuKyQuetOTrongGiay)
            : Math.Max(1, _opt.ChuKyQuetAiGiay);
        return (bayGio - cuoi).TotalSeconds >= chuKy;
    }

    private async Task<TrangThaiCameraRuntimeDto?> XuLyMotCameraAsync(CameraThongTin cam, bool chayAi, CancellationToken ct)
    {
        using var scope = _scopes.CreateScope();
        var dongBo = scope.ServiceProvider.GetRequiredService<CameraDongBoTrangThaiService>();
        var khung = await _gateway.ChupKhungHinhAsync(cam, ct);

        if (khung.AnhJpeg is not { Length: > 0 })
        {
            return await dongBo.DongBoAsync(cam, thanhCong: false, khung.Loi ?? "Không đọc được khung hình từ camera.", ct: ct);
        }

        string? tomTatAi = null;
        DateTime? lucAi = null;
        int? msAi = null;

        if (chayAi)
        {
            var boAi = scope.ServiceProvider.GetService<IBoXuLyAiCamera>();
            if (boAi is not null)
            {
                var sw = Stopwatch.StartNew();
                try
                {
                    var kqAi = cam.VaiTro == VaiTroCameraCongKhai.GiamSat
                        ? await boAi.XuLyCameraOAsync(cam.KhuId, khung.AnhJpeg, ct)
                        : await boAi.XuLyCameraKhuAsync(cam.Id, khung.AnhJpeg, ct);
                    sw.Stop();
                    tomTatAi = kqAi.TomTat;
                    lucAi = _clock.BayGio;
                    msAi = kqAi.ThoiGianMs > 0 ? kqAi.ThoiGianMs : (int)sw.ElapsedMilliseconds;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    sw.Stop();
                    _log.LogWarning(ex, "Chạy AI cho camera #{Id} ({Ten}) gặp lỗi", cam.Id, cam.Ten);
                    tomTatAi = $"Lỗi AI: {ex.Message}";
                    lucAi = _clock.BayGio;
                    msAi = (int)sw.ElapsedMilliseconds;
                }
            }
        }

        return await dongBo.DongBoAsync(cam, thanhCong: true, loi: null, khungJpeg: khung.AnhJpeg, aiKetQua: tomTatAi, aiLuc: lucAi, aiMs: msAi, ct: ct);
    }
}

/// <summary>Tác vụ nền chạy liên tục để kiểm tra kết nối và nhận diện AI đồng thời trên tất cả camera.</summary>
public sealed class CameraAiWorker(
    CameraAiCoordinator coordinator,
    CameraGatewayOptions opt,
    ILogger<CameraAiWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        if (!opt.BatTuDongAi)
        {
            log.LogInformation("CameraAiWorker đang tắt theo cấu hình CameraGateway:BatTuDongAi=false.");
            return;
        }

        // Chờ API khởi động xong rồi mới bắt đầu vòng quét
        try { await Task.Delay(TimeSpan.FromSeconds(2), stop); }
        catch (OperationCanceledException) { return; }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        while (await timer.WaitForNextTickAsync(stop))
        {
            try
            {
                await coordinator.QuetTatCaCameraAsync(batBuoc: false, stop);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogWarning(ex, "Vòng quét AI đồng thời trên các camera gặp lỗi, thử lại chu kỳ sau.");
            }
        }
    }
}
