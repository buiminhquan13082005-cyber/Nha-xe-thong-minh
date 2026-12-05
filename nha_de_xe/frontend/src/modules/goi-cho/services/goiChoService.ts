import type { BangGia, DonThanhToan, KetQuaMuaGoi } from '../models';
import type { IHttpClient } from '@/shared/api/httpClient';

export interface IGoiChoService {
  layBangGia(): Promise<BangGia>;
  /** giaKhachThay: giá đang hiện trên màn hình. Admin vừa đổi giá thì server trả 409 GIA_DA_DOI, không trừ tiền. */
  muaGoi(xeId: number, goiChoId: number, giaKhachThay: number): Promise<KetQuaMuaGoi>;
  // Thanh toán qua cổng (QR): tạo đơn chờ → "quét" (giả lập) → cổng gọi callback ký HMAC → gói được kích hoạt
  taoDonMuaGoi(xeId: number, goiChoId: number, giaKhachThay: number): Promise<DonThanhToan>;
  taoDonPhiQuaHan(xeId: number): Promise<DonThanhToan>;
  xemDon(maDon: string): Promise<DonThanhToan>;
  /** Giả lập khách quét QR và trả tiền: trả về đơn sau khi cổng đã gọi callback. */
  giaLapQuet(maDon: string): Promise<DonThanhToan>;
  huyDon(maDon: string): Promise<DonThanhToan>;
}

export class ApiGoiChoService implements IGoiChoService {
  constructor(private readonly http: IHttpClient) {}
  layBangGia() { return this.http.get<BangGia>('/api/goi-cho'); }
  muaGoi(xeId: number, goiChoId: number, giaKhachThay: number) {
    return this.http.post<KetQuaMuaGoi>('/api/dang-ky-cho', { xeId, goiChoId, giaKhachThay });
  }
  taoDonMuaGoi(xeId: number, goiChoId: number, giaKhachThay: number) {
    return this.http.post<DonThanhToan>('/api/thanh-toan/mua-goi', { xeId, goiChoId, giaKhachThay });
  }
  taoDonPhiQuaHan(xeId: number) { return this.http.post<DonThanhToan>(`/api/thanh-toan/phi-qua-han/${xeId}`); }
  xemDon(maDon: string) { return this.http.get<DonThanhToan>(`/api/thanh-toan/don/${encodeURIComponent(maDon)}`); }
  giaLapQuet(maDon: string) { return this.http.post<DonThanhToan>(`/api/thanh-toan/don/${encodeURIComponent(maDon)}/gia-lap-quet`); }
  huyDon(maDon: string) { return this.http.post<DonThanhToan>(`/api/thanh-toan/don/${encodeURIComponent(maDon)}/huy`); }
}
