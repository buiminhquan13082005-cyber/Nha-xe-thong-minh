// Module TaiKhoan: phiên đăng nhập.
import type { VaiTro } from '@/shared/models';

export interface PhienDangNhap {
  token: string;
  id: number;
  hoTen: string;
  vaiTro: VaiTro;
  /** Đăng nhập bằng mật khẩu tạm Admin cấp: phải đặt mật khẩu mới trước khi dùng tiếp (API cũng chặn). */
  phaiDoiMatKhau?: boolean;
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
