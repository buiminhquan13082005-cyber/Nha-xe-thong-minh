namespace NhaXe.Camera;

/// <summary>Cấu hình kết nối gateway camera (go2rtc / FFmpeg), lịch quét AI đồng thời và ngưỡng mất kết nối.</summary>
public sealed class CameraGatewayOptions
{
    /// <summary>URL nội bộ của dịch vụ go2rtc (vd. http://go2rtc:1984). Để trống nếu chưa bật go2rtc.</summary>
    public string? GatewayUrl { get; set; }

    /// <summary>Đường dẫn tệp thực thi ffmpeg dùng làm dự phòng đọc RTSP/NVR khi go2rtc không khả dụng.</summary>
    public string FfmpegPath { get; set; } = "ffmpeg";

    /// <summary>Thư mục gốc chứa ảnh mẫu nội bộ (nếu camera dùng đường dẫn /demo/... hoặc /anh-mau/...).</summary>
    public string? ThuMucAnhMau { get; set; }

    /// <summary>Bật worker quét AI đồng thời trên tất cả camera đang bật.</summary>
    public bool BatTuDongAi { get; set; } = true;

    /// <summary>Chu kỳ quét AI biển số cho camera khu (KHU_VAO / KHU_RA / LOI_VAO_KHU), tính bằng giây.</summary>
    public int ChuKyQuetAiGiay { get; set; } = 2;

    /// <summary>Chu kỳ quét AI ô trống PKLot cho camera giám sát ô đỗ (GIAM_SAT), tính bằng giây.</summary>
    public int ChuKyQuetOTrongGiay { get; set; } = 15;

    /// <summary>Số camera tối đa được xử lý AI đồng thời.</summary>
    public int SoCameraAiDongThoi { get; set; } = 4;

    /// <summary>Số lần lỗi liên tiếp trước khi chuyển từ LOI_KET_NOI sang MAT_KET_NOI và gửi cảnh báo Admin.</summary>
    public int NguongLoiMatKetNoi { get; set; } = 3;

    /// <summary>Thời gian chờ tối đa (giây) cho mỗi lần kết nối/lấy khung hình từ camera hoặc gateway.</summary>
    public int TimeoutKetNoiGiay { get; set; } = 5;

    public bool CoGateway => !string.IsNullOrWhiteSpace(GatewayUrl) && Uri.TryCreate(GatewayUrl.Trim(), UriKind.Absolute, out _);
}

public enum LoaiNguonCamera
{
    KhongHopLe,
    Rtsp,
    HttpMjpeg,
    HttpSnapshot,
    HttpVideo,
    TepNoiBo
}

/// <summary>Phân loại nguồn ảnh camera (RTSP/NVR, HTTP MJPEG, HTTP snapshot, video, tệp nội bộ) và che thông tin đăng nhập.</summary>
public static class PhanTichNguonCamera
{
    public static LoaiNguonCamera PhanLoai(string? nguonAnh)
    {
        var s = (nguonAnh ?? "").Trim();
        if (s.Length == 0) return LoaiNguonCamera.KhongHopLe;
        if (s.StartsWith("rtsp://", StringComparison.OrdinalIgnoreCase)
            || s.StartsWith("rtsps://", StringComparison.OrdinalIgnoreCase))
            return LoaiNguonCamera.Rtsp;

        if (s.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || s.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            if (!Uri.TryCreate(s, UriKind.Absolute, out var uri)) return LoaiNguonCamera.KhongHopLe;
            var path = uri.AbsolutePath.ToLowerInvariant();
            var query = uri.Query.ToLowerInvariant();
            if (path.EndsWith(".mjpg") || path.EndsWith(".mjpeg")
                || path.Contains("mjpeg") || path.Contains("/mjpg/") || path.Contains("video.cgi")
                || query.Contains("mjpeg") || query.Contains("mjpg"))
                return LoaiNguonCamera.HttpMjpeg;
            if (path.EndsWith(".mp4") || path.EndsWith(".webm") || path.EndsWith(".ogg") || path.EndsWith(".m3u8"))
                return LoaiNguonCamera.HttpVideo;
            return LoaiNguonCamera.HttpSnapshot;
        }

        if (s.StartsWith('/') || Path.IsPathRooted(s) || s.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
            || s.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase) || s.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            return LoaiNguonCamera.TepNoiBo;

        return LoaiNguonCamera.KhongHopLe;
    }

    public static string TenLuongGateway(int cameraId) => $"cam_{cameraId}";

    /// <summary>Che tài khoản/mật khẩu trong URL (rtsp://admin:123456@192.168.1.10 → rtsp://***@192.168.1.10).</summary>
    public static string AnMatKhau(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return "";
        var s = url.Trim();
        if (!Uri.TryCreate(s, UriKind.Absolute, out var uri) || string.IsNullOrEmpty(uri.UserInfo)) return s;
        var b = new UriBuilder(uri) { UserName = "***", Password = "" };
        return b.Uri.GetComponents(UriComponents.AbsoluteUri, UriFormat.Unescaped).Replace(":@", "@");
    }
}
