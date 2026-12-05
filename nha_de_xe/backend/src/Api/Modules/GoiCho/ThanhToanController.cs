using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NhaXe.Api.Common;
using NhaXe.Modules.GoiCho.Application;

namespace NhaXe.Api.Modules.GoiCho;

/// <summary>
/// Thanh toán qua cổng (QR), web dùng. App điện thoại tạm vẫn dùng đường cũ: POST /api/dang-ky-cho, /phi-qua-han/thanh-toan.
/// Luồng: tạo đơn (QR) → khách "quét" → cổng gọi /callback có chữ ký HMAC → đơn THANH_CONG, gói được kích hoạt.
/// </summary>
[ApiController]
[Authorize(Roles = "USER")]
[Route("api/thanh-toan")]
[Tags("2b. GoiCho · Khách: thanh toán qua cổng (QR)")]
public class ThanhToanController : ControllerBase
{
    [HttpPost("mua-goi")]
    public async Task<IActionResult> MuaGoi([FromBody] MuaGoiLenh lenh, [FromServices] TaoDonMuaGoiUseCase uc, CancellationToken ct)
        => StatusCode(201, await uc.ThucHienAsync(User.TaiKhoanId(), lenh, ct));

    [HttpPost("phi-qua-han/{xeId:int}")]
    public async Task<IActionResult> PhiQuaHan(int xeId, [FromServices] TaoDonPhiQuaHanUseCase uc, CancellationToken ct)
        => StatusCode(201, await uc.ThucHienAsync(User.TaiKhoanId(), xeId, ct));

    [HttpGet("don/{maDon}")]
    public Task<DonThanhToanDto> XemDon(string maDon, [FromServices] XemDonThanhToanUseCase uc, CancellationToken ct)
        => uc.ThucHienAsync(User.TaiKhoanId(), maDon, ct);

    /// <summary>Giả lập khách quét QR và trả tiền (chỉ chủ đơn). Trả về đơn sau khi cổng đã gọi callback.</summary>
    [HttpPost("don/{maDon}/gia-lap-quet")]
    public Task<DonThanhToanDto> GiaLapQuet(string maDon, [FromServices] GiaLapQuetQrUseCase uc, CancellationToken ct)
        => uc.ThucHienAsync(User.TaiKhoanId(), maDon, ct);

    [HttpPost("don/{maDon}/huy")]
    public Task<DonThanhToanDto> Huy(string maDon, [FromServices] HuyDonThanhToanUseCase uc, CancellationToken ct)
        => uc.ThucHienAsync(User.TaiKhoanId(), maDon, ct);

    /// <summary>Cổng thanh toán gọi về (không đăng nhập). Chỉ chấp nhận khi chữ ký HMAC đúng.</summary>
    [HttpPost("callback"), AllowAnonymous]
    public async Task<IActionResult> Callback([FromBody] CallbackThanhToanLenh lenh, [FromServices] NhanCallbackThanhToanUseCase uc, CancellationToken ct)
    {
        await uc.ThucHienAsync(lenh, ct);
        return Ok(new { thongDiep = "Nhà xe đã nhận kết quả thanh toán." });
    }
}
