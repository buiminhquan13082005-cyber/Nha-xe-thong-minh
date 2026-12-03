using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NhaXe.Modules.TaiKhoan.Contracts;
using NhaXe.Modules.ThongBao.Application;

namespace NhaXe.Modules.ThongBao.Infrastructure;

/// <summary>Cấu hình đẩy điện thoại (appsettings / biến môi trường ThongBaoDay__*). Bat = false: không đăng ký gì cả.</summary>
public record ThongBaoDayOptions(bool Bat, string? AccessToken = null, string DiaChi = "https://exp.host/--/api/v2/push/send");

/// <summary>Hàng đợi trong RAM, có giới hạn: mạng ra Expo chậm / đứt thì bỏ tin CŨ nhất, không làm đầy bộ nhớ API.</summary>
public sealed class HangDoiDayDienThoai : IDayDienThoai
{
    public const int SucChua = 1000;
    private readonly Channel<TinDay> Kenh = Channel.CreateBounded<TinDay>(
        new BoundedChannelOptions(SucChua) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });

    public ChannelReader<TinDay> Doc => Kenh.Reader;
    public void XepHang(IReadOnlyList<TinDay> ds) { foreach (var t in ds) Kenh.Writer.TryWrite(t); }
}

/// <summary>Kết quả Expo trả cho từng tin (cùng thứ tự với tin gửi đi).</summary>
public record VeDay(string Status, string? Message, string? LoiChiTiet);

public interface IExpoPushClient
{
    Task<IReadOnlyList<VeDay>> GuiAsync(IReadOnlyList<TinDayDienThoai> ds, CancellationToken ct);
}

/// <summary>Gọi Expo Push API: POST mảng tối đa 100 tin, nhận mảng "ticket" cùng thứ tự.</summary>
public sealed class ExpoPushClient(HttpClient http, ThongBaoDayOptions opt) : IExpoPushClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    public async Task<IReadOnlyList<VeDay>> GuiAsync(IReadOnlyList<TinDayDienThoai> ds, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, opt.DiaChi) { Content = JsonContent.Create(ds, options: Json) };
        if (!string.IsNullOrWhiteSpace(opt.AccessToken)) req.Headers.Authorization = new("Bearer", opt.AccessToken);
        using var res = await http.SendAsync(req, ct);
        var body = await res.Content.ReadFromJsonAsync<PhanHoi>(Json, ct);
        if (!res.IsSuccessStatusCode || body?.Data is null)
            throw new HttpRequestException($"Expo Push trả {(int)res.StatusCode}: {body?.Errors?.FirstOrDefault()?.Message}");
        return body.Data.Select(v => new VeDay(v.Status, v.Message, v.Details?.Error)).ToList();
    }

    private sealed record PhanHoi(List<Ve>? Data, List<LoiExpo>? Errors);
    private sealed record Ve(string Status, string? Id, string? Message, ChiTiet? Details);
    private sealed record ChiTiet(string? Error);
    private sealed record LoiExpo(string? Code, string? Message);
}

/// <summary>
/// Xử lý một lô tin: hỏi TaiKhoan mã đẩy của người nhận → soạn tin → gửi Expo → mã đã chết (DeviceNotRegistered) thì xoá.
/// Tách khỏi BackgroundService để test được bằng client giả.
/// </summary>
public sealed class GuiLoDayDienThoai(IExpoPushClient client, ILogger<GuiLoDayDienThoai> log)
{
    public const int ToiDaMoiLo = 100; // giới hạn của Expo Push API

    public async Task XuLyAsync(IReadOnlyList<TinDay> lo, ITaiKhoanModule taiKhoan, CancellationToken ct)
    {
        var ma = await taiKhoan.LayMaDayAsync(lo.Select(t => t.TaiKhoanId), ct); // web / Admin không có mã: tự bị bỏ qua
        var gui = lo.Where(t => ma.ContainsKey(t.TaiKhoanId)).Select(t => (t.TaiKhoanId, Tin: SoanTinDay.Soan(t, ma[t.TaiKhoanId]))).ToList();
        if (gui.Count == 0) return;

        var ve = await client.GuiAsync(gui.Select(g => g.Tin).ToList(), ct);
        for (var i = 0; i < Math.Min(ve.Count, gui.Count); i++)
        {
            if (ve[i].Status == "ok") continue;
            log.LogWarning("Expo từ chối tin đẩy cho tài khoản {Id}: {Loi} {Msg}", gui[i].TaiKhoanId, ve[i].LoiChiTiet, ve[i].Message);
            if (ve[i].LoiChiTiet == "DeviceNotRegistered") // gỡ app / tắt quyền: xoá mã để không gửi vào chỗ chết nữa
                await taiKhoan.XoaMaDayAsync(gui[i].TaiKhoanId, gui[i].Tin.To, ct);
        }
    }
}

/// <summary>Tiến trình nền: đọc hàng đợi, gom tối đa 100 tin mỗi lô rồi gửi. Lỗi mạng chỉ ghi log, không làm sập API.</summary>
public sealed class GuiDayDienThoaiNen(HangDoiDayDienThoai hangDoi, IServiceScopeFactory scopes, ILogger<GuiDayDienThoaiNen> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        var doc = hangDoi.Doc;
        while (await doc.WaitToReadAsync(stop))
        {
            var lo = new List<TinDay>();
            while (lo.Count < GuiLoDayDienThoai.ToiDaMoiLo && doc.TryRead(out var t)) lo.Add(t);
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<GuiLoDayDienThoai>()
                    .XuLyAsync(lo, scope.ServiceProvider.GetRequiredService<ITaiKhoanModule>(), stop);
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { return; }
            catch (Exception e) { log.LogWarning(e, "Không gửi được {So} tin đẩy điện thoại (tin vẫn nằm trong hộp thư)", lo.Count); }
        }
    }
}
