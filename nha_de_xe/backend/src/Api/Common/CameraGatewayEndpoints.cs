using System.Text;
using Microsoft.AspNetCore.Http.Features;
using NhaXe.Camera;
using NhaXe.Modules.BaiXe.Contracts;

namespace NhaXe.Api.Common;

/// <summary>
/// Endpoint gateway phát video WebRTC / MJPEG / khung hình JPEG và đồng bộ trạng thái camera cho ADMIN và BAO_VE.
/// Trình duyệt không bao giờ kết nối thẳng tới URL RTSP/NVR chứa mật khẩu; mọi luồng đều đi qua gateway có xác thực JWT.
/// </summary>
public static class CameraGatewayEndpoints
{
    public static void MapCameraGatewayEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/camera-gateway")
            .RequireAuthorization(p => p.RequireRole("ADMIN", "BAO_VE"))
            .WithTags("7. BaiXe · Camera Gateway (WebRTC / MJPEG)");

        // 1. Trạng thái kết nối & AI của toàn bộ camera (kết hợp CSDL + bộ nhớ runtime)
        group.MapGet("/trang-thai", async (IBaiXeModule baiXe, ICameraTrangThaiStore store, CancellationToken ct) =>
        {
            var ds = await baiXe.LayTatCaCameraAsync(ct);
            var kq = ds.Select(c =>
            {
                var rt = store.Lay(c.Id);
                return new TrangThaiCameraRuntimeDto(
                    c.Id, c.KhuId, c.Ten, c.VaiTro, c.DangBat,
                    c.TrangThaiKetNoi, c.LoiKetNoi, c.KetNoiCuoiLuc, c.KiemTraCuoiLuc, c.SoLoiLienTiep,
                    rt?.AiKetQuaCuoi, rt?.AiLuc, rt?.AiMs);
            }).ToList();
            return Results.Ok(kq);
        });

        // 2. WebRTC (WHEP): trình duyệt gửi SDP offer (application/sdp) → gateway chuyển tới go2rtc → trả SDP answer
        group.MapPost("/{cameraId:int}/webrtc", async (
            int cameraId,
            HttpRequest req,
            IBaiXeModule baiXe,
            ICameraGatewayClient gateway,
            CameraDongBoTrangThaiService dongBo,
            CancellationToken ct) =>
        {
            var cam = await baiXe.LayCameraAsync(cameraId, ct);
            if (cam is null) return Results.NotFound(new { ma = "KHONG_TIM_THAY_CAMERA", thongDiep = "Không tìm thấy camera." });
            if (!cam.DangBat) return Results.Conflict(new { ma = "CAMERA_DANG_TAT", thongDiep = "Camera đang tắt." });

            using var reader = new StreamReader(req.Body, Encoding.UTF8);
            var offer = await reader.ReadToEndAsync(ct);
            var kq = await gateway.GuiWebRtcOfferAsync(cam, offer, ct);
            if (!kq.ThanhCong || string.IsNullOrWhiteSpace(kq.SdpAnswer))
            {
                await dongBo.DongBoAsync(cam, thanhCong: false, kq.Loi ?? "Không thiết lập được phiên WebRTC.", ct: ct);
                return Results.Json(
                    new { ma = "LOI_WEBRTC_GATEWAY", thongDiep = kq.Loi ?? "Không thiết lập được luồng WebRTC." },
                    statusCode: StatusCodes.Status502BadGateway);
            }

            await dongBo.DongBoAsync(cam, thanhCong: true, loi: null, ct: ct);
            return Results.Content(kq.SdpAnswer, "application/sdp", Encoding.UTF8);
        });

        // 3. Khung hình JPEG gần nhất (dùng cho xem nhanh hoặc fallback snapshot)
        group.MapGet("/{cameraId:int}/frame.jpg", async (
            int cameraId,
            HttpResponse resp,
            IBaiXeModule baiXe,
            ICameraGatewayClient gateway,
            ICameraTrangThaiStore store,
            CameraDongBoTrangThaiService dongBo,
            CancellationToken ct) =>
        {
            var cam = await baiXe.LayCameraAsync(cameraId, ct);
            if (cam is null) return Results.NotFound(new { ma = "KHONG_TIM_THAY_CAMERA", thongDiep = "Không tìm thấy camera." });
            if (!cam.DangBat) return Results.Conflict(new { ma = "CAMERA_DANG_TAT", thongDiep = "Camera đang tắt." });

            var khung = await gateway.ChupKhungHinhAsync(cam, ct);
            if (khung.AnhJpeg is { Length: > 0 })
            {
                await dongBo.DongBoAsync(cam, thanhCong: true, loi: null, khungJpeg: khung.AnhJpeg, ct: ct);
                resp.Headers.CacheControl = "no-store, no-cache, must-revalidate";
                return Results.File(khung.AnhJpeg, "image/jpeg");
            }

            await dongBo.DongBoAsync(cam, thanhCong: false, khung.Loi ?? "Không lấy được khung hình.", ct: ct);
            var dem = store.LayKhungGanNhat(cameraId);
            if (dem is { Length: > 0 })
            {
                resp.Headers.CacheControl = "no-store, no-cache, must-revalidate";
                resp.Headers["X-Camera-Stale"] = "1";
                return Results.File(dem, "image/jpeg");
            }
            return Results.Json(
                new { ma = "LOI_KET_NOI_CAMERA", thongDiep = khung.Loi ?? "Không kết nối được camera." },
                statusCode: StatusCodes.Status502BadGateway);
        });

