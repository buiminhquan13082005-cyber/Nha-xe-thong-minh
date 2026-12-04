using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using NhaXe.Modules.TaiKhoan.Application;
using NhaXe.Modules.ThongBao.Application;
using NhaXe.Modules.ThongBao.Contracts;
using NhaXe.Modules.ThongBao.Infrastructure;
using TK = NhaXe.Modules.TaiKhoan.Domain.TaiKhoan;

namespace NhaXe.Tests.ThongBao;

/// <summary>Thông báo đẩy điện thoại (Expo Push): soạn tin, xếp hàng, gửi lô, dọn mã chết, mã đẩy theo phiên.</summary>
public class DayDienThoaiTests
{
    private const string Ma1 = "ExponentPushToken[aaaaaaaaaaaaaaaaaaaaaa]";
    private const string Ma2 = "ExponentPushToken[bbbbbbbbbbbbbbbbbbbbbb]";

    private sealed class HangDoiGia : IDayDienThoai
    {
        public List<TinDay> Ds { get; } = new();
        public void XepHang(IReadOnlyList<TinDay> ds) => Ds.AddRange(ds);
    }
    private sealed class SignalRHong : IDayThoiGianThuc
    {
        public Task DayAsync(IReadOnlyList<TinDay> ds, CancellationToken ct) => throw new InvalidOperationException("hub lỗi");
    }
    private sealed class ClientGia(Func<IReadOnlyList<TinDayDienThoai>, IReadOnlyList<VeDay>>? tra = null) : IExpoPushClient
    {
        public List<IReadOnlyList<TinDayDienThoai>> DaGui { get; } = new();
        public Task<IReadOnlyList<VeDay>> GuiAsync(IReadOnlyList<TinDayDienThoai> ds, CancellationToken ct)
        {
            DaGui.Add(ds);
            return Task.FromResult(tra?.Invoke(ds) ?? ds.Select(_ => new VeDay("ok", null, null)).ToList());
        }
    }

    // ---------- Soạn tin ----------

    [Fact]
    public void XacNhanRa_di_kenh_gap_uu_tien_cao_song_60_giay()
    {
        var t = SoanTinDay.Soan(new TinDay(2, 15, "RA", "Xe 51G01440 đang ở cổng ra", HanhDongThongBao.XacNhanRa, 77), Ma1);
        Assert.Equal(Ma1, t.To);
        Assert.Equal("xac-nhan-ra", t.ChannelId);
        Assert.Equal("high", t.Priority);
        Assert.Equal(60, t.Ttl);
        Assert.Equal("Xe của bạn đang ở cổng ra", t.Title);
        Assert.Equal(HanhDongThongBao.XacNhanRa, t.Data["hanhDong"]);
        Assert.Equal(77, t.Data["thamChieuId"]);
        Assert.Equal(15, t.Data["id"]);
    }

    [Fact]
    public void Tin_thuong_khong_dat_ttl_va_di_kenh_mac_dinh()
    {
        var t = SoanTinDay.Soan(new TinDay(2, 16, "SAP_HET_HAN", "Gói sắp hết hạn", HanhDongThongBao.MuaGoi, 3), Ma1);
        Assert.Equal("mac-dinh", t.ChannelId);
        Assert.Equal("default", t.Priority);
        Assert.Null(t.Ttl);
    }

    // ---------- ThongBaoModule xếp hàng ----------

    [Fact]
    public async Task Luu_xong_thi_xep_hang_day_dien_thoai()
    {
        var q = new HangDoiGia();
        var m = new ThongBaoModule(new FakeThongBaoStore(), new FakeTaiKhoanModule(), null, q);
        await m.GuiNhieuAsync([2, 3], "RA", "Xe đang ở cổng ra", new DichThongBao(HanhDongThongBao.XacNhanRa, 9));
        Assert.Equal([2, 3], q.Ds.Select(t => t.TaiKhoanId));
        Assert.All(q.Ds, t => Assert.Equal(9, t.ThamChieuId));
    }

    [Fact]
    public async Task Tin_bi_chong_lap_thi_khong_rung_dien_thoai_lan_hai()
    {
        var q = new HangDoiGia();
        var m = new ThongBaoModule(new FakeThongBaoStore(), new FakeTaiKhoanModule(), null, q);
        await m.GuiAsync(2, "RA", "Xe đang ở cổng ra", new DichThongBao(HanhDongThongBao.XacNhanRa, 9));
        await m.GuiAsync(2, "RA", "Xe đang ở cổng ra", new DichThongBao(HanhDongThongBao.XacNhanRa, 9)); // bản API thứ 2 xử lý cùng xe
        Assert.Single(q.Ds);
    }

    [Fact]
    public async Task SignalR_hong_van_day_dien_thoai_va_khong_nem_loi()
    {
        var q = new HangDoiGia();
        var m = new ThongBaoModule(new FakeThongBaoStore(), new FakeTaiKhoanModule(), new SignalRHong(), q);
        await m.GuiAsync(2, "VAO", "Xe đã vào");
        Assert.Single(q.Ds);
    }

