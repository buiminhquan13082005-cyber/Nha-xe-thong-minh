import { describe, expect, it } from 'vitest';
import { conLaiMmSs } from './ManHinhThanhToan';

describe('đếm ngược đơn thanh toán', () => {
  const het = '2026-12-04T19:10:00';
  const luc = (s: string) => new Date(s).getTime();
  it('hiện phút:giây còn lại', () => {
    expect(conLaiMmSs(het, luc('2026-12-04T19:00:00'))).toBe('10:00');
    expect(conLaiMmSs(het, luc('2026-12-04T19:08:55'))).toBe('01:05');
  });
  it('quá giờ thì 00:00', () => {
    expect(conLaiMmSs(het, luc('2026-12-04T19:11:00'))).toBe('00:00');
  });
});
