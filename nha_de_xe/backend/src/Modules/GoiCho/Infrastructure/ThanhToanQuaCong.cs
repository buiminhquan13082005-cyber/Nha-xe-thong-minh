using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NhaXe.Modules.GoiCho.Application;
using NhaXe.SharedKernel;

namespace NhaXe.Modules.GoiCho.Infrastructure;

public sealed class DonThanhToanRepository(GoiChoDbContext db) : IDonThanhToanRepository
{
    public Task<DonThanhToan?> TimTheoMaAsync(string maDon, CancellationToken ct) =>
        db.DonThanhToans.FirstOrDefaultAsync(x => x.MaDon == maDon, ct);

    public void Them(DonThanhToan don) => db.DonThanhToans.Add(don);

    public Task LuuAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    public async Task<bool> GianhXuLyAsync(int donId, CancellationToken ct) =>
        await db.DonThanhToans
            .Where(x => x.Id == donId && x.TrangThai == TrangThaiDon.Cho)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.TrangThai, TrangThaiDon.DangXuLy), ct) == 1;

    public Task TaiLaiAsync(DonThanhToan don, CancellationToken ct) => db.Entry(don).ReloadAsync(ct);
}

/// <summary>
/// Nhà xe gọi cổng thanh toán qua HTTP, mỗi yêu cầu ký HMAC (như PaymentService của Cinema gọi PaymentGateway).
/// Cổng giả chạy cùng container nên địa chỉ là http://localhost:8080/... (không qua NGINX, không ra Internet).
/// </summary>
public sealed class CongThanhToanQuaHttp(KhoaThanhToan khoa, CauHinhThanhToan cauHinh) : ICongThanhToan
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };

    public async Task<HoaDonCong> TaoHoaDonAsync(string maDon, long soTien, string noiDung, CancellationToken ct)
    {
        var chuKy = ChuKyThanhToan.Ky(ChuKyThanhToan.DuLieuTaoHoaDon(maDon, soTien), khoa.Khoa);
        var res = await GuiAsync($"{cauHinh.DiaChiCong}/tao-hoa-don", new { maDon, soTien, noiDung, chuKy }, ct);
        return await res.Content.ReadFromJsonAsync<HoaDonCong>(ct) ?? throw LoiCong();
    }

    public async Task NguoiDungTraAsync(string maDon, long soTien, string maHoaDon, CancellationToken ct)
    {
        var chuKy = ChuKyThanhToan.Ky(ChuKyThanhToan.DuLieuNguoiDungTra(maDon, soTien, maHoaDon), khoa.Khoa);
        await GuiAsync($"{cauHinh.DiaChiCong}/nguoi-dung-tra", new { maDon, soTien, maHoaDon, chuKy }, ct);
    }

    private static async Task<HttpResponseMessage> GuiAsync(string url, object body, CancellationToken ct)
    {
        HttpResponseMessage res;
        try { res = await Http.PostAsJsonAsync(url, body, ct); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        { throw LoiCong(); }
        if (!res.IsSuccessStatusCode) throw LoiCong();
        return res;
    }

    private static LoiNghiepVu LoiCong() => new(LoaiLoi.DichVuTamNgung, "CONG_THANH_TOAN_LOI",
        "Cổng thanh toán đang không phản hồi. Vui lòng thử lại sau ít phút.");
}

public static class ThanhToanQuaCongDependencyInjection
{
    /// <param name="khoa">.env THANH_TOAN_KHOA. Trống: tự sinh khoá ngẫu nhiên mỗi lần API chạy.</param>
    /// <param name="diaChiNoiBo">Địa chỉ API tự gọi chính nó (trong container: http://localhost:8080).</param>
    public static IServiceCollection AddThanhToanQuaCong(this IServiceCollection s, string? khoa, string diaChiNoiBo)
    {
        var goc = diaChiNoiBo.TrimEnd('/');
        s.AddSingleton(new KhoaThanhToan(khoa));
        s.AddSingleton(new CauHinhThanhToan($"{goc}/api/cong-thanh-toan-gia", $"{goc}/api/thanh-toan/callback"));
        s.AddScoped<IDonThanhToanRepository, DonThanhToanRepository>();
        s.AddScoped<ICongThanhToan, CongThanhToanQuaHttp>(); // đổi sang VNPay / MoMo: chỉ sửa dòng này
        return s;
    }
}
