using NhaXe.Modules.BaiXe.Contracts;
using NhaXe.Modules.CongRaVao.Contracts;
using NhaXe.Modules.GoiCho.Contracts;
using NhaXe.Modules.ThongBao.Contracts;
using NhaXe.Modules.TimXe.Application;
using NhaXe.Modules.TimXe.Domain;
using NhaXe.SharedKernel;
using NhaXe.Tests.BaiXe;

namespace NhaXe.Tests.TimXe;

/// <summary>BaiXe giả có ô: trạng thái ô sửa được, ghi lại ô người dùng báo đã đỗ.</summary>
public class FakeBaiXeModuleCoO : FakeBaiXeModule, IBaiXeModule
{
    public List<OThongTin> O { get; } = new();
    public List<int> NguoiDungBao { get; } = new();
    public void Dat(int oId, string tt) { var i = O.FindIndex(x => x.Id == oId); O[i] = O[i] with { TrangThai = tt }; }
    public Task<IReadOnlyList<OThongTin>> LayOCuaKhuAsync(int khuId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<OThongTin>>(O.Where(o => o.KhuId == khuId).ToList());
    public Task<OThongTin?> LayOAsync(int oId, CancellationToken ct = default) => Task.FromResult(O.FirstOrDefault(o => o.Id == oId));
    public Task NguoiDungBaoDaDoAsync(int oId, CancellationToken ct = default) { NguoiDungBao.Add(oId); Dat(oId, "CO_XE"); return Task.CompletedTask; }
}

public class FakeGiuORepository : IGiuORepository
{
    public List<GiuO> Ds { get; } = new();
    private readonly List<GiuO> _cho = new();
    private int _id;
    public Task<GiuO?> TimDangGiuCuaLuotAsync(int luotGuiId, CancellationToken ct) =>
        Task.FromResult(Ds.FirstOrDefault(g => g.LuotGuiId == luotGuiId && g.TrangThai == TrangThaiGiuO.DangGiu));
    public Task<IReadOnlyList<GiuO>> LayDangGiuCuaKhuAsync(int khuId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<GiuO>>(Ds.Where(g => g.KhuId == khuId && g.TrangThai == TrangThaiGiuO.DangGiu).ToList());
    public Task<IReadOnlyDictionary<int, GiuO>> LayGanNhatAsync(IReadOnlyCollection<int> ids, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<int, GiuO>>(Ds.Where(g => ids.Contains(g.LuotGuiId)).GroupBy(g => g.LuotGuiId).ToDictionary(g => g.Key, g => g.Last()));
    public Task<IReadOnlyList<GiuO>> KetThucQuaHanAsync(DateTime bayGio, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<GiuO>>(Ds.Where(g => g.HetHan(bayGio)).ToList());
    public void Them(GiuO g) => _cho.Add(g);
    public Task LuuAsync(CancellationToken ct)
    {
        foreach (var g in _cho) { typeof(GiuO).GetProperty("Id")!.SetValue(g, ++_id); Ds.Add(g); }
        _cho.Clear();
        return Task.CompletedTask;
    }
}

/// <summary>
/// Sơ đồ từng ô khu ô tô. Khu G (id 7, ô tô, 10 chỗ), camera 70 hướng VÀO, 71 hướng RA. Ô G01..G04 hàng 1 cột 1..4,
/// G05 hàng 2 cột 1. Xe 1 "30A12345" (người dùng 2), xe 5 "51G01440" (người dùng 4), cùng ô tô.
/// </summary>
public class GiuOTests
{
    private readonly FakeClock _clock = new() { BayGio = new DateTime(2026, 11, 29, 9, 0, 0) };
    private readonly FakeBaiXeModuleCoO _bai = new();
    private readonly FakeCongRaVaoModule _cong = new();
    private readonly FakeGoiChoModule _goiCho = new();
    private readonly FakeTimXeRepository _repo = new();
    private readonly FakeGiuORepository _giuO = new();
    private readonly FakeThongBaoModule _tb = new();
    private readonly FakeAiBienSoModule _ai = new();
    private readonly FakeCauHinhTimXe _ch = new();

    public GiuOTests()
    {
        _bai.Khu.Add(new(7, "Khu G", 1, 10, 20, "G"));
        _bai.Camera.AddRange([new(70, 7, "CAM-G-VAO", "KHU_VAO", true), new(71, 7, "CAM-G-RA", "KHU_RA", true)]);
        _bai.O.AddRange([new(1, 7, "G01", 1, 1, "TRONG"), new(2, 7, "G02", 1, 2, "TRONG"), new(3, 7, "G03", 1, 3, "TRONG"),
                         new(4, 7, "G04", 1, 4, "TRONG"), new(5, 7, "G05", 2, 1, "TRONG")]);
        var han = _clock.BayGio.AddDays(9);
        _goiCho.Xe[1] = new(1, "30A12345", 1, "O_TO", 2, han, 0, 0);
        _goiCho.Xe[5] = new(5, "51G01440", 1, "O_TO", 4, han, 0, 0);
        _goiCho.TaiCong["30A12345"] = new XeTaiCong(1, "30A12345", "O_TO", 2, true, true, han, 0);
        _goiCho.TaiCong["51G01440"] = new XeTaiCong(5, "51G01440", "O_TO", 4, true, true, han, 0);
        _goiCho.NguoiDung[1] = new() { 2 };
        _goiCho.NguoiDung[5] = new() { 4 };
        _goiCho.SucChua.Add(new(1, "O_TO", 10, 0, 0, 10));
        _cong.CoXeTrongBai(1, 10).CoXeTrongBai(5, 50);
    }

    private GiuOChoXe Giu() => new(_bai, _giuO, _ch, _goiCho, _tb);
    private XuLyCameraKhuUseCase Camera() => new(_bai, _cong, _goiCho, _ai, _repo, _ch, _tb, _clock, giuO: Giu());
    private NgheTrangThaiO Nghe() => new(_giuO, _cong, _goiCho, _bai, _tb, _clock);
    private LaySoDoOKhuUseCase SoDo() => new(_bai, _giuO, _goiCho, _cong, _clock);
    private XacNhanDaDoOUseCase XacNhan() => new(_bai, _giuO, _goiCho, _cong, _clock);
    private Task CoXe(int oId, string nguon = "AI")
    {
        _bai.Dat(oId, "CO_XE");
        return Nghe().XuLyAsync(new TrangThaiODaDoi(oId, 7, "CO_XE", nguon, _clock.BayGio), default);
    }

    [Fact]
    public void ChonO_TrongGanLoiVaoNhat_BoQuaODangGiu_OChuaCoViTriXepSau()
    {
        var o = new[] { new QuyTacO.UngVienO(1, "G01", 1, 2, true), new QuyTacO.UngVienO(2, "G02", 2, 1, true),
                        new QuyTacO.UngVienO(3, "G03", 1, 1, false), new QuyTacO.UngVienO(4, "G00", null, null, true) };
        Assert.Equal(2, QuyTacO.ChonO(o, new HashSet<int>())!.Id);       // cột 1 trước (G03 cột 1 có xe)
        Assert.Equal(1, QuyTacO.ChonO(o, new HashSet<int> { 2 })!.Id);
        Assert.Equal(4, QuyTacO.ChonO(o, new HashSet<int> { 1, 2 })!.Id); // ô chưa đặt vị trí: cuối cùng
        Assert.Null(QuyTacO.ChonO(o, new HashSet<int> { 1, 2, 4 }));
    }

    [Fact]
    public void ViTriVe_OChuaDatViTri_XepNoiTiepBenDuoi()
    {
        var v = QuyTacO.ViTriVe([new(1, "G01", 1, 1, true), new(2, "G02", 2, 3, true), new(3, "G09", null, null, true), new(4, "G08", null, 2, true)]);
        Assert.Equal((2, 3), v[2]);
        Assert.Equal((3, 1), v[4]); // G08 trước G09
        Assert.Equal((3, 2), v[3]);
    }

    [Fact]
    public async Task OToQuaCameraVaoKhu_GiuOGanLoiVaoNhat5Phut_SoDoHienDangDoChoChuXe()
    {
        var kq = await Camera().ThucHienAsync(70, "30A12345", null, null);
        Assert.Equal(KetQuaCamera.DaGhi, kq.KetQua);
        var g = Assert.Single(_giuO.Ds);
        Assert.Equal((1, 7, 10, _clock.BayGio.AddMinutes(5)), (g.OId, g.KhuId, g.LuotGuiId, g.HetHanLuc));
        var tb = _tb.DaGui.Last();
        Assert.Contains("mời đỗ vào ô G01", tb.NoiDung);
        Assert.Equal((HanhDongThongBao.XemOKhu, (int?)7), (tb.Dich!.HanhDong, tb.Dich.ThamChieuId));

        // xe thứ hai vào khu: ô G01 đang giữ → G05 (cột 1, hàng 2)
        await Camera().ThucHienAsync(70, "51G01440", null, null);
        Assert.Equal(5, _giuO.Ds.Single(x => x.LuotGuiId == 50).OId);

        var cuaChu = await SoDo().ThucHienAsync(7, 2);
        var o1 = cuaChu.O.Single(x => x.MaO == "G01");
        Assert.Equal(("DANG_DO", true, (DateTime?)_clock.BayGio.AddMinutes(5)), (o1.TrangThai, o1.CuaToi, o1.GiuDenLuc));
        Assert.False(cuaChu.O.Single(x => x.MaO == "G05").CuaToi); // G05 giữ cho xe người khác: đang đỗ nhưng không phải của mình
        var admin = await SoDo().ThucHienAsync(7, null);
        Assert.All(admin.O, x => Assert.False(x.CuaToi));
        Assert.Equal(2, admin.O.Count(x => x.TrangThai == "DANG_DO"));
    }

    [Fact]
    public async Task CameraDocLai_KhongGiuThemO()
    {
        await Camera().ThucHienAsync(70, "30A12345", null, null);
        _clock.BayGio = _clock.BayGio.AddSeconds(40);
        await Giu().ThucHienAsync(10, 1, "30A12345", 7, "Khu G", _clock.BayGio, default);
        Assert.Single(_giuO.Ds);
    }

    [Fact]
    public async Task KhuChuaChiaO_HoacXeMay_KhongGiuO()
    {
        _bai.O.Clear();
        await Camera().ThucHienAsync(70, "30A12345", null, null);
        Assert.Empty(_giuO.Ds);
    }

    [Fact]
    public async Task OGiuCoXe_DaDoDungO_SoDoHienCoXeCuaToi()
    {
        await Camera().ThucHienAsync(70, "30A12345", null, null);
        await CoXe(1);
        var g = Assert.Single(_giuO.Ds);
        Assert.Equal((TrangThaiGiuO.DaDo, (int?)1), (g.TrangThai, g.OThucTeId));
        Assert.Contains("đã đỗ vào ô G01", _tb.DaGui.Last().NoiDung);
        var o1 = (await SoDo().ThucHienAsync(7, 2)).O.Single(x => x.MaO == "G01");
        Assert.Equal(("CO_XE", true), (o1.TrangThai, o1.CuaToi));
    }

    [Fact]
    public async Task OKhacCoXeTrongLucDangGiu_DoanDoNhamO_BaoNguoiDung()
    {
        await Camera().ThucHienAsync(70, "30A12345", null, null);
        await CoXe(3);
        var g = Assert.Single(_giuO.Ds);
        Assert.Equal((TrangThaiGiuO.DoOKhac, (int?)3), (g.TrangThai, g.OThucTeId));
        Assert.Contains("đoán bạn đã đỗ ở G03", _tb.DaGui.Last().NoiDung);
        var sd = await SoDo().ThucHienAsync(7, 2);
        Assert.Equal("TRONG", sd.O.Single(x => x.MaO == "G01").TrangThai); // ô giữ cũ được trả
        Assert.True(sd.O.Single(x => x.MaO == "G03").CuaToi);
    }

    [Fact]
    public async Task HaiXeDangGiu_OKhacCoXe_DoanXeVaoTruoc()
    {
        await Camera().ThucHienAsync(70, "30A12345", null, null);
        _clock.BayGio = _clock.BayGio.AddMinutes(1);
        await Camera().ThucHienAsync(70, "51G01440", null, null);
        await CoXe(3);
        Assert.Equal(TrangThaiGiuO.DoOKhac, _giuO.Ds.Single(x => x.LuotGuiId == 10).TrangThai);
        Assert.Equal(TrangThaiGiuO.DangGiu, _giuO.Ds.Single(x => x.LuotGuiId == 50).TrangThai);
    }

    [Fact]
    public async Task NguoiDungXacNhanDaDo_KetThucGiu_OThanhCoXe_KhongDoanChoXeKhac()
    {
        await Camera().ThucHienAsync(70, "30A12345", null, null);
        await Camera().ThucHienAsync(70, "51G01440", null, null);
        var tin = await XacNhan().ThucHienAsync(2, 1);
        Assert.Equal("Đã ghi xe của bạn đỗ ở ô G01.", tin);
        Assert.Equal(new[] { 1 }, _bai.NguoiDungBao);
        Assert.Equal(TrangThaiGiuO.DaDo, _giuO.Ds.Single(x => x.LuotGuiId == 10).TrangThai);
        // sự kiện nguồn USER không được đem đi đoán cho xe kia
        await Nghe().XuLyAsync(new TrangThaiODaDoi(1, 7, "CO_XE", "USER", _clock.BayGio), default);
        Assert.Equal(TrangThaiGiuO.DangGiu, _giuO.Ds.Single(x => x.LuotGuiId == 50).TrangThai);
    }

    [Fact]
    public async Task XacNhanOGiuChoXeKhac_BaoLoi_SuaODoanSai_DuocNhan()
    {
        await Camera().ThucHienAsync(70, "30A12345", null, null);
        await Camera().ThucHienAsync(70, "51G01440", null, null);
        Assert.Equal("O_DANG_GIU_CHO_XE_KHAC", (await Assert.ThrowsAsync<LoiNghiepVu>(() => XacNhan().ThucHienAsync(2, 5))).Ma);

        await CoXe(3); // hệ thống đoán xe 30A (vào trước) đỗ G03
        await XacNhan().ThucHienAsync(2, 4); // người dùng sửa: thật ra đỗ G04
        var g = _giuO.Ds.Single(x => x.LuotGuiId == 10);
        Assert.Equal((TrangThaiGiuO.DoOKhac, (int?)4), (g.TrangThai, g.OThucTeId));
    }

    [Fact]
    public async Task XacNhan_XeKhongOKhu_BaoLoi()
    {
        Assert.Equal("XE_KHONG_O_KHU", (await Assert.ThrowsAsync<LoiNghiepVu>(() => XacNhan().ThucHienAsync(2, 1))).Ma);
        _cong.TheoXe.Clear();
        Assert.Equal("XE_KHONG_TRONG_BAI", (await Assert.ThrowsAsync<LoiNghiepVu>(() => XacNhan().ThucHienAsync(2, 1))).Ma);
    }

    [Fact]
    public async Task HetGio_XeRaKhu_XeRaCong_TraO()
    {
        await Camera().ThucHienAsync(70, "30A12345", null, null);
        _clock.BayGio = _clock.BayGio.AddMinutes(5);
        Assert.Equal("TRONG", (await SoDo().ThucHienAsync(7, 2)).O.Single(x => x.MaO == "G01").TrangThai); // hết giờ: không còn đang đỗ
        await new HetHanGiuChoUseCase(_repo, _clock, giuO: _giuO).ThucHienAsync();
        Assert.Equal(TrangThaiGiuO.HetHan, _giuO.Ds[0].TrangThai);

        // vào lại → giữ ô mới; camera hướng RA → huỷ
        _clock.BayGio = _clock.BayGio.AddMinutes(1);
        await Giu().ThucHienAsync(10, 1, "30A12345", 7, "Khu G", _clock.BayGio, default);
        await Camera().ThucHienAsync(71, "30A12345", null, null);
        Assert.Equal(TrangThaiGiuO.Huy, _giuO.Ds[1].TrangThai);

        // ra cổng → huỷ
        await Giu().ThucHienAsync(50, 5, "51G01440", 7, "Khu G", _clock.BayGio, default);
        await new NgheCongTimXe(_goiCho, new TinhChoKhu(_bai, _cong, _repo), _repo, _ch, _tb, _clock, giuO: _giuO)
            .XuLyAsync(new XeDaRa(50, 5, _clock.BayGio), default);
        Assert.Equal(TrangThaiGiuO.Huy, _giuO.Ds.Single(x => x.LuotGuiId == 50).TrangThai);
    }

    [Fact]
    public async Task SoDo_KhuTat_NguoiDungKhongXemDuoc_AdminXemDuoc()
    {
        _bai.Khu[0] = _bai.Khu[0] with { DangDung = false };
        Assert.Equal("KHONG_TIM_THAY_KHU", (await Assert.ThrowsAsync<LoiNghiepVu>(() => SoDo().ThucHienAsync(7, 2))).Ma);
        Assert.Equal(5, (await SoDo().ThucHienAsync(7, null)).O.Count);
    }
}
