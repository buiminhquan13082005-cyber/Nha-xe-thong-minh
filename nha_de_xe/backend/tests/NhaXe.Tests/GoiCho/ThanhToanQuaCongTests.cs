using NhaXe.Modules.GoiCho.Application;
using NhaXe.Modules.GoiCho.Contracts;
using NhaXe.Modules.GoiCho.Domain;
using NhaXe.SharedKernel;
using NhaXe.Tests.CongRaVao;
using GoiChoEntity = NhaXe.Modules.GoiCho.Domain.GoiCho;

namespace NhaXe.Tests.GoiCho;

internal sealed class FakeDonThanhToanRepository : IDonThanhToanRepository
{
    public List<DonThanhToan> Ds { get; } = new();
    private readonly HashSet<int> _daGianh = new();
    public Task<DonThanhToan?> TimTheoMaAsync(string maDon, CancellationToken ct) => Task.FromResult(Ds.FirstOrDefault(d => d.MaDon == maDon));
    public void Them(DonThanhToan don)
    {
        typeof(DonThanhToan).GetProperty(nameof(DonThanhToan.Id))!.SetValue(don, Ds.Count + 1);
        Ds.Add(don);
    }
    public Task LuuAsync(CancellationToken ct) => Task.CompletedTask;
    // Như câu UPDATE ... WHERE trang_thai = 'CHO': chỉ lần giành đầu tiên thành công
    public Task<bool> GianhXuLyAsync(int donId, CancellationToken ct) =>
        Task.FromResult(Ds.Any(d => d.Id == donId && d.TrangThai == TrangThaiDon.Cho) && _daGianh.Add(donId));
    public Task TaiLaiAsync(DonThanhToan don, CancellationToken ct) => Task.CompletedTask;
}

/// <summary>Cổng giả trong bộ nhớ: "khách trả" thì ký HMAC kết quả rồi gọi thẳng use case callback (thay cho HTTP).</summary>
internal sealed class CongGiaTrongBoNho(KhoaThanhToan khoa) : ICongThanhToan
{
    public Func<CallbackThanhToanLenh, Task>? GuiCallback { get; set; }
    public int SoLanTaoHoaDon, SoLanTra;
    public Task<HoaDonCong> TaoHoaDonAsync(string maDon, long soTien, string noiDung, CancellationToken ct)
    {
        SoLanTaoHoaDon++;
        return Task.FromResult(new HoaDonCong("BILL_TEST", $"NHAXEPAY|BILL_TEST|{maDon}|{soTien}"));
    }
    public async Task NguoiDungTraAsync(string maDon, long soTien, string maHoaDon, CancellationToken ct)
    {
        SoLanTra++;
        await GuiCallback!(Ky(khoa, maDon, soTien, "GD001", TrangThaiDon.ThanhCong));
    }
    public static CallbackThanhToanLenh Ky(KhoaThanhToan k, string maDon, long soTien, string maGd, string ketQua) =>
        new(maDon, soTien, maGd, ketQua, ChuKyThanhToan.Ky(ChuKyThanhToan.DuLieuCallback(maDon, soTien, maGd, ketQua), k.Khoa));
}

/// <summary>Thanh toán qua cổng giả lập (QR + callback ký HMAC, V025): luồng giống PaymentGateway của dự án Cinema.</summary>
public class ThanhToanQuaCongTests
{
    private readonly FakeXeRepository _xe = new();
    private readonly FakeGoiChoRepository _goi = new();
    private readonly FakeDangKyChoStore _dangKy = new();
    private readonly FakeDonThanhToanRepository _don = new();
    private readonly FakePhiQuaHanStore _phi = new();
    private readonly FakeCongRaVaoModule _congRaVao = new();
    private readonly FakePhatSuKien _phat = new();
    private readonly FakeClock _clock = new();
    private readonly KhoaThanhToan _khoa = new("khoa-bi-mat-dung-cho-test-1234567890");
    private readonly CongGiaTrongBoNho _cong;
    private readonly NhanCallbackThanhToanUseCase _callback;

    public ThanhToanQuaCongTests()
    {
        _xe.Ds.Add(Xe.DungLai(1, chuXeId: 2, loaiXeId: 1, "30A12345", TrangThaiDuyet.DaDuyet));
        _goi.Ds.Add(new GoiChoEntity(1, 1, "1 tuần", 7, 300000));
        _cong = new CongGiaTrongBoNho(_khoa);
        _callback = new NhanCallbackThanhToanUseCase(_don, _khoa, _xe, _goi, _dangKy, XemNo(), _phi, _clock, _phat);
        _cong.GuiCallback = l => _callback.ThucHienAsync(l);
    }

