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

internal sealed class FakeBaoMatXeRepository : IBaoMatXeRepository
{
    public List<BaoMatXe> Ds { get; } = [];
    public Task<bool> CoBaoCaoChoXuLyAsync(int luotGuiId, CancellationToken ct) =>
        Task.FromResult(Ds.Any(x => x.LuotGuiId == luotGuiId && x.TrangThai == TrangThaiBaoMat.ChoXuLy));
    public Task<int> DemCuaTaiKhoanTuLucAsync(int taiKhoanId, DateTime tuLuc, CancellationToken ct) =>
        Task.FromResult(Ds.Count(x => x.TaiKhoanId == taiKhoanId && x.TaoLuc >= tuLuc));
    public Task<int> DemChoXuLyAsync(CancellationToken ct) => Task.FromResult(Ds.Count(x => x.TrangThai == TrangThaiBaoMat.ChoXuLy));
    public Task<BaoMatXe?> TimAsync(int id, CancellationToken ct) => Task.FromResult(Ds.FirstOrDefault(x => x.Id == id));
    public Task<IReadOnlyList<BaoMatXe>> LayDanhSachAsync(string? trangThai, int soDong, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<BaoMatXe>>(Ds.Where(x => trangThai == null || x.TrangThai == trangThai).Take(soDong).ToList());
    public Task<IReadOnlyList<int>> LayLuotDangBaoAsync(IReadOnlyCollection<int> luotGuiIds, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<int>>(Ds.Where(x => luotGuiIds.Contains(x.LuotGuiId) && x.TrangThai == TrangThaiBaoMat.ChoXuLy)
            .Select(x => x.LuotGuiId).Distinct().ToList());
    public void Them(BaoMatXe baoCao) { baoCao.Id = Ds.Count + 1; Ds.Add(baoCao); }
    public Task LuuAsync(CancellationToken ct) => Task.CompletedTask;
}

public class BaoMatXeTests
{
    /// <summary>Các lượt gửi của xe #5 (xe của tài khoản #10 trong FakeGoiChoForBaoMat), id = 1..soLuot.</summary>
    private static FakeCongQueryBaoMat CongCo(int soLuot, int xeId = 5) => new()
    {
        Luot = Enumerable.Range(1, soLuot).Select(i =>
        {
            var l = LuotGui.Mo(xeId, new DateTime(2026, 11, 1).AddHours(i), 0.95m, "cong/anh.jpg");
            typeof(LuotGui).GetProperty(nameof(LuotGui.Id))!.SetValue(l, i);
            return l;
        }).ToList(),
    };

    private static BaoMatXeUseCase Tao(FakeCongQueryBaoMat cong, FakeThongBaoModule tb, FakeBaoMatXeRepository repo, FakeClock? clock = null) =>
        new(cong, new FakeGoiChoForBaoMat(), tb, repo, clock ?? new FakeClock());

    [Fact]
    public async Task BaoMatXe_GuiCanhBaoChoTatCaAdminVaGanDungLuot()
    {
        var tb = new FakeThongBaoModule();
        var repo = new FakeBaoMatXeRepository();
        await Tao(CongCo(1), tb, repo).ThucHienAsync(10, 1, new BaoMatXeLenh("Xe bị lấy không rõ lý do"));

        var alert = Assert.Single(tb.DaGui);
        Assert.Null(alert.TaiKhoanId);
        Assert.Equal(LoaiThongBao.NghiMat, alert.Loai);
        Assert.Equal(HanhDongThongBao.XuLyCongRa, alert.Dich?.HanhDong);
        Assert.Equal(1, alert.Dich?.ThamChieuId);

        var bc = Assert.Single(repo.Ds); // báo cáo được lưu để Admin theo dõi
        Assert.Equal(TrangThaiBaoMat.ChoXuLy, bc.TrangThai);
        Assert.Equal(10, bc.TaiKhoanId);
        Assert.Equal("30A12345", bc.BienSo);
        Assert.Equal("Xe bị lấy không rõ lý do", bc.LyDo);
    }

    [Fact]
    public async Task BaoMatXe_KhongChoBaoLuotCuaXeKhongCoQuyenDung()
    {
        var tb = new FakeThongBaoModule();
        var repo = new FakeBaoMatXeRepository();
        var loi = await Assert.ThrowsAsync<LoiNghiepVu>(() =>
            Tao(CongCo(1, xeId: 99), tb, repo).ThucHienAsync(10, 1, new BaoMatXeLenh(null)));
        Assert.Equal("KHONG_TIM_THAY_LUOT", loi.Ma);
        Assert.Empty(tb.DaGui);
        Assert.Empty(repo.Ds);
    }

    [Fact]
    public async Task BaoMatXe_CungLuotDangChoXuLy_KhongBaoLaiVaKhongGuiThemThongBao()
    {
        var tb = new FakeThongBaoModule();
        var repo = new FakeBaoMatXeRepository();
        var uc = Tao(CongCo(1), tb, repo);
        await uc.ThucHienAsync(10, 1, new BaoMatXeLenh(null));
        var loi = await Assert.ThrowsAsync<LoiNghiepVu>(() => uc.ThucHienAsync(10, 1, new BaoMatXeLenh(null)));
        Assert.Equal("DA_BAO_MAT", loi.Ma);
        Assert.Single(tb.DaGui);
        Assert.Single(repo.Ds);
    }

    [Fact]
    public async Task BaoMatXe_AdminDaXuLy_ThiLuotDoBaoLaiDuoc()
    {
        var repo = new FakeBaoMatXeRepository();
        var uc = Tao(CongCo(1), new FakeThongBaoModule(), repo);
        await uc.ThucHienAsync(10, 1, new BaoMatXeLenh(null));
        repo.Ds[0].DanhDauDaXuLy(1, "Đã gọi khách, xe vẫn trong bãi", new DateTime(2026, 11, 5, 9, 0, 0));
        await uc.ThucHienAsync(10, 1, new BaoMatXeLenh("Lại thấy lạ"));
        Assert.Equal(2, repo.Ds.Count);
    }

    [Fact]
    public async Task TrangRaVao_LuotDangBaoMat_CoCoDangBaoMat_ConLuotKhacThiKhong()
    {
        var cong = CongCo(3);
        var repo = new FakeBaoMatXeRepository();
        repo.Them(new BaoMatXe { LuotGuiId = 2, TaiKhoanId = 10, TrangThai = TrangThaiBaoMat.ChoXuLy, TaoLuc = new DateTime(2026, 11, 2) });
        repo.Them(new BaoMatXe { LuotGuiId = 3, TaiKhoanId = 10, TrangThai = TrangThaiBaoMat.DaXuLy, TaoLuc = new DateTime(2026, 11, 2) });
        var goiCho = new FakeGoiChoForBaoMat();
        var uc = new LayRaVaoCuaToiUseCase(cong, goiCho, new GhepYeuCau(goiCho, new FakeTaiKhoanModule()), new FakeClock(), repo);
        var kq = await uc.ThucHienAsync(10);
        Assert.Equal([2], kq.LichSu.Where(l => l.DangBaoMat).Select(l => l.Id));
    }

    [Fact]
    public async Task BaoMatXe_QuaSoLanTrong24Gio_BiChan_CuHon24GioKhongTinh()
    {
        var clock = new FakeClock();
        var repo = new FakeBaoMatXeRepository();
        // 3 lần báo đã cũ (hơn 24 giờ) không tính vào giới hạn
        for (var i = 0; i < 3; i++)
            repo.Them(new BaoMatXe { LuotGuiId = 100 + i, TaiKhoanId = 10, TrangThai = TrangThaiBaoMat.DaXuLy, TaoLuc = clock.BayGio.AddHours(-25) });
        var tb = new FakeThongBaoModule();
        var uc = Tao(CongCo(BaoMatXeUseCase.SoLanToiDaMoi24Gio + 1), tb, repo, clock);
        for (var id = 1; id <= BaoMatXeUseCase.SoLanToiDaMoi24Gio; id++)
            await uc.ThucHienAsync(10, id, new BaoMatXeLenh(null));

        var loi = await Assert.ThrowsAsync<LoiNghiepVu>(() =>
            uc.ThucHienAsync(10, BaoMatXeUseCase.SoLanToiDaMoi24Gio + 1, new BaoMatXeLenh(null)));
        Assert.Equal("BAO_MAT_QUA_NHIEU", loi.Ma);
        Assert.Equal(BaoMatXeUseCase.SoLanToiDaMoi24Gio, tb.DaGui.Count);
    }

    [Fact]
    public async Task AdminXuLy_DanhDauGhiChu_KhongXuLyLaiDuoc_VaDanhSachCoTenNguoiBao()
    {
        var clock = new FakeClock();
        var repo = new FakeBaoMatXeRepository();
        await Tao(CongCo(1), new FakeThongBaoModule(), repo, clock).ThucHienAsync(10, 1, new BaoMatXeLenh(null));
        var tk = new FakeTaiKhoanModule();

        Assert.Equal(1, await new DemBaoMatChoXuLyUseCase(repo).ThucHienAsync());
        var cho = Assert.Single(await new DanhSachBaoMatXeUseCase(repo, tk).ThucHienAsync(TrangThaiBaoMat.ChoXuLy));
        Assert.Equal("TK10", cho.NguoiBao);

        var xuLy = new XuLyBaoMatXeUseCase(repo, tk, clock);
        var kq = await xuLy.ThucHienAsync(1, cho.Id, new XuLyBaoMatXeLenh("  Đã kiểm tra camera, xe vẫn trong bãi  "));
        Assert.Equal(TrangThaiBaoMat.DaXuLy, kq.TrangThai);
        Assert.Equal("Đã kiểm tra camera, xe vẫn trong bãi", kq.GhiChuXuLy);
        Assert.Equal("TK1", kq.AdminXuLy);
        Assert.Equal(0, await new DemBaoMatChoXuLyUseCase(repo).ThucHienAsync());

        var loi = await Assert.ThrowsAsync<LoiNghiepVu>(() => xuLy.ThucHienAsync(1, cho.Id, new XuLyBaoMatXeLenh(null)));
        Assert.Equal("BAO_MAT_DA_XU_LY", loi.Ma);
    }

    [Fact]
    public async Task DanhSach_TrangThaiSai_BaoLoi()
    {
        var loi = await Assert.ThrowsAsync<LoiNghiepVu>(() =>
            new DanhSachBaoMatXeUseCase(new FakeBaoMatXeRepository(), new FakeTaiKhoanModule()).ThucHienAsync("LUNG_TUNG"));
        Assert.Equal("TRANG_THAI_SAI", loi.Ma);
    }
}
