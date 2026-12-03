using NhaXe.Modules.CongRaVao.Application;
using NhaXe.Modules.CongRaVao.Domain;
using NhaXe.Modules.GoiCho.Contracts;
using NhaXe.Modules.ThongBao.Contracts;
using NhaXe.SharedKernel;

namespace NhaXe.Tests.CongRaVao;

internal sealed class FakeGoiChoForBaoMat : IGoiChoModule
{
    public IReadOnlyList<XeTomTat> Xe { get; set; } = [new XeTomTat(5, "30A12345", 1, 10)];
    public Task<IReadOnlyList<SucChuaLoaiXe>> LaySucChuaAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<SucChuaLoaiXe>>([]);
    public Task<IReadOnlyDictionary<int, TinhTrangXeGoi>> LayTinhTrangXeAsync(IEnumerable<int> xeIds, CancellationToken ct = default) => Task.FromResult<IReadOnlyDictionary<int, TinhTrangXeGoi>>(new Dictionary<int, TinhTrangXeGoi>());
    public Task<XeTaiCong?> TimXeTaiCongAsync(string bienSo, CancellationToken ct = default) => Task.FromResult<XeTaiCong?>(null);
    public Task<KetQuaKhopGanDung> TimXeGanDungAsync(string bienSo, IReadOnlyCollection<int>? chiTrongXeIds = null, CancellationToken ct = default) => Task.FromResult(new KetQuaKhopGanDung(null, []));
    public Task<decimal> LaySoTienNoAsync(int xeId, CancellationToken ct = default) => Task.FromResult(0m);
    public Task<IReadOnlyList<int>> LayNguoiDungXeAsync(int xeId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<int>>([]);
    public Task<IReadOnlyList<XeTomTat>> LayXeDuocDungAsync(int taiKhoanId, CancellationToken ct = default) => Task.FromResult(Xe);
    public Task<IReadOnlyList<XeTomTat>> LayXeDaDuyetAsync(CancellationToken ct = default) => Task.FromResult(Xe);
}

internal sealed class FakeCongQueryBaoMat : ICongQuery
{
    public IReadOnlyList<LuotGui> Luot { get; set; } = [];
    public Task<IReadOnlyList<(YeuCauXacNhan YeuCau, int XeId)>> LayYeuCauDangChoAsync(IReadOnlyCollection<int>? xeIds, CancellationToken ct) => Task.FromResult<IReadOnlyList<(YeuCauXacNhan, int)>>([]);
    public Task<IReadOnlyList<SuKienCong>> LaySuKienGanDayAsync(int soDong, CancellationToken ct) => Task.FromResult<IReadOnlyList<SuKienCong>>([]);
    public Task<IReadOnlyList<LuotGui>> LayLuotCuaXeAsync(IReadOnlyCollection<int> xeIds, int soDong, CancellationToken ct) => Task.FromResult<IReadOnlyList<LuotGui>>(Luot.Where(l => xeIds.Contains(l.XeId)).Take(soDong).ToList());
}

public class BaoMatXeTests
{
    [Fact]
    public async Task BaoMatXe_GuiCanhBaoChoTatCaAdminVaGanDungLuot()
    {
        var luot = LuotGui.Mo(5, new DateTime(2026, 12, 2), 0.95m, "cong/anh.jpg");
        typeof(LuotGui).GetProperty(nameof(LuotGui.Id))!.SetValue(luot, 1);
        var cong = new FakeCongQueryBaoMat { Luot = [luot] };
        var tb = new FakeThongBaoModule();
        await new BaoMatXeUseCase(cong, new FakeGoiChoForBaoMat(), tb)
            .ThucHienAsync(10, 1, new BaoMatXeLenh("Xe bị lấy không rõ lý do"));

        var alert = Assert.Single(tb.DaGui);
        Assert.Null(alert.TaiKhoanId);
        Assert.Equal(LoaiThongBao.NghiMat, alert.Loai);
        Assert.Equal(HanhDongThongBao.XuLyCongRa, alert.Dich?.HanhDong);
        Assert.Equal(1, alert.Dich?.ThamChieuId);
    }

    [Fact]
    public async Task BaoMatXe_KhongChoBaoLuotCuaXeKhongCoQuyenDung()
    {
        var luot = LuotGui.Mo(99, new DateTime(2026, 12, 2), 0.95m);
        typeof(LuotGui).GetProperty(nameof(LuotGui.Id))!.SetValue(luot, 1);
        var cong = new FakeCongQueryBaoMat { Luot = [luot] };
        var tb = new FakeThongBaoModule();
        var loi = await Assert.ThrowsAsync<LoiNghiepVu>(() =>
            new BaoMatXeUseCase(cong, new FakeGoiChoForBaoMat(), tb).ThucHienAsync(10, 1, new BaoMatXeLenh(null)));
        Assert.Equal("KHONG_TIM_THAY_LUOT", loi.Ma);
        Assert.Empty(tb.DaGui);
    }
}
