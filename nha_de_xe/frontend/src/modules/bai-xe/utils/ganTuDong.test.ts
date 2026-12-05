import { describe, expect, it } from 'vitest';
import { ganTheoViTri } from './ganTuDong';

const k = (x: number, y: number) => ({ x, y, rong: 0.08, cao: 0.1 });

describe('ganTheoViTri', () => {
  it('xếp khung theo hàng rồi trái sang phải, ô theo hàng / cột', () => {
    // hàng trên hơi lệch dọc (0.10 và 0.12) vẫn là một hàng
    const khung = [k(0.5, 0.40), k(0.3, 0.12), k(0.1, 0.10), k(0.1, 0.41)];
    const o = [
      { oId: 4, maO: 'B02', hang: 2, cot: 2 }, { oId: 1, maO: 'A01', hang: 1, cot: 1 },
      { oId: 3, maO: 'B01', hang: 2, cot: 1 }, { oId: 2, maO: 'A02', hang: 1, cot: 2 },
    ];
    const kq = ganTheoViTri(khung, o).map((g) => [g.oId, g.khung.x, g.khung.y]);
    expect(kq).toEqual([[1, 0.1, 0.10], [2, 0.3, 0.12], [3, 0.1, 0.41], [4, 0.5, 0.40]]);
  });

  it('ô chưa có vị trí xếp sau theo mã ô (A2 trước A10), thiếu khung thì gán đến hết khung', () => {
    const o = [{ oId: 9, maO: 'A10', hang: null, cot: null }, { oId: 8, maO: 'A2', hang: null, cot: null }];
    expect(ganTheoViTri([k(0.1, 0.1)], o).map((g) => g.oId)).toEqual([8]);
    expect(ganTheoViTri([], o)).toEqual([]);
  });
});