    private XemPhiQuaHanUseCase XemNo() =>
        new(new QuyenDungXe(_xe, new FakeNhomGiaDinhModule()), TaoModule.TraCuu(_congRaVao, _phi));
    private TaoHoaDonChoDon TaoHoaDon => new(_don, _cong, _clock);
    private DonCuaToi DonCuaToi => new(_don, _clock);
    private Task<DonThanhToanDto> TaoDonMuaGoi(int taiKhoanId = 2) =>
        new TaoDonMuaGoiUseCase(_xe, _goi, TaoHoaDon, _clock).ThucHienAsync(taiKhoanId, new MuaGoiLenh(1, 1));
    private Task<DonThanhToanDto> GiaLapQuet(string maDon, int taiKhoanId = 2) =>
        new GiaLapQuetQrUseCase(DonCuaToi, _don, _cong).ThucHienAsync(taiKhoanId, maDon);

    [Fact]
    public async Task TaoDon_CoMaQr_HanMuoiPhut_ChuaKichHoatGoi()
    {
        var d = await TaoDonMuaGoi();
        Assert.Equal(TrangThaiDon.Cho, d.TrangThai);
        Assert.StartsWith("NHAXEPAY|BILL_TEST|" + d.MaDon, d.NoiDungQr);
        Assert.Equal(300000, d.SoTien);
        Assert.Equal(_clock.BayGio.AddMinutes(DonThanhToan.PhutHetHan), d.HetHanLuc);
        Assert.Equal(0, _dangKy.SoLanGoi);
    }

    [Fact]
    public async Task GiaLapQuet_CongGoiCallback_KichHoatGoi()
    {
        var d = await GiaLapQuet((await TaoDonMuaGoi()).MaDon);
        Assert.Equal(TrangThaiDon.ThanhCong, d.TrangThai);
        Assert.Equal(99, d.DangKyChoId);
        Assert.Equal("GD001", d.MaGiaoDich);
        Assert.Equal(1, _dangKy.SoLanGoi);
    }

    [Fact]
    public async Task Callback_GoiLaiLanHai_KhongKichHoatThem()
    {
        var d = await TaoDonMuaGoi();
        var lenh = CongGiaTrongBoNho.Ky(_khoa, d.MaDon, 300000, "GD001", TrangThaiDon.ThanhCong);
        await _callback.ThucHienAsync(lenh);
        await _callback.ThucHienAsync(lenh);
        Assert.Equal(1, _dangKy.SoLanGoi);
    }

    [Fact]
    public async Task Callback_SaiChuKy_BiTuChoi_DonVanCho()
    {
        var d = await TaoDonMuaGoi();
        var gia = new CallbackThanhToanLenh(d.MaDon, 300000, "GD001", TrangThaiDon.ThanhCong, "chu-ky-tu-che");
        var loi = await Assert.ThrowsAsync<LoiNghiepVu>(() => _callback.ThucHienAsync(gia));
        Assert.Equal("CHU_KY_SAI", loi.Ma);
        // Ký bằng khoá khác (kẻ gian không biết khoá) cũng bị từ chối
        var khoaKhac = CongGiaTrongBoNho.Ky(new KhoaThanhToan("mot-khoa-hoan-toan-khac-123456"), d.MaDon, 300000, "GD001", TrangThaiDon.ThanhCong);
        Assert.Equal("CHU_KY_SAI", (await Assert.ThrowsAsync<LoiNghiepVu>(() => _callback.ThucHienAsync(khoaKhac))).Ma);
        Assert.Equal(TrangThaiDon.Cho, _don.Ds[0].TrangThai);
        Assert.Equal(0, _dangKy.SoLanGoi);
    }

    [Fact]
    public async Task Callback_SaiSoTien_BiTuChoi()
    {
        var d = await TaoDonMuaGoi();
        var loi = await Assert.ThrowsAsync<LoiNghiepVu>(() =>
            _callback.ThucHienAsync(CongGiaTrongBoNho.Ky(_khoa, d.MaDon, 1000, "GD001", TrangThaiDon.ThanhCong)));
        Assert.Equal("SAI_SO_TIEN", loi.Ma);
        Assert.Equal(0, _dangKy.SoLanGoi);
    }

    [Fact]
    public async Task QuaMuoiPhut_DonThatBai_KhongTraDuocNua()
    {
        var d = await TaoDonMuaGoi();
        _clock.BayGio = _clock.BayGio.AddMinutes(DonThanhToan.PhutHetHan + 1);
        var sau = await GiaLapQuet(d.MaDon);
        Assert.Equal(TrangThaiDon.ThatBai, sau.TrangThai);
        Assert.Equal(0, _cong.SoLanTra);
        var loi = await Assert.ThrowsAsync<LoiNghiepVu>(() =>
            _callback.ThucHienAsync(CongGiaTrongBoNho.Ky(_khoa, d.MaDon, 300000, "GD001", TrangThaiDon.ThanhCong)));
        Assert.Equal("DON_DA_KET_THUC", loi.Ma);
        Assert.Equal(0, _dangKy.SoLanGoi);
    }

