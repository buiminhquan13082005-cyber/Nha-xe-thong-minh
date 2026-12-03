using NhaXe.Modules.GoiCho.Contracts;
using NhaXe.Modules.ThongBao.Contracts;
using NhaXe.SharedKernel;

namespace NhaXe.Modules.CongRaVao.Application;

public record BaoMatXeLenh(string? LyDo);

/// <summary>Khách chủ động báo mất xe / báo sai từ lịch sử 30 lượt gần nhất.</summary>
public class BaoMatXeUseCase(ICongQuery cong, IGoiChoModule goiCho, IThongBaoModule thongBao)
{
    public async Task ThucHienAsync(int taiKhoanId, int luotGuiId, BaoMatXeLenh lenh, CancellationToken ct = default)
    {
        var xe = await goiCho.LayXeDuocDungAsync(taiKhoanId, ct);
        var xeIds = xe.Select(x => x.XeId).Distinct().ToArray();
        if (xeIds.Length == 0)
            throw new LoiNghiepVu(LoaiLoi.KhongTimThay, "KHONG_TIM_THAY_LUOT", "Không tìm thấy lượt gửi gần đây.");

        var luot = (await cong.LayLuotCuaXeAsync(xeIds, 30, ct)).FirstOrDefault(x => x.Id == luotGuiId);
        if (luot is null)
            throw new LoiNghiepVu(LoaiLoi.KhongTimThay, "KHONG_TIM_THAY_LUOT", "Chỉ có thể báo mất hoặc báo sai với 30 lượt gửi gần nhất của xe bạn được quyền sử dụng.");

        var lyDo = string.IsNullOrWhiteSpace(lenh.LyDo) ? "Người dùng báo mất xe hoặc lượt ra vào sai." : lenh.LyDo.Trim();
        if (lyDo.Length > 255)
            throw new LoiNghiepVu(LoaiLoi.DuLieuKhongHopLe, "LY_DO_QUA_DAI", "Lý do tối đa 255 ký tự.");

        var ttXe = xe.First(x => x.XeId == luot.XeId);
        await thongBao.GuiChoMoiAdminAsync(LoaiThongBao.NghiMat,
            $"Tài khoản #{taiKhoanId} báo mất xe / báo sai lượt gửi {ttXe.BienSo}. Lượt #{luot.Id}. Lý do: {lyDo}",
            new DichThongBao(HanhDongThongBao.XuLyCongRa, luot.Id), ct);
    }
}
