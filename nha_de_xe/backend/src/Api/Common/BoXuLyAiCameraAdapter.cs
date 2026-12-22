using System.Diagnostics;
using NhaXe.Camera;
using NhaXe.Modules.BaiXe.Application;
using NhaXe.Modules.TimXe.Application;

namespace NhaXe.Api.Common;

/// <summary>Cầu nối từ CameraAiCoordinator sang use case AI của TimXe (biển số khu) và BaiXe (ô trống PKLot).</summary>
public sealed class BoXuLyAiCameraAdapter(XuLyCameraKhuUseCase cameraKhu, NhanDienOCameraUseCase cameraO) : IBoXuLyAiCamera
{
    public async Task<KetQuaAiCamera> XuLyCameraKhuAsync(int cameraId, byte[] anhJpeg, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        var kq = await cameraKhu.ThucHienAsync(cameraId, null, anhJpeg, "image/jpeg", ct, tuDong: true);
        sw.Stop();
        var tomTat = kq.KetQua == KetQuaCamera.KhongThayBien
            ? "Không thấy biển số"
            : string.IsNullOrWhiteSpace(kq.BienSo)
                ? kq.ThongDiep
                : $"{kq.BienSo}: {kq.ThongDiep}";
        return new KetQuaAiCamera(true, tomTat, (int)sw.ElapsedMilliseconds);
    }

    public async Task<KetQuaAiCamera> XuLyCameraOAsync(int khuId, byte[] anhJpeg, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        var kq = await cameraO.ThucHienAsync(khuId, anhJpeg, apDung: true, ct);
        sw.Stop();
        return new KetQuaAiCamera(
            true,
            $"Trống {kq.SoKhungTrong} · Có xe {kq.SoKhungCoXe} (cập nhật {kq.SoODaCapNhat} ô)",
            (int)sw.ElapsedMilliseconds);
    }
}