    [Fact]
    public async Task Khong_bat_day_dien_thoai_thi_chay_nhu_cu()
    {
        var store = new FakeThongBaoStore();
        await new ThongBaoModule(store, new FakeTaiKhoanModule()).GuiAsync(2, "VAO", "Xe đã vào");
        Assert.Single(store.Ds);
    }

    [Fact]
    public void Hang_doi_day_thi_bo_tin_cu_nhat_khong_chan_nguoi_goi()
    {
        var q = new HangDoiDayDienThoai();
        q.XepHang(Enumerable.Range(1, HangDoiDayDienThoai.SucChua + 5).Select(i => new TinDay(2, i, "VAO", "x", null, null)).ToList());
        Assert.True(q.Doc.TryRead(out var dau));
        Assert.Equal(6, dau!.Id); // 5 tin cũ nhất bị bỏ
    }

    // ---------- Gửi lô ----------

    [Fact]
    public async Task Chi_gui_cho_tai_khoan_co_ma_day()
    {
        var tk = new FakeTaiKhoanModule(); tk.MaDay[2] = Ma1; // tài khoản 3 (web / Admin) không có mã
        var client = new ClientGia();
        await new GuiLoDayDienThoai(client, NullLogger<GuiLoDayDienThoai>.Instance).XuLyAsync(
            [new TinDay(2, 1, "VAO", "a", null, null), new TinDay(3, 2, "VAO", "a", null, null)], tk, default);
        Assert.Equal([Ma1], client.DaGui.Single().Select(t => t.To));
    }

    [Fact]
    public async Task Khong_ai_co_ma_thi_khong_goi_mang()
    {
        var client = new ClientGia();
        await new GuiLoDayDienThoai(client, NullLogger<GuiLoDayDienThoai>.Instance).XuLyAsync(
            [new TinDay(3, 1, "VAO", "a", null, null)], new FakeTaiKhoanModule(), default);
        Assert.Empty(client.DaGui);
    }

    [Fact]
    public async Task Ma_chet_DeviceNotRegistered_thi_xoa_ma_cua_dung_tai_khoan()
    {
        var tk = new FakeTaiKhoanModule(); tk.MaDay[2] = Ma1; tk.MaDay[3] = Ma2;
        var client = new ClientGia(ds => ds.Select(t => t.To == Ma2
            ? new VeDay("error", "not registered", "DeviceNotRegistered") : new VeDay("ok", null, null)).ToList());
        await new GuiLoDayDienThoai(client, NullLogger<GuiLoDayDienThoai>.Instance).XuLyAsync(
            [new TinDay(2, 1, "VAO", "a", null, null), new TinDay(3, 2, "VAO", "a", null, null)], tk, default);
        Assert.Equal([(3, Ma2)], tk.DaXoaMaDay);
        Assert.True(tk.MaDay.ContainsKey(2));
    }

    [Fact]
    public async Task Loi_khac_cua_Expo_khong_xoa_ma()
    {
        var tk = new FakeTaiKhoanModule(); tk.MaDay[2] = Ma1;
        var client = new ClientGia(ds => ds.Select(_ => new VeDay("error", "too big", "MessageTooBig")).ToList());
        await new GuiLoDayDienThoai(client, NullLogger<GuiLoDayDienThoai>.Instance).XuLyAsync([new TinDay(2, 1, "VAO", "a", null, null)], tk, default);
        Assert.Empty(tk.DaXoaMaDay);
    }

    // ---------- Gọi HTTP Expo: đúng tên trường JSON, đọc đúng ticket ----------

    private sealed class HandlerGia(string traVe, HttpStatusCode ma = HttpStatusCode.OK) : HttpMessageHandler
    {
        public string? Body; public string? Auth;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
        {
            Body = await req.Content!.ReadAsStringAsync(ct);
            Auth = req.Headers.Authorization?.ToString();
            return new HttpResponseMessage(ma) { Content = new StringContent(traVe, Encoding.UTF8, "application/json") };
        }
    }

    [Fact]
    public async Task ExpoPushClient_gui_dung_dinh_dang_va_doc_ticket_loi()
    {
        var h = new HandlerGia("""{"data":[{"status":"ok","id":"x1"},{"status":"error","message":"m","details":{"error":"DeviceNotRegistered"}}]}""");
        var c = new ExpoPushClient(new HttpClient(h), new ThongBaoDayOptions(true, "bi-mat"));
        var ve = await c.GuiAsync([
            SoanTinDay.Soan(new TinDay(2, 1, "RA", "Xe ở cổng ra", HanhDongThongBao.XacNhanRa, 5), Ma1),
            SoanTinDay.Soan(new TinDay(3, 2, "VAO", "Xe đã vào", null, null), Ma2)], default);

        Assert.Equal("Bearer bi-mat", h.Auth);
        using var doc = JsonDocument.Parse(h.Body!);
        var a = doc.RootElement[0]; var b = doc.RootElement[1];
        Assert.Equal(Ma1, a.GetProperty("to").GetString());
        Assert.Equal("xac-nhan-ra", a.GetProperty("channelId").GetString());
        Assert.Equal(60, a.GetProperty("ttl").GetInt32());
        Assert.Equal("high", a.GetProperty("priority").GetString());
        Assert.Equal(5, a.GetProperty("data").GetProperty("thamChieuId").GetInt32());
        Assert.False(b.TryGetProperty("ttl", out _)); // null thì không gửi trường này
        Assert.Equal("ok", ve[0].Status);
        Assert.Equal("DeviceNotRegistered", ve[1].LoiChiTiet);
    }

