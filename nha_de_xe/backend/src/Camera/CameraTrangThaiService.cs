using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using NhaXe.Modules.BaiXe.Contracts;
using NhaXe.Modules.ThongBao.Contracts;

namespace NhaXe.Camera;

/// <summary>Trạng thái vận hành tức thời của một camera (kết nối + lần quét AI gần nhất + khung hình đệm).</summary>
public record TrangThaiCameraRuntimeDto(
    int CameraId,
    int KhuId,
    string Ten,
    string VaiTro,
    bool DangBat,
    string TrangThaiKetNoi,
    string? LoiKetNoi,
    DateTime? KetNoiCuoiLuc,
    DateTime? KiemTraCuoiLuc,
    int SoLoiLienTiep,
    string? AiKetQuaCuoi = null,
    DateTime? AiLuc = null,
    int? AiMs = null);

public interface IDayTrangThaiCamera
{
    Task DayTrangThaiAsync(TrangThaiCameraRuntimeDto trangThai, CancellationToken ct = default);
}

public sealed class DayTrangThaiCameraRong : IDayTrangThaiCamera
{
    public Task DayTrangThaiAsync(TrangThaiCameraRuntimeDto trangThai, CancellationToken ct = default) => Task.CompletedTask;
}

/// <summary>Bộ nhớ đệm trạng thái tức thời và khung hình JPEG gần nhất của các camera trên instance API hiện tại.</summary>
public interface ICameraTrangThaiStore
{
    void CapNhat(TrangThaiCameraRuntimeDto trangThai, byte[]? khungJpeg = null);
    TrangThaiCameraRuntimeDto? Lay(int cameraId);
    IReadOnlyList<TrangThaiCameraRuntimeDto> LayTatCa();
    byte[]? LayKhungGanNhat(int cameraId);
}

public sealed class CameraTrangThaiStore : ICameraTrangThaiStore
{
    private readonly ConcurrentDictionary<int, TrangThaiCameraRuntimeDto> _trangThai = new();
    private readonly ConcurrentDictionary<int, byte[]> _khung = new();

    public void CapNhat(TrangThaiCameraRuntimeDto trangThai, byte[]? khungJpeg = null)
    {
        _trangThai[trangThai.CameraId] = trangThai;
        if (khungJpeg is { Length: > 0 }) _khung[trangThai.CameraId] = khungJpeg;
    }

    public TrangThaiCameraRuntimeDto? Lay(int cameraId) => _trangThai.GetValueOrDefault(cameraId);

    public IReadOnlyList<TrangThaiCameraRuntimeDto> LayTatCa() => _trangThai.Values.OrderBy(x => x.CameraId).ToList();

    public byte[]? LayKhungGanNhat(int cameraId) => _khung.GetValueOrDefault(cameraId);
}

/// <summary>
/// Đồng bộ trạng thái kết nối camera (mất kết nối / lỗi kết nối / trực tuyến) giữa:
/// 1) CSDL (dbo.camera qua IBaiXeModule), 2) Bộ nhớ runtime + khung hình đệm,
/// 3) SignalR tới màn hình bảo vệ & Admin, 4) Hộp thư cảnh báo Admin khi chuyển sang MAT_KET_NOI hoặc khôi phục.
/// </summary>
public sealed class CameraDongBoTrangThaiService(
    IBaiXeModule baiXe,
    IThongBaoModule thongBao,
    ICameraTrangThaiStore store,
    IDayTrangThaiCamera dayRealtime,
    CameraGatewayOptions options,
    ILogger<CameraDongBoTrangThaiService> log)
{
    public async Task<TrangThaiCameraRuntimeDto?> DongBoAsync(
        CameraThongTin camera,
        bool thanhCong,
        string? loi,
        byte[]? khungJpeg = null,
        string? aiKetQua = null,
        DateTime? aiLuc = null,
        int? aiMs = null,
        CancellationToken ct = default)
    {
        var kq = await baiXe.CapNhatTrangThaiKetNoiCameraAsync(camera.Id, thanhCong, loi, options.NguongLoiMatKetNoi, ct);
        if (kq is null) return null;

        var cu = store.Lay(camera.Id);
        var dto = new TrangThaiCameraRuntimeDto(
            kq.Camera.Id,
            kq.Camera.KhuId,
            kq.Camera.Ten,
            kq.Camera.VaiTro,
            kq.Camera.DangBat,
            kq.Camera.TrangThaiKetNoi,
            kq.Camera.LoiKetNoi,
            kq.Camera.KetNoiCuoiLuc,
            kq.Camera.KiemTraCuoiLuc,
            kq.Camera.SoLoiLienTiep,
            aiKetQua ?? cu?.AiKetQuaCuoi,
            aiLuc ?? cu?.AiLuc,
            aiMs ?? cu?.AiMs);

        store.CapNhat(dto, khungJpeg);

        if (kq.TrangThaiThayDoi || aiKetQua is not null)
        {
            try { await dayRealtime.DayTrangThaiAsync(dto, ct); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            { log.LogWarning(ex, "Đẩy trạng thái camera #{Id} qua SignalR lỗi", camera.Id); }
        }

        if (kq.VuaMatKetNoi)
        {
            try
            {
                await thongBao.GuiChoMoiAdminAsync(
                    LoaiThongBao.DoiSoat,
                    $"Camera {kq.Camera.Ten} (#{kq.Camera.Id}) mất kết nối sau {kq.Camera.SoLoiLienTiep} lần thử: {kq.Camera.LoiKetNoi ?? "không phản hồi"}.",
                    new DichThongBao(HanhDongThongBao.XemCameraKhu),
                    ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            { log.LogWarning(ex, "Gửi cảnh báo mất kết nối camera #{Id} lỗi", camera.Id); }
        }
        else if (kq.VuaKhoiPhuc)
        {
            try
            {
                await thongBao.GuiChoMoiAdminAsync(
                    LoaiThongBao.DoiSoat,
                    $"Camera {kq.Camera.Ten} (#{kq.Camera.Id}) đã kết nối lại bình thường.",
                    new DichThongBao(HanhDongThongBao.XemCameraKhu),
                    ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            { log.LogWarning(ex, "Gửi thông báo khôi phục camera #{Id} lỗi", camera.Id); }
        }

        return dto;
    }
}
