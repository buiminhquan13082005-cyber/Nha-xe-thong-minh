using NhaXe.Modules.ThongBao.Contracts;

namespace NhaXe.Modules.ThongBao.Application;

/// <summary>
/// Thông báo đẩy lên điện thoại khi app đóng / chạy nền (Expo Push → FCM / APNs).
/// XepHang chỉ bỏ tin vào hàng đợi trong RAM rồi trả về ngay: việc gọi mạng ra Expo chạy ở tiến trình nền,
/// nên cổng ra / cổng vào KHÔNG phải chờ Internet. Hàng đợi đầy hoặc API tắt thì tin vẫn nằm trong hộp thư.
/// </summary>
public interface IDayDienThoai
{
    void XepHang(IReadOnlyList<TinDay> ds);
}

/// <summary>Một tin gửi Expo Push API (tên trường đúng theo tài liệu Expo, xem DayExpoPush).</summary>
public record TinDayDienThoai(
    string To, string Title, string Body, IReadOnlyDictionary<string, object?> Data,
    string ChannelId, string Priority, int? Ttl, string Sound);

/// <summary>Soạn nội dung tin đẩy từ một thông báo đã lưu. Hàm thuần: không gọi mạng, dễ test.</summary>
public static class SoanTinDay
{
    /// <summary>Kênh Android có độ ưu tiên cao nhất (hiện đè, có tiếng): chỉ dùng cho việc cần trả lời ngay.</summary>
    public const string KenhGap = "xac-nhan-ra";
    public const string KenhThuong = "mac-dinh";

    /// <summary>Yêu cầu xác nhận ra chỉ sống 60 giây: tới muộn hơn thì vô nghĩa, Expo / FCM được phép bỏ.</summary>
    public const int TtlXacNhanRaGiay = 60;

    public static TinDayDienThoai Soan(TinDay t, string maDay)
    {
        var gap = t.HanhDong == HanhDongThongBao.XacNhanRa;
        // data: đúng các trường app dùng để mở màn đích (dichDen.ts), giống gói SignalR "thongBao"
        var data = new Dictionary<string, object?>
        {
            ["id"] = t.Id, ["loai"] = t.Loai, ["noiDung"] = t.NoiDung, ["hanhDong"] = t.HanhDong, ["thamChieuId"] = t.ThamChieuId,
        };
        return new TinDayDienThoai(maDay, TieuDe(t), t.NoiDung, data,
            gap ? KenhGap : KenhThuong, gap ? "high" : "default", gap ? TtlXacNhanRaGiay : null, "default");
    }

    public static string TieuDe(TinDay t) => t.HanhDong switch
    {
        HanhDongThongBao.XacNhanRa => "Xe của bạn đang ở cổng ra",
        HanhDongThongBao.TraPhi => "Cần trả phí quá hạn",
        HanhDongThongBao.DanDuong or HanhDongThongBao.DuongRa => "Chỉ đường trong bãi",
        HanhDongThongBao.MuaGoi => "Gói gửi xe",
        _ => "Nhà xe thông minh",
    };
}
