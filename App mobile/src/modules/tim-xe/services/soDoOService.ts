// Chép từ nha_de_xe/frontend/src/modules/tim-xe/services/soDoOService.ts, sửa ở web thì nhớ sửa ở đây.
import type { IHttpClient } from '@/shared/api/httpClient';
import type { SoDoOKhu } from '../models';

/** Sơ đồ từng ô của khu ô tô. Màn hình chỉ biết interface này (cài đặt cụ thể chọn ở container.ts). */
export interface ISoDoOService {
  /** Lưới ô của một khu: Trống / Có xe / Đang đỗ. */
  laySoDoOKhu(khuId: number): Promise<SoDoOKhu>;
  /** Chủ xe bấm "Tôi đã đỗ ở ô X": kết thúc giữ ô (hoặc sửa ô hệ thống đoán sai), ô chuyển sang Có xe. Trả câu hiển thị. */
  xacNhanDaDoO(oId: number): Promise<string>;
}

export class ApiSoDoOService implements ISoDoOService {
  constructor(private readonly http: IHttpClient) {}
  laySoDoOKhu(khuId: number) { return this.http.get<SoDoOKhu>(`/api/khu/${khuId}/o`); }
  async xacNhanDaDoO(oId: number) {
    return (await this.http.post<{ thongDiep: string }>('/api/tim-xe/da-do-o', { oId })).thongDiep;
  }
}
