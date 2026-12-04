/** Đường dẫn trang Tài khoản / Đổi mật khẩu theo vai trò (Admin có khu /admin riêng). */
export function duongTaiKhoan(laAdmin: boolean) {
  return {
    taiKhoan: laAdmin ? '/admin/tai-khoan-cua-toi' : '/tai-khoan',
    doiMatKhau: laAdmin ? '/admin/doi-mat-khau' : '/doi-mat-khau',
  };
}
