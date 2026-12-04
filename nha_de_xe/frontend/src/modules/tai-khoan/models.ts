// Module TaiKhoan: phiên đăng nhập.
import type { VaiTro } from '@/shared/models';

export interface PhienDangNhap {
  token: string;
  id: number;
  hoTen: string;
  vaiTro: VaiTro;
}

/** Thông tin tài khoản đang đăng nhập (trang Tài khoản). */
export interface ThongTinCuaToi {
  id: number;
  hoTen: string;
  sdt: string;
  email: string | null;
  vaiTro: VaiTro;
  taoLuc: string;
}
