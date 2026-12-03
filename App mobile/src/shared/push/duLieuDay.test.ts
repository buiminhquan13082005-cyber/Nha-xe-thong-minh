import { duongDanCho } from '@/modules/thong-bao/dichDen';
import { docDuLieuDay } from './duLieuDay';

describe('docDuLieuDay', () => {
  it('đọc đúng tin xác nhận ra từ backend và mở được màn đích', () => {
    const tb = docDuLieuDay({ id: 15, loai: 'RA', noiDung: 'Xe 51G01440 đang ở cổng ra', hanhDong: 'XAC_NHAN_RA', thamChieuId: 77 });
    expect(tb).toEqual({ id: 15, loai: 'RA', noiDung: 'Xe 51G01440 đang ở cổng ra', hanhDong: 'XAC_NHAN_RA', thamChieuId: 77 });
    expect(duongDanCho(tb!)).toBe('/ra-vao?luot=77&xacNhan=1');
  });

  it('trường null / sai kiểu thì bỏ, không làm hỏng cả tin', () => {
    expect(docDuLieuDay({ id: '15', loai: 'VAO', noiDung: 'Xe đã vào', hanhDong: null, thamChieuId: -1 }))
      .toEqual({ id: null, loai: 'VAO', noiDung: 'Xe đã vào', hanhDong: null, thamChieuId: null });
  });

  it.each([null, undefined, 'chuỗi', 42, {}, { loai: '' , noiDung: 'x' }, { loai: 'VAO' }])('tin không phải của hệ thống → null (%p)', (d) => {
    expect(docDuLieuDay(d)).toBeNull();
  });
});
