using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NhaXe.Modules.BaiXe.Application;

namespace NhaXe.Api.Modules.BaiXe;

/// <summary>API chỉ đọc dành riêng cho màn hình bảo vệ. Không cho phép thay đổi cấu hình bãi/camera.</summary>
[ApiController]
[Authorize(Roles = "ADMIN,BAO_VE")]
[Route("api/bao-ve/bai")]
[Tags("7. BaiXe · Màn hình bảo vệ · Chỉ đọc")]
public class BaoVeBaiXeController : ControllerBase
{
    [HttpGet("cau-hinh")]
    public Task<CauHinhManHinhBaoVeDto> CauHinh([FromServices] LayCauHinhManHinhBaoVeUseCase uc, CancellationToken ct) => uc.ThucHienAsync(ct);

    [HttpGet("so-do")]
    public Task<SoDoManHinhBaoVeDto> SoDo([FromServices] LaySoDoManHinhBaoVeUseCase uc, CancellationToken ct) => uc.ThucHienAsync(ct);
}