    [Fact]
    public async Task ExpoPushClient_loi_toan_bo_thi_nem_de_tien_trinh_nen_ghi_log()
    {
        var h = new HandlerGia("""{"errors":[{"code":"VALIDATION_ERROR","message":"bad"}]}""", HttpStatusCode.BadRequest);
        var c = new ExpoPushClient(new HttpClient(h), new ThongBaoDayOptions(true));
        var e = await Assert.ThrowsAsync<HttpRequestException>(() => c.GuiAsync([SoanTinDay.Soan(new TinDay(2, 1, "VAO", "a", null, null), Ma1)], default));
        Assert.Contains("bad", e.Message);
        Assert.Null(h.Auth); // không cấu hình access token thì không gửi header
    }

    // ---------- Mã đẩy gắn với phiên (module TaiKhoan) ----------

    private static TK TaiKhoanDangNhap(string phien, string? ma)
    { var t = new TK(2, "An", "0900000002", "hash:x", "USER"); t.MoPhienMoi(phien, DateTime.Now, ma); return t; }

    [Theory]
    [InlineData(Ma1, true)]
    [InlineData("ExpoPushToken[abc-123_X]", true)]
    [InlineData("  " + Ma1 + "  ", true)]
    [InlineData("fcm-token-thô", false)]
    [InlineData("ExponentPushToken[]", false)]
    [InlineData("ExponentPushToken[a b]", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void ChuanHoaMaDay_chi_nhan_ma_Expo(string? ma, bool hopLe) =>
        Assert.Equal(hopLe, TK.ChuanHoaMaDay(ma) is not null);

    [Fact]
    public void Dang_nhap_voi_ma_sai_dang_van_thanh_cong_nhung_khong_luu_ma()
    {
        var t = TaiKhoanDangNhap("p1", "rác");
        Assert.Equal("p1", t.PhienHienTai);
        Assert.Null(t.MaDay);
    }

    [Fact]
    public async Task Dang_xuat_thi_xoa_ma_day_khong_con_rung_may_cu()
    {
        var repo = new FakeTaiKhoanRepository(); repo.Ds.Add(TaiKhoanDangNhap("p1", Ma1));
        await new DangXuatUseCase(repo).ThucHienAsync(2, "p1");
        Assert.Null(repo.Ds[0].MaDay);
    }

    [Fact]
    public async Task CapNhatMaDay_cho_phien_hien_tai()
    {
        var repo = new FakeTaiKhoanRepository(); repo.Ds.Add(TaiKhoanDangNhap("p1", null));
        await new CapNhatMaDayUseCase(repo).ThucHienAsync(2, "p1", new CapNhatMaDayLenh(Ma2));
        Assert.Equal(Ma2, repo.Ds[0].MaDay);
        await new CapNhatMaDayUseCase(repo).ThucHienAsync(2, "p1", new CapNhatMaDayLenh(null)); // tắt quyền thông báo
        Assert.Null(repo.Ds[0].MaDay);
    }

    [Fact]
    public async Task May_cu_bi_dang_nhap_de_khong_gianh_lai_duoc_thong_bao()
    {
        var repo = new FakeTaiKhoanRepository(); repo.Ds.Add(TaiKhoanDangNhap("p-moi", Ma1));
        var e = await Assert.ThrowsAsync<NhaXe.SharedKernel.LoiNghiepVu>(() =>
            new CapNhatMaDayUseCase(repo).ThucHienAsync(2, "p-cu", new CapNhatMaDayLenh(Ma2)));
        Assert.Equal("PHIEN_HET_HIEU_LUC", e.Ma);
        Assert.Equal(Ma1, repo.Ds[0].MaDay);
    }

    [Fact]
    public async Task XoaMaDay_chi_xoa_khi_van_la_dung_ma()
    {
        var repo = new FakeTaiKhoanRepository(); repo.Ds.Add(TaiKhoanDangNhap("p1", Ma2)); // đã đăng nhập lại, có mã mới
        var m = new TaiKhoanModule(repo);
        await m.XoaMaDayAsync(2, Ma1);
        Assert.Equal(Ma2, repo.Ds[0].MaDay);
        await m.XoaMaDayAsync(2, Ma2);
        Assert.Null(repo.Ds[0].MaDay);
    }
}
