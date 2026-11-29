import type { IHttpClient } from '@/shared/api/httpClient';
import type { SoDoOKhu } from '../models';

/** Sơ đồ từng ô của khu ô tô. Trang chỉ biết interface này (dữ liệu giả hay API thật chọn ở container.ts). */
export interface ISoDoOService {
  /** Lưới ô của một khu: Trống / Có xe / Đang đỗ. Admin và người dùng cùng gọi. */
  laySoDoOKhu(khuId: number): Promise<SoDoOKhu>;
  /** Chủ xe bấm "Tôi đã đỗ ở ô X": kết thúc giữ ô, ô chuyển sang Có xe. Trả lời nhắn hiển thị. */
  xacNhanDaDoO(oId: number): Promise<string>;
}

export class ApiSoDoOService implements ISoDoOService {
  constructor(private readonly http: IHttpClient) {}
  laySoDoOKhu(khuId: number) { return this.http.get<SoDoOKhu>(`/api/khu/${khuId}/o`); }
  async xacNhanDaDoO(oId: number) {
    return (await this.http.post<{ thongDiep: string }>('/api/tim-xe/da-do-o', { oId })).thongDiep;
  }
}
