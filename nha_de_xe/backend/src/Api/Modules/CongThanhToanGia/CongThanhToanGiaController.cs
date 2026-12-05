using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NhaXe.Modules.GoiCho.Application;

namespace NhaXe.Api.Modules.CongThanhToanGia;

public record TaoHoaDonYeuCau(string MaDon, long SoTien, string? NoiDung, string ChuKy);
public record NguoiDungTraYeuCau(string MaDon, long SoTien, string MaHoaDon, string ChuKy);

/// <summary>
/// CỔNG THANH TOÁN GIẢ LẬP: đóng vai ngân hàng / ví điện tử (MockGatewayController của dự án Cinema).
/// Nằm cùng API để không tốn thêm container, nhưng chỉ nói chuyện với nhà xe qua HTTP + chữ ký HMAC.
/// Mọi yêu cầu phải có chữ ký đúng, nên mở công khai (qua NGINX) cũng không ai tự tạo giao dịch được.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/cong-thanh-toan-gia")]
[Tags("Cổng thanh toán giả lập")]
public class CongThanhToanGiaController(KhoaThanhToan khoa, CauHinhThanhToan cauHinh, ILogger<CongThanhToanGiaController> log) : ControllerBase
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

    /// <summary>Bước 1 (Cinema: create-bill): nhà xe xin tạo hoá đơn. Trả mã hoá đơn + nội dung mã QR.</summary>
    [HttpPost("tao-hoa-don")]
    public IActionResult TaoHoaDon([FromBody] TaoHoaDonYeuCau yc)
    {
        if (!ChuKyThanhToan.KiemTra(ChuKyThanhToan.DuLieuTaoHoaDon(yc.MaDon, yc.SoTien), yc.ChuKy, khoa.Khoa))
            return ChuKySai();
        var maHoaDon = "BILL_" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        log.LogInformation("[Cổng giả] Tạo hoá đơn {HoaDon} cho đơn {Don}: {Tien} đ", maHoaDon, yc.MaDon, yc.SoTien);
        return Ok(new HoaDonCong(maHoaDon, $"NHAXEPAY|{maHoaDon}|{yc.MaDon}|{yc.SoTien}"));
    }

    /// <summary>
    /// Bước 2–3 (Cinema: user-pay): giả lập khách đã quét QR và trả tiền. Cổng ký HMAC kết quả rồi gọi callback về nhà xe;
    /// nhà xe nhận xong cổng mới trả lời.
    /// </summary>
    [HttpPost("nguoi-dung-tra")]
    public async Task<IActionResult> NguoiDungTra([FromBody] NguoiDungTraYeuCau yc, CancellationToken ct)
    {
        if (!ChuKyThanhToan.KiemTra(ChuKyThanhToan.DuLieuNguoiDungTra(yc.MaDon, yc.SoTien, yc.MaHoaDon), yc.ChuKy, khoa.Khoa))
            return ChuKySai();

        const string ketQua = TrangThaiDon.ThanhCong;
        var maGiaoDich = "GD" + DateTime.Now.ToString("yyMMddHHmmss") + Random.Shared.Next(100, 1000);
        var chuKy = ChuKyThanhToan.Ky(ChuKyThanhToan.DuLieuCallback(yc.MaDon, yc.SoTien, maGiaoDich, ketQua), khoa.Khoa);
        var cb = new CallbackThanhToanLenh(yc.MaDon, yc.SoTien, maGiaoDich, ketQua, chuKy);
        try
        {
            var res = await Http.PostAsJsonAsync(cauHinh.DiaChiCallback, cb, ct);
            if (res.IsSuccessStatusCode)
                return Ok(new { thongDiep = "Cổng thanh toán đã xác nhận.", maGiaoDich });
            log.LogWarning("[Cổng giả] Callback đơn {Don} bị nhà xe từ chối: {Ma} {NoiDung}", yc.MaDon, (int)res.StatusCode,
                           await res.Content.ReadAsStringAsync(ct));
        }
        catch (HttpRequestException ex) { log.LogError(ex, "[Cổng giả] Không gọi được callback đơn {Don}", yc.MaDon); }
        return StatusCode(StatusCodes.Status502BadGateway,
            new { ma = "CALLBACK_LOI", thongDiep = "Cổng thanh toán không báo được kết quả về nhà xe." });
    }

    private UnauthorizedObjectResult ChuKySai() =>
        Unauthorized(new { ma = "CHU_KY_SAI", thongDiep = "Chữ ký không hợp lệ: yêu cầu không phải từ nhà xe." });
}
