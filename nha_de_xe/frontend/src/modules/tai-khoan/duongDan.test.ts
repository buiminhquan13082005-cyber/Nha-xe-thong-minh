import { describe, expect, it } from 'vitest';
import { duongMacDinh, duongTaiKhoan } from './duongDan';

describe('điều hướng theo vai trò', () => {
  it('đưa Admin đến khu quản trị', () => {
    expect(duongMacDinh('ADMIN')).toBe('/admin/cong');
    expect(duongTaiKhoan('ADMIN')).toEqual({ taiKhoan: '/admin/tai-khoan-cua-toi', doiMatKhau: '/admin/doi-mat-khau' });
  });

  it('đưa nhân viên bảo vệ đến màn hình giám sát riêng', () => {
    expect(duongMacDinh('BAO_VE')).toBe('/bao-ve');
    expect(duongTaiKhoan('BAO_VE')).toEqual({ taiKhoan: '/bao-ve/tai-khoan', doiMatKhau: '/bao-ve/doi-mat-khau' });
  });

  it('giữ người dùng thường ở khu chức năng khách', () => {
    expect(duongMacDinh('USER')).toBe('/tim-xe');
    expect(duongTaiKhoan('USER')).toEqual({ taiKhoan: '/tai-khoan', doiMatKhau: '/doi-mat-khau' });
  });
});
