/**
 * hoTen: họ tên người xin / thành viên. sdt: số điện thoại đã che giữa (098****321), chỉ chủ nhóm nhận được.
 * tenNhom, tenChuNhom: có ở "Yêu cầu của tôi" để người xin biết mình đã xin vào nhóm nào.
 */
export interface YeuCau {
  id: number; nhomId: number; taiKhoanId: number; trangThai: 'CHO_DUYET' | 'DONG_Y' | 'TU_CHOI'; taoLuc: string;
  hoTen?: string | null; sdt?: string | null; tenNhom?: string | null; chuNhomId?: number | null; tenChuNhom?: string | null;
}
export interface ThanhVien { taiKhoanId: number; vaiTro: 'CHU' | 'THANH_VIEN'; thamGiaLuc: string; hoTen?: string | null; sdt?: string | null }
export interface Nhom {
  id: number; ten: string; chuNhomId: number; maMoi: string | null; maHetHanLuc: string | null;
  thanhVien: ThanhVien[];
  yeuCau: YeuCau[];
}
export interface TrangThaiNhom { nhom: Nhom | null; yeuCauCuaToi: YeuCau[] }
