using NhaXe.Modules.NhomGiaDinh.Domain;

namespace NhaXe.Modules.NhomGiaDinh.Application;

public record TaoNhomLenh(string Ten);
public record XinThamGiaLenh(string MaMoi);
public record XuLyYeuCauLenh(bool DongY);
/// <param name="HoTen">Họ tên (mọi thành viên trong nhóm đều thấy).</param>
/// <param name="Sdt">Số điện thoại đã che giữa (098****321), CHỈ chủ nhóm thấy, để nhận ra người xin vào nhóm.</param>
public record ThanhVienDto(int TaiKhoanId, string VaiTro, DateTime ThamGiaLuc, string? HoTen = null, string? Sdt = null);
/// <param name="TenNhom">Tên nhóm (người xin thấy mình đã xin vào nhóm nào).</param>
/// <param name="ChuNhomId">Chủ nhóm của nhóm đó; <paramref name="TenChuNhom"/> là họ tên chủ nhóm.</param>
public record YeuCauDto(int Id, int NhomId, int TaiKhoanId, string TrangThai, DateTime TaoLuc, string? HoTen = null, string? Sdt = null,
    string? TenNhom = null, int? ChuNhomId = null, string? TenChuNhom = null);
public record NhomDto(int Id, string Ten, int ChuNhomId, string? MaMoi, DateTime? MaHetHanLuc,
    IReadOnlyList<ThanhVienDto> ThanhVien, IReadOnlyList<YeuCauDto> YeuCau)
{
    public static NhomDto Tu(Nhom n, int nguoiXem) => new(n.Id, n.Ten, n.ChuNhomId,
        n.ChuNhomId == nguoiXem ? n.MaMoi : null, n.ChuNhomId == nguoiXem ? n.MaHetHanLuc : null,
        n.ThanhVien.Select(x => new ThanhVienDto(x.TaiKhoanId, x.VaiTro, x.ThamGiaLuc)).ToArray(),
        n.ChuNhomId == nguoiXem ? n.YeuCau.Where(x => x.TrangThai == "CHO_DUYET")
            .Select(x => new YeuCauDto(x.Id, n.Id, x.TaiKhoanId, x.TrangThai, x.TaoLuc)).ToArray() : []);
}
public record TrangThaiNhomDto(NhomDto? Nhom, IReadOnlyList<YeuCauDto> YeuCauCuaToi);