    [Fact]
    public async Task HetChoLucKichHoat_DonThatBai_BaoHoanTien()
    {
        _dangKy.NemLoi = new LoiNghiepVu(LoaiLoi.XungDot, "HET_CHO", "Hết chỗ cho loại xe này.");
        var d = await GiaLapQuet((await TaoDonMuaGoi()).MaDon);
        Assert.Equal(TrangThaiDon.ThatBai, d.TrangThai);
        Assert.Contains("Hết chỗ", d.LyDo);
        Assert.Contains("hoàn", d.LyDo);
    }

    [Fact]
    public async Task NguoiKhac_KhongXemKhongTraDuocDonCuaMinh()
    {
        var d = await TaoDonMuaGoi();
        Assert.Equal("KHONG_TIM_THAY_DON", (await Assert.ThrowsAsync<LoiNghiepVu>(() => GiaLapQuet(d.MaDon, taiKhoanId: 3))).Ma);
        Assert.Equal("KHONG_TIM_THAY_DON", (await Assert.ThrowsAsync<LoiNghiepVu>(() =>
            new XemDonThanhToanUseCase(DonCuaToi).ThucHienAsync(3, d.MaDon))).Ma);
        Assert.Equal(0, _cong.SoLanTra);
    }

    [Fact]
    public async Task KhongPhaiChuXe_KhongTaoDuocDon()
    {
        Assert.Equal("KHONG_PHAI_CHU_XE", (await Assert.ThrowsAsync<LoiNghiepVu>(() => TaoDonMuaGoi(taiKhoanId: 3))).Ma);
        Assert.Empty(_don.Ds);
        Assert.Equal(0, _cong.SoLanTaoHoaDon);
    }

    [Fact]
    public async Task HuyDon_SauDoCallbackBiTuChoi()
    {
        var d = await TaoDonMuaGoi();
        var huy = await new HuyDonThanhToanUseCase(DonCuaToi, _don, _clock).ThucHienAsync(2, d.MaDon);
        Assert.Equal(TrangThaiDon.Huy, huy.TrangThai);
        var loi = await Assert.ThrowsAsync<LoiNghiepVu>(() =>
            _callback.ThucHienAsync(CongGiaTrongBoNho.Ky(_khoa, d.MaDon, 300000, "GD001", TrangThaiDon.ThanhCong)));
        Assert.Equal("DON_DA_KET_THUC", loi.Ma);
    }

    [Fact]
    public async Task PhiQuaHan_TraQuaCong_GhiDaTra_VaBaoCongRaMoBarie()
    {
        _congRaVao.CoXeTrongBai(xeId: 1, luotGuiId: 4);
        _phi.TheoLuot[4] = new PhiQuaHanDto { LuotGuiId = 4, SoNgayConNo = 2, SoTienConNo = 100000 };
        var don = await new TaoDonPhiQuaHanUseCase(XemNo(), TaoHoaDon, _clock).ThucHienAsync(2, 1);
        Assert.Equal(100000, don.SoTien);

        var d = await GiaLapQuet(don.MaDon);
        Assert.Equal(TrangThaiDon.ThanhCong, d.TrangThai);
        var suKien = Assert.IsType<DaTraPhiQuaHan>(Assert.Single(_phat.DaPhat));
        Assert.Equal(4, suKien.LuotGuiId);
    }

    [Fact]
    public void ChuKy_DungKhoaThiKhop_KhoaTrongThiTuSinh()
    {
        var du = ChuKyThanhToan.DuLieuTaoHoaDon("NX1", 300000);
        Assert.Equal("maDon=NX1&soTien=300000", du);
        Assert.True(ChuKyThanhToan.KiemTra(du, ChuKyThanhToan.Ky(du, _khoa.Khoa), _khoa.Khoa));
        Assert.False(ChuKyThanhToan.KiemTra(du, ChuKyThanhToan.Ky(du + "0", _khoa.Khoa), _khoa.Khoa));
        Assert.False(ChuKyThanhToan.KiemTra(du, null, _khoa.Khoa));
        var tuSinh = new KhoaThanhToan(null);
        Assert.True(tuSinh.TuSinh);
        Assert.Equal(64, tuSinh.Khoa.Length);
        Assert.NotEqual(tuSinh.Khoa, new KhoaThanhToan("").Khoa);
    }
}
