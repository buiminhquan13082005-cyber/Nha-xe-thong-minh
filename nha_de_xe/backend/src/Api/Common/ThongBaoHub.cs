using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using NhaXe.Camera;
using NhaXe.Modules.ThongBao.Application;

namespace NhaXe.Api.Common;

/// <summary>
/// Kết nối thời gian thực (SignalR, WebSocket qua NGINX /hub/).
/// - Mỗi máy đăng nhập vào nhóm "tk-{id}" của tài khoản mình để nhận sự kiện "thongBao".
/// - ADMIN và BAO_VE tự động vào nhóm "giam-sat-camera" để nhận sự kiện "cameraTrangThai" ngay khi camera đổi trạng thái
///   kết nối (TRUC_TUYEN / LOI_KET_NOI / MAT_KET_NOI / TAM_TAT) hoặc có kết quả quét AI mới.
/// </summary>
[Authorize(Roles = "ADMIN,USER,BAO_VE")]
public class ThongBaoHub : Hub
{
    public const string NhomGiamSatCamera = "giam-sat-camera";
    public static string Nhom(int taiKhoanId) => $"tk-{taiKhoanId}";

    public override async Task OnConnectedAsync()
    {
        if (int.TryParse(Context.User?.FindFirst("sub")?.Value, out var id))
            await Groups.AddToGroupAsync(Context.ConnectionId, Nhom(id));
        if (Context.User?.IsInRole("ADMIN") == true || Context.User?.IsInRole("BAO_VE") == true)
            await Groups.AddToGroupAsync(Context.ConnectionId, NhomGiamSatCamera);
        await base.OnConnectedAsync();
    }
}

public class DaySignalR(IHubContext<ThongBaoHub> hub) : IDayThoiGianThuc
{
    /// <summary>Mỗi người nhận một gói riêng vì id thông báo khác nhau: { id, loai, noiDung, hanhDong, thamChieuId }.</summary>
    public Task DayAsync(IReadOnlyList<TinDay> ds, CancellationToken ct) =>
        Task.WhenAll(ds.Select(t => hub.Clients.Group(ThongBaoHub.Nhom(t.TaiKhoanId)).SendAsync("thongBao",
            new { id = t.Id, loai = t.Loai, noiDung = t.NoiDung, hanhDong = t.HanhDong, thamChieuId = t.ThamChieuId }, ct)));
}

public class DayTrangThaiCameraSignalR(IHubContext<ThongBaoHub> hub) : IDayTrangThaiCamera
{
    public Task DayTrangThaiAsync(TrangThaiCameraRuntimeDto trangThai, CancellationToken ct = default) =>
        hub.Clients.Group(ThongBaoHub.NhomGiamSatCamera).SendAsync("cameraTrangThai", trangThai, ct);
}
