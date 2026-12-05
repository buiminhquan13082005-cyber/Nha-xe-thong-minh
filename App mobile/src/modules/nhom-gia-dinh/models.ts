// Chép từ nha_de_xe/frontend/src/modules/nhom-gia-dinh/models.ts, sửa ở web thì nhớ sửa ở đây.
/** hoTen: họ tên người xin / thành viên. sdt: số điện thoại đã che giữa (098****321), chỉ chủ nhóm nhận được. */
export interface YeuCau { id: number; nhomId: number; taiKhoanId: number; trangThai: string; taoLuc: string; hoTen?: string | null; sdt?: string | null }
export interface Nhom {
  id: number; ten: string; chuNhomId: number; maMoi: string | null; maHetHanLuc: string | null;
  thanhVien: { taiKhoanId: number; vaiTro: string; thamGiaLuc: string; hoTen?: string | null; sdt?: string | null }[];
  yeuCau: YeuCau[];
}
export interface TrangThaiNhom { nhom: Nhom | null; yeuCauCuaToi: YeuCau[] }
