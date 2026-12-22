using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Logging;
using NhaXe.Modules.BaiXe.Contracts;

namespace NhaXe.Camera;

public record KetQuaLayKhung(byte[]? AnhJpeg, string? Loi, string KenhLay);
public record KetQuaWebRtc(bool ThanhCong, string? SdpAnswer, string? Loi);

/// <summary>
/// Cổng kỹ thuật kết nối camera IP / RTSP / NVR thực tế qua go2rtc (WebRTC / MJPEG / snapshot)
/// hoặc kết nối trực tiếp HTTP MJPEG / HTTP snapshot / FFmpeg dự phòng.
/// </summary>
public interface ICameraGatewayClient
{
    Task<bool> DongBoLuongAsync(CameraThongTin camera, CancellationToken ct = default);
    Task<KetQuaLayKhung> ChupKhungHinhAsync(CameraThongTin camera, CancellationToken ct = default);
    Task<KetQuaWebRtc> GuiWebRtcOfferAsync(CameraThongTin camera, string sdpOffer, CancellationToken ct = default);
    Task<HttpResponseMessage?> MoLuongMjpegAsync(CameraThongTin camera, CancellationToken ct = default);
}

public sealed class Go2RtcGatewayClient : ICameraGatewayClient
{
    public const string HttpClientGateway = "CameraGateway";
    public const string HttpClientTrucTiep = "CameraTrucTiep";
    private const int KichThuocKhungToiDa = 5 * 1024 * 1024;

    private readonly IHttpClientFactory _httpFactory;
    private readonly CameraGatewayOptions _opt;
    private readonly ILogger<Go2RtcGatewayClient> _log;
    private readonly ConcurrentDictionary<int, string> _luongDaDangKy = new();

    public Go2RtcGatewayClient(IHttpClientFactory httpFactory, CameraGatewayOptions opt, ILogger<Go2RtcGatewayClient> log)
    {
        _httpFactory = httpFactory;
        _opt = opt;
        _log = log;
    }

