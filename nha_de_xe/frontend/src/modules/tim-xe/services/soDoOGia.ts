import type { OTrenSoDo, SoDoOKhu, TrangThaiOSoDo } from '../models';
import type { ISoDoOService } from './soDoOService';

const CHU_KY_MS = 40_000;
const GIU_MS = 5 * 60_000;

/**
 * Dữ liệu GIẢ để duyệt giao diện khi backend chưa có API ô. Chỉ bật khi chạy dev với VITE_DU_LIEU_GIA=1 (container.ts).
 * Mỗi khu 2 hàng × 10 ô. Cứ 40 giây lặp một lượt: 0–20s ô số 7 "Đang đỗ" (của bạn, nhấp nháy),
 * 20–35s ô 7 "Có xe", 35–40s ô 7 trống lại. Bấm "Tôi đã đỗ" thì ô 7 thành Có xe tới hết lượt.
 */
export class GiaSoDoOService implements ISoDoOService {
  private readonly batDau = Date.now();
  private daXacNhanLuot = -1;

  async laySoDoOKhu(khuId: number): Promise<SoDoOKhu> {
    const troi = Date.now() - this.batDau;
    const luot = Math.floor(troi / CHU_KY_MS);
    const t = troi % CHU_KY_MS;
    const chu = String.fromCharCode(64 + (((khuId - 1) % 17) + 1)); // khu 1 → A … giống mã sơ đồ A–Q
    const o: OTrenSoDo[] = [];
    for (let i = 1; i <= 20; i++) {
      const coXe = (i * 7 + khuId * 3) % 5 < 2; // khoảng 40% có xe, mỗi khu một kiểu
      let trangThai: TrangThaiOSoDo = coXe ? 'CO_XE' : 'TRONG';
      let cuaToi = false;
      let giuDenLuc: string | null = null;
      if (i === 7) {
        trangThai = 'TRONG';
        const daXacNhan = this.daXacNhanLuot === luot;
        if (t < 20_000 && !daXacNhan) {
          trangThai = 'DANG_DO'; cuaToi = true;
          giuDenLuc = new Date(Date.now() - t + GIU_MS).toISOString();
        } else if (t < 35_000 || daXacNhan) { trangThai = 'CO_XE'; cuaToi = true; }
      }
      o.push({ id: khuId * 100 + i, maO: `${chu}${String(i).padStart(2, '0')}`, hang: i <= 10 ? 1 : 2, cot: ((i - 1) % 10) + 1, trangThai, cuaToi, giuDenLuc });
    }
    return { bayGio: new Date().toISOString(), khuId, ten: `Khu ${chu}`, maSoDo: chu, o };
  }

  async xacNhanDaDoO(oId: number) {
    this.daXacNhanLuot = Math.floor((Date.now() - this.batDau) / CHU_KY_MS);
    return `Đã ghi nhận xe đỗ ở ô ${oId % 100} (dữ liệu giả).`;
  }
}
