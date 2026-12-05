namespace NhaXe.Modules.AiBienSo.Contracts;

/// <summary>Một ô đỗ mô hình PKLot tìm thấy trên ảnh camera. Toạ độ tỉ lệ 0..1 theo chiều rộng / cao ảnh.</summary>
public record KhungODo(double X, double Y, double Rong, double Cao, bool CoXe, double DoTinCay);

/// <summary>
/// Module AI ô trống (số 10 trong docs/kien-truc-module.md): ảnh camera giám sát → các ô trống / có xe.
/// Đặt chung project với AI biển số vì dùng chung ONNX Runtime và bộ giải mã ảnh. Không sở hữu bảng: BaiXe gọi vào,
/// tự ghép khung với ô (o_do.vung_tren_anh) rồi cập nhật trạng thái ô.
/// </summary>
public interface IPhanLoaiO
{
    Task<IReadOnlyList<KhungODo>> NhanDienAsync(byte[] anh, CancellationToken ct = default);
}