    public async Task<bool> DongBoLuongAsync(CameraThongTin camera, CancellationToken ct = default)
    {
        if (!_opt.CoGateway || string.IsNullOrWhiteSpace(camera.NguonAnh)) return false;
        var loai = PhanTichNguonCamera.PhanLoai(camera.NguonAnh);
        if (loai is not (LoaiNguonCamera.Rtsp or LoaiNguonCamera.HttpMjpeg or LoaiNguonCamera.HttpSnapshot or LoaiNguonCamera.HttpVideo))
            return false;

        var src = camera.NguonAnh.Trim();
        if (_luongDaDangKy.TryGetValue(camera.Id, out var daCo) && string.Equals(daCo, src, StringComparison.Ordinal))
            return true;

        var ten = PhanTichNguonCamera.TenLuongGateway(camera.Id);
        var url = $"{_opt.GatewayUrl!.TrimEnd('/')}/api/streams?name={Uri.EscapeDataString(ten)}&src={Uri.EscapeDataString(src)}";
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(Math.Max(2, _opt.TimeoutKetNoiGiay)));
            var client = _httpFactory.CreateClient(HttpClientGateway);
            using var res = await client.PutAsync(url, null, cts.Token);
            if (!res.IsSuccessStatusCode)
            {
                _log.LogWarning("Đăng ký luồng go2rtc cho camera #{Id} thất bại: HTTP {Code}", camera.Id, (int)res.StatusCode);
                return false;
            }
            _luongDaDangKy[camera.Id] = src;
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            _log.LogDebug(ex, "Không kết nối được go2rtc khi đăng ký camera #{Id}", camera.Id);
            return false;
        }
    }

    public async Task<KetQuaLayKhung> ChupKhungHinhAsync(CameraThongTin camera, CancellationToken ct = default)
    {
        var loai = PhanTichNguonCamera.PhanLoai(camera.NguonAnh);
        return loai switch
        {
            LoaiNguonCamera.Rtsp => await ChupTuRtspAsync(camera, ct),
            LoaiNguonCamera.HttpMjpeg => await ChupTuHttpMjpegHoacGatewayAsync(camera, ct),
            LoaiNguonCamera.HttpSnapshot => await ChupTuHttpSnapshotAsync(camera, ct),
            LoaiNguonCamera.HttpVideo => await ChupTuGatewayHoacFfmpegAsync(camera, ct),
            LoaiNguonCamera.TepNoiBo => await DocTepNoiBoAsync(camera, ct),
            _ => new KetQuaLayKhung(null, $"Nguồn ảnh không hợp lệ: {PhanTichNguonCamera.AnMatKhau(camera.NguonAnh)}", "KHONG_HOP_LE")
        };
    }

    public async Task<KetQuaWebRtc> GuiWebRtcOfferAsync(CameraThongTin camera, string sdpOffer, CancellationToken ct = default)
    {
        if (!_opt.CoGateway)
            return new KetQuaWebRtc(false, null, "Chưa cấu hình gateway go2rtc (CameraGateway:GatewayUrl).");
        if (string.IsNullOrWhiteSpace(sdpOffer))
            return new KetQuaWebRtc(false, null, "Thiếu SDP offer.");

        var daDangKy = await DongBoLuongAsync(camera, ct);
        if (!daDangKy)
            return new KetQuaWebRtc(false, null, "Không thể đăng ký luồng camera lên gateway go2rtc.");

        var ten = PhanTichNguonCamera.TenLuongGateway(camera.Id);
        var url = $"{_opt.GatewayUrl!.TrimEnd('/')}/api/webrtc?src={Uri.EscapeDataString(ten)}";
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(Math.Max(5, _opt.TimeoutKetNoiGiay + 3)));
            var client = _httpFactory.CreateClient(HttpClientGateway);
            using var content = new StringContent(sdpOffer, Encoding.UTF8, "application/sdp");
            using var res = await client.PostAsync(url, content, cts.Token);
            var body = await res.Content.ReadAsStringAsync(cts.Token);
            if (!res.IsSuccessStatusCode)
            {
                _luongDaDangKy.TryRemove(camera.Id, out _);
                return new KetQuaWebRtc(false, null, $"Gateway WebRTC trả lỗi HTTP {(int)res.StatusCode}: {RutGon(body)}");
            }
            return new KetQuaWebRtc(true, body, null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            _luongDaDangKy.TryRemove(camera.Id, out _);
            return new KetQuaWebRtc(false, null, $"Lỗi kết nối gateway WebRTC: {RutGon(ex.Message)}");
        }
    }

    public async Task<HttpResponseMessage?> MoLuongMjpegAsync(CameraThongTin camera, CancellationToken ct = default)
    {
        var loai = PhanTichNguonCamera.PhanLoai(camera.NguonAnh);
        if (_opt.CoGateway && loai is LoaiNguonCamera.Rtsp or LoaiNguonCamera.HttpMjpeg or LoaiNguonCamera.HttpVideo)
        {
            if (await DongBoLuongAsync(camera, ct))
            {
                var ten = PhanTichNguonCamera.TenLuongGateway(camera.Id);
                var url = $"{_opt.GatewayUrl!.TrimEnd('/')}/api/stream.mjpeg?src={Uri.EscapeDataString(ten)}";
                try
                {
                    var client = _httpFactory.CreateClient(HttpClientGateway);
                    var req = new HttpRequestMessage(HttpMethod.Get, url);
                    var res = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
                    if (res.IsSuccessStatusCode) return res;
                    res.Dispose();
                    _luongDaDangKy.TryRemove(camera.Id, out _);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _log.LogDebug(ex, "Mở luồng MJPEG qua go2rtc cho camera #{Id} thất bại", camera.Id);
                }
            }
        }

        if (loai == LoaiNguonCamera.HttpMjpeg)
        {
            try
            {
                var client = _httpFactory.CreateClient(HttpClientTrucTiep);
                var req = new HttpRequestMessage(HttpMethod.Get, camera.NguonAnh.Trim());
                var res = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
                if (res.IsSuccessStatusCode) return res;
                res.Dispose();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _log.LogDebug(ex, "Mở luồng HTTP MJPEG trực tiếp cho camera #{Id} thất bại", camera.Id);
            }
        }

        return null;
    }

    private async Task<KetQuaLayKhung> ChupTuRtspAsync(CameraThongTin camera, CancellationToken ct)
    {
        string? loiGateway = null;
        if (_opt.CoGateway)
        {
            var kq = await ChupTuGo2RtcAsync(camera, ct);
            if (kq.AnhJpeg is { Length: > 0 }) return kq;
            loiGateway = kq.Loi;
        }

        var ff = await ChupBangFfmpegAsync(camera.NguonAnh.Trim(), ct);
        if (ff.AnhJpeg is { Length: > 0 }) return ff;

        var chiTiet = loiGateway is not null ? $"{loiGateway} | Dự phòng FFmpeg: {ff.Loi}" : ff.Loi;
        return new KetQuaLayKhung(null, chiTiet ?? "Không kết nối được luồng RTSP/NVR.", "RTSP");
    }

    private async Task<KetQuaLayKhung> ChupTuGatewayHoacFfmpegAsync(CameraThongTin camera, CancellationToken ct)
    {
        if (_opt.CoGateway)
        {
            var kq = await ChupTuGo2RtcAsync(camera, ct);
            if (kq.AnhJpeg is { Length: > 0 }) return kq;
        }
        return await ChupBangFfmpegAsync(camera.NguonAnh.Trim(), ct);
    }

    private async Task<KetQuaLayKhung> ChupTuGo2RtcAsync(CameraThongTin camera, CancellationToken ct)
    {
        if (!await DongBoLuongAsync(camera, ct))
            return new KetQuaLayKhung(null, "Gateway go2rtc không phản hồi hoặc không đăng ký được luồng.", "GO2RTC");

        var ten = PhanTichNguonCamera.TenLuongGateway(camera.Id);
        var url = $"{_opt.GatewayUrl!.TrimEnd('/')}/api/frame.jpeg?src={Uri.EscapeDataString(ten)}";
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(Math.Max(2, _opt.TimeoutKetNoiGiay)));
            var client = _httpFactory.CreateClient(HttpClientGateway);
            using var res = await client.GetAsync(url, cts.Token);
            if (!res.IsSuccessStatusCode)
            {
                _luongDaDangKy.TryRemove(camera.Id, out _);
                return new KetQuaLayKhung(null, $"go2rtc không lấy được khung hình (HTTP {(int)res.StatusCode}).", "GO2RTC");
            }
            var bytes = await res.Content.ReadAsByteArrayAsync(cts.Token);
            if (bytes.Length < 128)
                return new KetQuaLayKhung(null, "go2rtc trả về khung hình rỗng.", "GO2RTC");
            return new KetQuaLayKhung(bytes, null, "GO2RTC");
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            _luongDaDangKy.TryRemove(camera.Id, out _);
            return new KetQuaLayKhung(null, $"Lỗi lấy khung hình từ go2rtc: {RutGon(ex.Message)}", "GO2RTC");
        }
    }

    private async Task<KetQuaLayKhung> ChupTuHttpSnapshotAsync(CameraThongTin camera, CancellationToken ct)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(Math.Max(2, _opt.TimeoutKetNoiGiay)));
            var client = _httpFactory.CreateClient(HttpClientTrucTiep);
            using var res = await client.GetAsync(camera.NguonAnh.Trim(), cts.Token);
            if (!res.IsSuccessStatusCode)
                return new KetQuaLayKhung(null, $"Camera HTTP trả lỗi {(int)res.StatusCode}.", "HTTP_SNAPSHOT");
            var bytes = await res.Content.ReadAsByteArrayAsync(cts.Token);
            if (bytes.Length < 64 || bytes.Length > KichThuocKhungToiDa)
                return new KetQuaLayKhung(null, "Khung hình HTTP không hợp lệ hoặc vượt 5 MB.", "HTTP_SNAPSHOT");
            return new KetQuaLayKhung(bytes, null, "HTTP_SNAPSHOT");
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            return new KetQuaLayKhung(null, $"Không kết nối được camera HTTP: {RutGon(ex.Message)}", "HTTP_SNAPSHOT");
        }
    }

    private async Task<KetQuaLayKhung> ChupTuHttpMjpegHoacGatewayAsync(CameraThongTin camera, CancellationToken ct)
    {
        if (_opt.CoGateway)
        {
            var viaGw = await ChupTuGo2RtcAsync(camera, ct);
            if (viaGw.AnhJpeg is { Length: > 0 }) return viaGw;
        }

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(Math.Max(2, _opt.TimeoutKetNoiGiay)));
            var client = _httpFactory.CreateClient(HttpClientTrucTiep);
            using var req = new HttpRequestMessage(HttpMethod.Get, camera.NguonAnh.Trim());
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("multipart/x-mixed-replace"));
            using var res = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token);
            if (!res.IsSuccessStatusCode)
                return new KetQuaLayKhung(null, $"Camera MJPEG trả lỗi {(int)res.StatusCode}.", "HTTP_MJPEG");
            await using var stream = await res.Content.ReadAsStreamAsync(cts.Token);
            var jpeg = await DocMotKhungJpegTuLuongAsync(stream, KichThuocKhungToiDa, cts.Token);
            return jpeg is { Length: > 0 }
                ? new KetQuaLayKhung(jpeg, null, "HTTP_MJPEG")
                : new KetQuaLayKhung(null, "Không tách được khung JPEG từ luồng MJPEG.", "HTTP_MJPEG");
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            return new KetQuaLayKhung(null, $"Lỗi đọc luồng MJPEG: {RutGon(ex.Message)}", "HTTP_MJPEG");
        }
    }

    /// <summary>Tách đúng 1 khung ảnh JPEG (SOI 0xFF 0xD8 .. EOI 0xFF 0xD9) từ luồng MJPEG multipart.</summary>
    public static async Task<byte[]?> DocMotKhungJpegTuLuongAsync(Stream stream, int toiDaBytes, CancellationToken ct)
    {
        var buf = new byte[16 * 1024];
        using var ms = new MemoryStream();
        var daThaySoi = false;
        int prev = -1;
        while (ms.Length < toiDaBytes)
        {
            var n = await stream.ReadAsync(buf, ct);
            if (n <= 0) break;
            for (var i = 0; i < n; i++)
            {
                var b = buf[i];
                if (!daThaySoi)
                {
                    if (prev == 0xFF && b == 0xD8)
                    {
                        daThaySoi = true;
                        ms.WriteByte(0xFF);
                        ms.WriteByte(0xD8);
                    }
                }
                else
                {
                    ms.WriteByte(b);
                    if (prev == 0xFF && b == 0xD9) return ms.ToArray();
                    if (ms.Length >= toiDaBytes) return null;
                }
                prev = b;
            }
        }
        return null;
    }

    private async Task<KetQuaLayKhung> ChupBangFfmpegAsync(string url, CancellationToken ct)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = string.IsNullOrWhiteSpace(_opt.FfmpegPath) ? "ffmpeg" : _opt.FfmpegPath,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            psi.ArgumentList.Add("-hide_banner");
            psi.ArgumentList.Add("-loglevel");
            psi.ArgumentList.Add("error");
            if (url.StartsWith("rtsp", StringComparison.OrdinalIgnoreCase))
            {
                psi.ArgumentList.Add("-rtsp_transport");
                psi.ArgumentList.Add("tcp");
            }
            psi.ArgumentList.Add("-i");
            psi.ArgumentList.Add(url);
            psi.ArgumentList.Add("-frames:v");
            psi.ArgumentList.Add("1");
            psi.ArgumentList.Add("-f");
            psi.ArgumentList.Add("image2pipe");
            psi.ArgumentList.Add("-vcodec");
            psi.ArgumentList.Add("mjpeg");
            psi.ArgumentList.Add("-");

            using var proc = Process.Start(psi);
            if (proc is null)
                return new KetQuaLayKhung(null, "Không khởi chạy được tiến trình FFmpeg.", "FFMPEG");

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(Math.Max(3, _opt.TimeoutKetNoiGiay)));

            using var ms = new MemoryStream();
            var docOut = proc.StandardOutput.BaseStream.CopyToAsync(ms, cts.Token);
            var docErr = proc.StandardError.ReadToEndAsync(cts.Token);
            try
            {
                await Task.WhenAll(docOut, docErr, proc.WaitForExitAsync(cts.Token));
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                try { proc.Kill(entireProcessTree: true); } catch { }
                return new KetQuaLayKhung(null, $"Quá thời gian kết nối nguồn RTSP/NVR ({_opt.TimeoutKetNoiGiay}s).", "FFMPEG");
            }

            if (proc.ExitCode == 0 && ms.Length > 128)
                return new KetQuaLayKhung(ms.ToArray(), null, "FFMPEG");

            var err = RutGon(docErr.Result);
            return new KetQuaLayKhung(null, string.IsNullOrWhiteSpace(err) ? "FFmpeg không đọc được khung hình từ nguồn RTSP." : err, "FFMPEG");
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            return new KetQuaLayKhung(null, $"Không thể kết nối RTSP/NVR (kiểm tra go2rtc hoặc FFmpeg): {RutGon(ex.Message)}", "FFMPEG");
        }
    }

    private async Task<KetQuaLayKhung> DocTepNoiBoAsync(CameraThongTin camera, CancellationToken ct)
    {
        var raw = camera.NguonAnh.Trim();
        string? duongDan = null;
        if (Path.IsPathRooted(raw) && File.Exists(raw))
        {
            duongDan = raw;
        }
        else if (!string.IsNullOrWhiteSpace(_opt.ThuMucAnhMau))
        {
            var rel = raw.TrimStart('/', '\\').Replace('/', Path.DirectorySeparatorChar);
            var ghep = Path.GetFullPath(Path.Combine(_opt.ThuMucAnhMau, rel));
            var goc = Path.GetFullPath(_opt.ThuMucAnhMau);
            if (ghep.StartsWith(goc, StringComparison.OrdinalIgnoreCase) && File.Exists(ghep))
                duongDan = ghep;
        }

        if (duongDan is null)
            return new KetQuaLayKhung(null, $"Chưa tìm thấy tệp ảnh mẫu hoặc chưa cấu hình URL IP/RTSP ({raw}).", "TEP_NOI_BO");

        var bytes = await File.ReadAllBytesAsync(duongDan, ct);
        return bytes.Length > 0
            ? new KetQuaLayKhung(bytes, null, "TEP_NOI_BO")
            : new KetQuaLayKhung(null, "Tệp ảnh mẫu rỗng.", "TEP_NOI_BO");
    }

    private static string RutGon(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        var clean = s.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return clean.Length > 200 ? clean[..200] : clean;
    }
}
