using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NhaXe.Api.Common;
using NhaXe.Modules.CongRaVao.Application;

namespace NhaXe.Api.Modules.CongRaVao;

/// <summary>Admin xem các lần khách báo mất xe / báo sai lượt gửi và đánh dấu đã xử lý (V023).</summary>
[ApiController]
[Authorize(Roles = "ADMIN")]
[Route("api/admin/bao-mat-xe")]
[Tags("5. CongRaVao · Admin: báo mất xe")]
public class AdminBaoMatXeController : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<BaoMatXeDto>> DanhSach([FromQuery] string? trangThai,
        [FromServices] DanhSachBaoMatXeUseCase uc, CancellationToken ct) => uc.ThucHienAsync(trangThai, ct);

    [HttpGet("dem-cho-xu-ly")]
    public Task<int> DemChoXuLy([FromServices] DemBaoMatChoXuLyUseCase uc, CancellationToken ct) => uc.ThucHienAsync(ct);

    [HttpPut("{id:int}/xu-ly")]
    public Task<BaoMatXeDto> XuLy(int id, [FromBody] XuLyBaoMatXeLenh lenh,
        [FromServices] XuLyBaoMatXeUseCase uc, CancellationToken ct) => uc.ThucHienAsync(User.TaiKhoanId(), id, lenh, ct);
}
