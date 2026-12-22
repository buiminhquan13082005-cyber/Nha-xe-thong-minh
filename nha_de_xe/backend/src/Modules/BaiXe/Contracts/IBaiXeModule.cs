namespace NhaXe.Modules.BaiXe.Contracts;

/// <summary>
/// Cổng giao tiếp CÔNG KHAI của module Bãi xe (số 7). Module AI ô trống (số 10) sẽ gọi interface này để báo
/// ô nào trống / có xe, KHÔNG ghi thẳng bảng trang_thai_o. Hôm nay chưa có AI nên Admin đặt tay trên trang Quản lý bãi.
/// </summary>
public interface IBaiXeModule
{
    /// <summary>Cập nhật trạng thái một ô (nguồn AI). trangThai: TRONG, CO_XE. Ô không tồn tại thì báo lỗi KHONG_TIM_THAY_O.
    /// Trạng thái đổi thì phát sự kiện <see cref="TrangThaiODaDoi"/> (TimXe nghe để kết thúc giữ ô).</summary>
    Task CapNhatTrangThaiOAsync(int oId, string trangThai, CancellationToken ct = default);

    /// <summary>Các ô của một khu kèm hàng / cột trên sơ đồ và trạng thái đang lưu (TRONG / CO_XE). Khu không có ô: danh sách rỗng.</summary>
    Task<IReadOnlyList<OThongTin>> LayOCuaKhuAsync(int khuId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<OThongTin>>(Array.Empty<OThongTin>());

    /// <summary>Một ô. null: không có ô này.</summary>
    Task<OThongTin?> LayOAsync(int oId, CancellationToken ct = default) => Task.FromResult<OThongTin?>(null);

    /// <summary>Người dùng xác nhận "Tôi đã đỗ ở ô X": ô thành CO_XE với nguồn USER (camera PKLot báo sau sẽ ghi đè).</summary>
    Task NguoiDungBaoDaDoAsync(int oId, CancellationToken ct = default) => Task.CompletedTask;

    /// <summary>Mọi khu, kèm sức chứa và khoảng cách đường đi từ cổng vào (Dijkstra; null khi chưa nối lối đi).</summary>
    Task<IReadOnlyList<KhuThongTin>> LayKhuAsync(CancellationToken ct = default);

    /// <summary>Một camera (TimXe hỏi camera lối vào khu thuộc khu nào). null: không có camera này.</summary>
    Task<CameraThongTin?> LayCameraAsync(int cameraId, CancellationToken ct = default);

    /// <summary>Toàn bộ camera đã cấu hình (kèm nguồn ảnh và trạng thái kết nối) cho Camera Gateway và AI Worker.</summary>
    Task<IReadOnlyList<CameraThongTin>> LayTatCaCameraAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<CameraThongTin>>(Array.Empty<CameraThongTin>());

    /// <summary>Đồng bộ trạng thái kết nối/lỗi của camera vào CSDL. Trả về trạng thái sau cập nhật và cờ chuyển trạng thái.</summary>
    Task<KetQuaCapNhatTrangThaiCamera?> CapNhatTrangThaiKetNoiCameraAsync(
        int cameraId, bool thanhCong, string? loi, int nguongMatKetNoi = 3, CancellationToken ct = default) =>
        Task.FromResult<KetQuaCapNhatTrangThaiCamera?>(null);

    /// <summary>Đường ngắn nhất từ cổng vào tới đầu khu (UC-U18). null: khu chưa có nút lối đi hoặc không đi tới được.</summary>
    Task<DuongDiDto?> TimDuongAsync(int khuId, CancellationToken ct = default);

    /// <summary>
    /// Đường ngắn nhất từ đầu khu ra Cổng ra Y (xe vừa ra khỏi khu). KhuId của kết quả là khu xuất phát.
    /// null: khu chưa có nút lối đi, sơ đồ chưa có cổng ra, hoặc không đi tới được.
    /// </summary>
    Task<DuongDiDto?> TimDuongRaAsync(int khuId, CancellationToken ct = default) => Task.FromResult<DuongDiDto?>(null);
}

/// <param name="MaSoDo">Mã chấm trên ảnh sơ đồ (R, S, HAM). null: khu không có chấm.</param>
/// <param name="DangDung">false: khu tạm tắt, không chọn khi chỉ dẫn và không hiện cho người dùng.</param>
public record KhuThongTin(int Id, string Ten, int LoaiXeId, int SucChua, double? KhoangCachTuCong, string? MaSoDo = null, bool DangDung = true);
public record CameraThongTin(
    int Id, int KhuId, string Ten, string VaiTro, bool DangBat,
    string NguonAnh = "",
    string TrangThaiKetNoi = TrangThaiKetNoiCameraCongKhai.ChuaKiemTra,
    string? LoiKetNoi = null,
    DateTime? KetNoiCuoiLuc = null,
    DateTime? KiemTraCuoiLuc = null,
    int SoLoiLienTiep = 0);

public record KetQuaCapNhatTrangThaiCamera(
    CameraThongTin Camera,
    bool TrangThaiThayDoi,
    bool VuaMatKetNoi,
    bool VuaKhoiPhuc);

public static class TrangThaiKetNoiCameraCongKhai
{
    public const string ChuaKiemTra = "CHUA_KIEM_TRA";
    public const string TrucTuyen = "TRUC_TUYEN";
    public const string LoiKetNoi = "LOI_KET_NOI";
    public const string MatKetNoi = "MAT_KET_NOI";
    public const string TamTat = "TAM_TAT";
}
public record DiemDuong(int NutId, string Ten, double X, double Y);
public record DuongDiDto(int KhuId, double TongMet, IReadOnlyList<DiemDuong> Diem);
/// <param name="Hang">Hàng trên sơ đồ từng ô; null: Admin chưa đặt vị trí.</param>
/// <param name="TrangThai">TRONG hoặc CO_XE (ô chưa ai báo: TRONG).</param>
public record OThongTin(int Id, int KhuId, string MaO, int? Hang, int? Cot, string TrangThai);

/// <summary>Trạng thái một ô vừa đổi (Admin đặt tay, AI ô trống hoặc người dùng báo). Nguon: ADMIN, AI, USER.</summary>
public record TrangThaiODaDoi(int OId, int KhuId, string TrangThai, string Nguon, DateTime Luc) : NhaXe.SharedKernel.ISuKien;

/// <summary>Các trạng thái ô (khớp CHECK CK_tto_trang_thai trong nha-xe.sql).</summary>
public static class VaiTroCameraCongKhai
{
    /// <summary>Camera khu soi hướng xe đi vào khu.</summary>
    public const string KhuVao = "KHU_VAO";
    /// <summary>Camera khu soi hướng xe đi ra khỏi khu.</summary>
    public const string KhuRa = "KHU_RA";
    /// <summary>Kiểu cũ: một camera ở lối vào khu dùng chung hai hướng.</summary>
    public const string LoiVaoKhu = "LOI_VAO_KHU";
    public const string GiamSat = "GIAM_SAT";
}

public static class TrangThaiOCongKhai
{
    public const string Trong = "TRONG";
    public const string CoXe = "CO_XE";
}

public static class NguonTrangThaiCongKhai
{
    public const string Admin = "ADMIN";
    public const string Ai = "AI";
    public const string NguoiDung = "USER";
}
