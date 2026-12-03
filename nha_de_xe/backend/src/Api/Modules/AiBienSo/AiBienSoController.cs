using System.Globalization;
using System.IO.Compression;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NhaXe.Modules.AiBienSo.Application;
using NhaXe.Modules.AiBienSo.Contracts;
using NhaXe.Api.Common;
using NhaXe.Modules.CongRaVao.Application;
namespace NhaXe.Api.Modules.AiBienSo;

/// <summary>Form lưu mẫu huấn luyện biển số. Gom file và các trường form vào một DTO để Swagger mô tả multipart/form-data chính xác.</summary>
public sealed class LuuMauHuanLuyenYeuCau
{
    public IFormFile? Anh { get; set; }
    public string BienSoAiDoc { get; set; } = string.Empty;
    public decimal DoTinCay { get; set; }
    public string BienSoDung { get; set; } = string.Empty;
    public string Cong { get; set; } = string.Empty;
    public int? LuotGuiId { get; set; }
}

[ApiController, Authorize(Roles = "ADMIN")]
[Route("api/admin/ai-bien-so"), Tags("4. AI biển số")]
public class AiBienSoController : ControllerBase
{
    [HttpPut("nhan-dien"), Consumes("multipart/form-data")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<KetQuaDocBienSo> Doc(IFormFile anh, [FromServices] DocAnhTaiLenUseCase uc, CancellationToken ct)
    {
        await using var stream = anh.OpenReadStream();
        return await uc.ThucHienAsync(stream, anh.Length, anh.ContentType, ct);
    }

    /// <summary>Lưu cặp biển AI đọc / biển Admin xác nhận cùng ảnh camera làm mẫu huấn luyện.</summary>
    [HttpPost("du-lieu-huan-luyen"), Consumes("multipart/form-data")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> LuuMau([FromForm] LuuMauHuanLuyenYeuCau yc,
        [FromServices] LuuDuLieuHuanLuyenBienSoUseCase uc, CancellationToken ct)
    {
        if (yc.Anh is null) return BadRequest(new { ma = "THIEU_ANH", thongDiep = "Cần ảnh camera để lưu mẫu." });
        await using var ms = new MemoryStream();
        await yc.Anh.CopyToAsync(ms, ct);
        await uc.ThucHienAsync(User.TaiKhoanId(), yc.BienSoAiDoc, yc.DoTinCay, yc.BienSoDung,
            ms.ToArray(), yc.Anh.ContentType, yc.LuotGuiId, yc.Cong, ct);
        return Accepted();
    }

    /// <summary>Xuất ảnh và labels.csv để nhóm AI dùng huấn luyện / đánh giá lại mô hình.</summary>
    [HttpGet("xuat-du-lieu-huan-luyen")]
    public async Task<IActionResult> XuatMau([FromServices] XuatDuLieuHuanLuyenBienSoUseCase uc,
        [FromServices] IKhoAnhCong khoAnh, CancellationToken ct)
    {
        var ds = await uc.ThucHienAsync(ct);
        await using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true, Encoding.UTF8))
        {
            var csv = new StringBuilder("anh,bien_so_ai_doc,do_tin_cay,bien_so_dung,cong,luot_gui_id,admin_id,tao_luc\n");
            foreach (var mau in ds)
            {
                var ext = Path.GetExtension(mau.AnhKhoa).Equals(".png", StringComparison.OrdinalIgnoreCase) ? ".png" : ".jpg";
                var tenAnh = $"images/{mau.Id}{ext}";
                var anh = await khoAnh.MoAsync(mau.AnhKhoa, ct);
                if (anh is null) continue; // Không xuất nhãn không có ảnh tương ứng.
                await using (anh)
                await using (var entryStream = zip.CreateEntry(tenAnh, CompressionLevel.Optimal).Open())
                    await anh.CopyToAsync(entryStream, ct);
                csv.Append(Csv(tenAnh)).Append(',')
                    .Append(Csv(mau.BienSoAiDoc)).Append(',')
                    .Append(mau.DoTinCay.ToString("0.0000", CultureInfo.InvariantCulture)).Append(',')
                    .Append(Csv(mau.BienSoDung)).Append(',')
                    .Append(Csv(mau.Cong)).Append(',')
                    .Append(mau.LuotGuiId?.ToString(CultureInfo.InvariantCulture) ?? "").Append(',')
                    .Append(mau.AdminId.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(Csv(mau.TaoLuc.ToString("O", CultureInfo.InvariantCulture))).Append('\n');
            }
            var labelEntry = zip.CreateEntry("labels.csv", CompressionLevel.Optimal);
            await using var writer = new StreamWriter(labelEntry.Open(), new UTF8Encoding(true));
            await writer.WriteAsync(csv.ToString());
        }
        ms.Position = 0;
        return File(ms.ToArray(), "application/zip", $"du-lieu-huan-luyen-bien-so-{DateTime.UtcNow:yyyyMMddHHmmss}.zip");
    }

    private static string Csv(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
}
