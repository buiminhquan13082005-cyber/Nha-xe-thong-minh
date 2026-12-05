import type { VungO } from '../models';

interface OSapXep { oId: number; maO: string; hang: number | null; cot: number | null }

/**
 * Gợi ý gán khung cho ô theo vị trí: khung xếp thành hàng (tâm lệch nhau dưới nửa chiều cao khung là cùng hàng),
 * trên xuống dưới, mỗi hàng trái sang phải; ô xếp theo hàng, cột trên sơ đồ rồi theo mã ô. Ghép lần lượt.
 * Chỉ là gợi ý để đỡ bấm từng khung: Admin xem lại trên ảnh rồi mới lưu.
 */
export function ganTheoViTri<K extends VungO>(khung: K[], o: OSapXep[]): { oId: number; khung: K }[] {
  if (!khung.length || !o.length) return [];
  const conLai = [...khung].sort((a, b) => a.y + a.cao / 2 - (b.y + b.cao / 2));
  const hang: K[][] = [];
  for (const k of conLai) {
    const cuoi = hang[hang.length - 1];
    const tam = k.y + k.cao / 2;
    if (cuoi) {
      const tamHang = cuoi.reduce((t, x) => t + x.y + x.cao / 2, 0) / cuoi.length;
      const caoTb = cuoi.reduce((t, x) => t + x.cao, 0) / cuoi.length;
      if (Math.abs(tam - tamHang) < caoTb / 2) { cuoi.push(k); continue; }
    }
    hang.push([k]);
  }
  const khungThuTu = hang.flatMap((h) => h.sort((a, b) => a.x - b.x));
  const VO_CUNG = Number.MAX_SAFE_INTEGER;
  const oThuTu = [...o].sort((a, b) =>
    (a.hang ?? VO_CUNG) - (b.hang ?? VO_CUNG) || (a.cot ?? VO_CUNG) - (b.cot ?? VO_CUNG) || a.maO.localeCompare(b.maO, 'vi', { numeric: true }));
  return oThuTu.slice(0, khungThuTu.length).map((x, i) => ({ oId: x.oId, khung: khungThuTu[i] }));
}
