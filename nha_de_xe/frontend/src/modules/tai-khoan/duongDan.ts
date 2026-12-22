import type { VaiTro } from '@/shared/models';

/** Đường dẫn theo vai trò; bảo vệ chỉ có không gian chức năng riêng, không dùng khu quản trị. */
export function duongMacDinh(vaiTro: VaiTro) {
  if (vaiTro === 'ADMIN') return '/admin/cong';
  if (vaiTro === 'BAO_VE') return '/bao-ve';
  return '/tim-xe';
}

export function duongTaiKhoan(vaiTro: VaiTro) {
  if (vaiTro === 'ADMIN') return { taiKhoan: '/admin/tai-khoan-cua-toi', doiMatKhau: '/admin/doi-mat-khau' };
  if (vaiTro === 'BAO_VE') return { taiKhoan: '/bao-ve/tai-khoan', doiMatKhau: '/bao-ve/doi-mat-khau' };
  return { taiKhoan: '/tai-khoan', doiMatKhau: '/doi-mat-khau' };
}
