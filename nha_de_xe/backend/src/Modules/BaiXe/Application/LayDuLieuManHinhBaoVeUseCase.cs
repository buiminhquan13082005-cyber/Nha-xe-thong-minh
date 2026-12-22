namespace NhaXe.Modules.BaiXe.Application;

/// <summary>Các truy vấn chỉ đọc, trả đúng tập dữ liệu tối thiểu cho màn hình nhân viên bảo vệ.</summary>
public class LayCauHinhManHinhBaoVeUseCase(LayCauHinhBaiUseCase cauHinh)
{
    public async Task<CauHinhManHinhBaoVeDto> ThucHienAsync(CancellationToken ct = default)
    {
        var ch = await cauHinh.ThucHienAsync(ct);
        return new CauHinhManHinhBaoVeDto(
            ch.Khu.Select(k => new KhuGiamSatDto(k.Id, k.Ten, k.SucChua, k.DangDung)).ToList(),
            ch.Camera.Select(c => new CameraGiamSatDto(c.Id, c.KhuId, c.Ten, c.NguonAnh, c.DangBat, c.VaiTro)).ToList());
    }
}

public class LaySoDoManHinhBaoVeUseCase(LaySoDoBaiUseCase soDo)
{
    public async Task<SoDoManHinhBaoVeDto> ThucHienAsync(CancellationToken ct = default)
    {
        var sd = await soDo.ThucHienAsync(ct);
        static XeGiamSatDto RutGon(XeTrongBaiDto x) => new(x.LuotGuiId, x.BienSo, x.LoaiXe, x.KhuId, x.MaO, x.TenChuXe);
        return new SoDoManHinhBaoVeDto(sd.CapNhatLuc,
            sd.Khu.Select(k => new KhuXeBaoVeDto(k.Id, k.Ten, k.SoXe)).ToList(),
            sd.XeChuaDinhVi.Select(RutGon).ToList(), sd.XeTrongBai.Select(RutGon).ToList());
    }
}
