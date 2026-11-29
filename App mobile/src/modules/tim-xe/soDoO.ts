// Chép từ nha_de_xe/frontend/src/modules/tim-xe/soDoO.ts, sửa ở web thì nhớ sửa ở đây.
import type { OTrenSoDo, TrangThaiOSoDo } from './models';

/** Đếm số ô theo trạng thái (ba thẻ số trên đầu màn). */
export function demTrangThai(o: readonly OTrenSoDo[]): Record<TrangThaiOSoDo, number> {
  const dem: Record<TrangThaiOSoDo, number> = { TRONG: 0, CO_XE: 0, DANG_DO: 0 };
  o.forEach((x) => { dem[x.trangThai]++; });
  return dem;
}

/** Gom ô thành các hàng theo `hang` (tăng dần), trong mỗi hàng xếp theo `cot`. */
export function chiaHang(o: readonly OTrenSoDo[]): OTrenSoDo[][] {
  const theoHang = new Map<number, OTrenSoDo[]>();
  o.forEach((x) => { const h = theoHang.get(x.hang) ?? []; h.push(x); theoHang.set(x.hang, h); });
  return [...theoHang.keys()].sort((a, b) => a - b).map((h) => theoHang.get(h)!.sort((a, b) => a.cot - b.cot));
}

/** Số cột của lưới = cột lớn nhất (hàng thiếu ô vẫn thẳng cột với hàng khác). */
export const soCot = (o: readonly OTrenSoDo[]) => o.reduce((m, x) => Math.max(m, x.cot), 0);

/** Ô của người đang xem: ưu tiên ô đang đỗ (đang giữ), sau đó ô đã đỗ. */
export function oCuaToi(o: readonly OTrenSoDo[]): OTrenSoDo | null {
  return o.find((x) => x.cuaToi && x.trangThai === 'DANG_DO') ?? o.find((x) => x.cuaToi) ?? null;
}

/** Làn xe nằm SAU hàng thứ 1, 3, 5… (mỗi làn có hai dãy ô hai bên), trừ hàng cuối. */
export const coLanSauHang = (chiSo: number, tongHang: number) => chiSo % 2 === 0 && chiSo < tongHang - 1;

/**
 * Chỉ app: ô người dùng được chạm để báo "tôi đỗ ở đây" (sửa khi hệ thống đoán sai ô).
 * Ô đang giữ cho xe KHÁC thì không chọn được (server cũng từ chối). Còn lại để server kiểm tra xe có ở khu này không.
 */
export const chonDuocO = (x: OTrenSoDo) => !(x.trangThai === 'DANG_DO' && !x.cuaToi);
