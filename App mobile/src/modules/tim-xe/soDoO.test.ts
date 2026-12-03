// Chép từ nha_de_xe/frontend/src/modules/tim-xe/soDoO.test.ts (vitest → jest), thêm phần chọn ô của app.
import type { OTrenSoDo } from './models';
import { chiaHang, chonDuocO, coLanSauHang, demTrangThai, oCuaToi, soCot } from './soDoO';

const o = (id: number, hang: number, cot: number, trangThai: OTrenSoDo['trangThai'] = 'TRONG', cuaToi = false): OTrenSoDo =>
  ({ id, maO: `G${id}`, hang, cot, trangThai, cuaToi, giuDenLuc: null });

describe('sơ đồ ô khu ô tô', () => {
  it('đếm đúng 3 trạng thái, không có Không rõ', () => {
    const d = demTrangThai([o(1, 1, 1), o(2, 1, 2, 'CO_XE'), o(3, 1, 3, 'DANG_DO'), o(4, 1, 4, 'CO_XE')]);
    expect(d).toEqual({ TRONG: 1, CO_XE: 2, DANG_DO: 1 });
  });

  it('chia hàng theo hang rồi xếp theo cot', () => {
    const h = chiaHang([o(3, 2, 2), o(1, 1, 2), o(2, 2, 1), o(4, 1, 1)]);
    expect(h.map((r) => r.map((x) => x.id))).toEqual([[4, 1], [2, 3]]);
    expect(soCot([o(1, 1, 3), o(2, 2, 10)])).toBe(10);
  });

  it('ô của tôi ưu tiên ô đang đỗ', () => {
    expect(oCuaToi([o(1, 1, 1, 'CO_XE', true), o(2, 1, 2, 'DANG_DO', true)])?.id).toBe(2);
    expect(oCuaToi([o(1, 1, 1, 'CO_XE', true)])?.id).toBe(1);
    expect(oCuaToi([o(1, 1, 1, 'DANG_DO')])).toBeNull();
  });

  it('làn xe chỉ nằm giữa từng cặp hàng', () => {
    expect([0, 1, 2, 3].map((i) => coLanSauHang(i, 4))).toEqual([true, false, true, false]);
    expect(coLanSauHang(0, 1)).toBe(false);
  });

  it('không chọn được ô đang giữ cho xe khác', () => {
    expect(chonDuocO(o(1, 1, 1, 'DANG_DO'))).toBe(false);
    expect(chonDuocO(o(1, 1, 1, 'DANG_DO', true))).toBe(true);
    expect(chonDuocO(o(1, 1, 1, 'TRONG'))).toBe(true);
    expect(chonDuocO(o(1, 1, 1, 'CO_XE'))).toBe(true);
  });
});
