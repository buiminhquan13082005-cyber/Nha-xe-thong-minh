import { describe, expect, it } from 'vitest';
import { chuanHoaKhiGoSdt, hienThiSdt, loiSdt, nenBaoLoiSdt, sdtHopLe } from './sdt';

describe('số điện thoại', () => {
  it('chỉ giữ chữ số, tối đa 10 số', () => {
    expect(chuanHoaKhiGoSdt('0912 345 678')).toBe('0912345678');
    expect(chuanHoaKhiGoSdt('0912.345-678abc')).toBe('0912345678');
    expect(chuanHoaKhiGoSdt('091234567890')).toBe('0912345678');
    expect(chuanHoaKhiGoSdt('abc')).toBe('');
  });

  it('dán số dạng +84 / 84 thì đổi về 0', () => {
    expect(chuanHoaKhiGoSdt('+84 912 345 678')).toBe('0912345678');
    expect(chuanHoaKhiGoSdt('84912345678')).toBe('0912345678');
  });

  it('hợp lệ khi đủ 10 số và bắt đầu bằng 0', () => {
    expect(sdtHopLe('0912345678')).toBe(true);
    expect(sdtHopLe('091234567')).toBe(false);
    expect(sdtHopLe('1912345678')).toBe(false);
    expect(loiSdt('091234')).toBe('Số điện thoại sai định dạng');
    expect(loiSdt('0912345678')).toBeNull();
  });

  it('báo lỗi khi rời ô chưa đủ số, khi số đầu sai, không báo lúc đang gõ dở', () => {
    expect(nenBaoLoiSdt('', true)).toBe(false);
    expect(nenBaoLoiSdt('0912', false)).toBe(false);
    expect(nenBaoLoiSdt('0912', true)).toBe(true);
    expect(nenBaoLoiSdt('9', false)).toBe(true);
    expect(nenBaoLoiSdt('0912345678', true)).toBe(false);
  });

  it('hienThiSdt tách nhóm 4-3-3, chuỗi khác 10 số giữ nguyên', () => {
    expect(hienThiSdt('0987654321')).toBe('0987 654 321');
    expect(hienThiSdt('12345')).toBe('12345');
  });
});
