using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NhaXe.Modules.BaiXe.Application;

namespace NhaXe.Api.Modules.BaiXe;

/// <summary>
/// Camera giám sát ô đỗ khu ô tô + AI PKLot (YOLOv8n trống / có xe). Admin tải ảnh camera, gán khung cho từng ô một lần,
/// sau đó mỗi ảnh mới cập nhật trạng thái các ô (nguồn AI). Controller mỏng: chỉ chuyển request sang use case.
/// </summary>
[ApiController]
[Authorize(Roles = "ADMIN")]
[Route("api/admin/camera-o")]
[Tags("7. BaiXe · Admin: camera ô đỗ (AI PKLot)")]
public class AdminCameraOController : ControllerBase
{
    [HttpGet("khu/{khuId:int}")]
    public Task<IReadOnlyList<OCameraDto>> Xem(int khuId, [FromServices] XemVungOUseCase uc, CancellationToken ct) => uc.ThucHienAsync(khuId, ct);

    /// <summary>apDung = false: chỉ xem AI thấy gì. apDung = true: cập nhật trạng thái các ô đã gán vùng.</summary>
    [HttpPost("khu/{khuId:int}/nhan-dien"), Consumes("multipart/form-data"), RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<KetQuaNhanDienODto> NhanDien(int khuId, IFormFile? anh, [FromQuery] bool apDung,
                                                   [FromServices] NhanDienOCameraUseCase uc, CancellationToken ct)
    {
        byte[]? bytes = null;
        if (anh is { Length: > 0 })
        {
            using var ms = new MemoryStream();
            await anh.CopyToAsync(ms, ct);
            bytes = ms.ToArray();
        }
        return await uc.ThucHienAsync(khuId, bytes, apDung, ct);
    }

    [HttpPut("khu/{khuId:int}/vung")]
    public async Task<object> GanVung(int khuId, [FromBody] GanVungOLenh lenh, [FromServices] GanVungOUseCase uc, CancellationToken ct) =>
        new { soO = await uc.ThucHienAsync(khuId, lenh, ct) };
}