        // 4. Luồng MJPEG (multipart/x-mixed-replace): ưu tiên proxy từ go2rtc hoặc HTTP MJPEG trực tiếp;
        // nếu nguồn chỉ là snapshot/RTSP chưa có go2rtc thì tự phát vòng lặp JPEG multipart để trình duyệt xem mượt.
        group.MapGet("/{cameraId:int}/mjpeg", async (
            int cameraId,
            HttpContext ctx,
            IBaiXeModule baiXe,
            ICameraGatewayClient gateway,
            CameraDongBoTrangThaiService dongBo,
            CancellationToken ct) =>
        {
            var cam = await baiXe.LayCameraAsync(cameraId, ct);
            if (cam is null)
            {
                ctx.Response.StatusCode = StatusCodes.Status404NotFound;
                await ctx.Response.WriteAsJsonAsync(new { ma = "KHONG_TIM_THAY_CAMERA", thongDiep = "Không tìm thấy camera." }, ct);
                return;
            }
            if (!cam.DangBat)
            {
                ctx.Response.StatusCode = StatusCodes.Status409Conflict;
                await ctx.Response.WriteAsJsonAsync(new { ma = "CAMERA_DANG_TAT", thongDiep = "Camera đang tắt." }, ct);
                return;
            }

            ctx.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();
            ctx.Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
            ctx.Response.Headers["X-Accel-Buffering"] = "no";

            using var upstream = await gateway.MoLuongMjpegAsync(cam, ct);
            if (upstream is not null)
            {
                var contentType = upstream.Content.Headers.ContentType?.ToString();
                ctx.Response.ContentType = string.IsNullOrWhiteSpace(contentType)
                    ? "multipart/x-mixed-replace; boundary=frame"
                    : contentType;
                await dongBo.DongBoAsync(cam, thanhCong: true, loi: null, ct: ct);
                await using var stream = await upstream.Content.ReadAsStreamAsync(ct);
                try { await stream.CopyToAsync(ctx.Response.Body, ct); }
                catch (OperationCanceledException) { }
                return;
            }

            // Fallback: tự phát luồng MJPEG từ khung hình chụp định kỳ (hoạt động với cả snapshot HTTP, FFmpeg RTSP và ảnh mẫu)
            var khungDau = await gateway.ChupKhungHinhAsync(cam, ct);
            if (khungDau.AnhJpeg is not { Length: > 0 })
            {
                await dongBo.DongBoAsync(cam, thanhCong: false, khungDau.Loi ?? "Không mở được luồng MJPEG.", ct: ct);
                ctx.Response.StatusCode = StatusCodes.Status502BadGateway;
                await ctx.Response.WriteAsJsonAsync(new { ma = "LOI_KET_NOI_CAMERA", thongDiep = khungDau.Loi ?? "Không mở được luồng MJPEG." }, ct);
                return;
            }

            ctx.Response.ContentType = "multipart/x-mixed-replace; boundary=nhaxeframe";
            await dongBo.DongBoAsync(cam, thanhCong: true, loi: null, khungJpeg: khungDau.AnhJpeg, ct: ct);
            await GhiKhungMjpegAsync(ctx.Response.Body, khungDau.AnhJpeg, ct);

            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(1200));
            try
            {
                while (await timer.WaitForNextTickAsync(ct))
                {
                    var k = await gateway.ChupKhungHinhAsync(cam, ct);
                    if (k.AnhJpeg is { Length: > 0 })
                    {
                        await GhiKhungMjpegAsync(ctx.Response.Body, k.AnhJpeg, ct);
                    }
                    else
                    {
                        await dongBo.DongBoAsync(cam, thanhCong: false, k.Loi ?? "Mất kết nối trong khi phát MJPEG.", ct: ct);
                        break;
                    }
                }
            }
            catch (OperationCanceledException) { }
        });
    }

    private static async Task GhiKhungMjpegAsync(Stream output, byte[] jpeg, CancellationToken ct)
    {
        var header = Encoding.ASCII.GetBytes($"--nhaxeframe\r\nContent-Type: image/jpeg\r\nContent-Length: {jpeg.Length}\r\n\r\n");
        await output.WriteAsync(header, ct);
        await output.WriteAsync(jpeg, ct);
        await output.WriteAsync("\r\n"u8.ToArray(), ct);
        await output.FlushAsync(ct);
    }
}
