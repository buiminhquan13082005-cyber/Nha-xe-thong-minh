using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NhaXe.Api.Common;
using NhaXe.Modules.TaiKhoan.Application;

namespace NhaXe.Api.Modules.TaiKhoan;

/// <summary>Trang "Tài khoản" của người đang đăng nhập: xem thông tin, tự sửa họ tên và email.</summary>
[ApiController]
[Route("api/tai-khoan/toi")]
[Authorize]
[Tags("1. TaiKhoan")]
public class TaiKhoanCuaToiController : ControllerBase
{
    [HttpGet]
    public Task<ThongTinCuaToiDto> Xem([FromServices] XemThongTinCuaToiUseCase uc, CancellationToken ct) =>
        uc.ThucHienAsync(User.TaiKhoanId(), ct);

    /// <summary>Sửa họ tên, email. Đổi email phải kèm mật khẩu hiện tại (matKhauHienTai).</summary>
    [HttpPut]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("auth")] // có kiểm mật khẩu nên giới hạn số lần/phút như đăng nhập
    public Task<ThongTinCuaToiDto> CapNhat([FromBody] CapNhatThongTinCuaToiLenh lenh,
        [FromServices] CapNhatThongTinCuaToiUseCase uc, CancellationToken ct) =>
        uc.ThucHienAsync(User.TaiKhoanId(), lenh, ct);
}
