import type { IHttpClient } from '@/shared/api/httpClient';

export interface TaiKhoanAdmin {
  id: number; hoTen: string; sdt: string; email: string | null; vaiTro: 'ADMIN' | 'USER' | 'BAO_VE';
  trangThai: 'HOAT_DONG' | 'KHOA' | string; dangNhapLuc: string | null; dangTamKhoaDangNhap: boolean; taoLuc: string;
}

/** Admin xem / khoá / mở khoá tài khoản (module TaiKhoan). */
export interface IAdminTaiKhoanService {
  layDanhSach(tuKhoa?: string, trangThai?: string): Promise<TaiKhoanAdmin[]>;
  khoa(id: number): Promise<void>;
  moKhoa(id: number): Promise<void>;
  sua(id: number, duLieu: { hoTen: string; sdt: string; email: string }): Promise<void>;
  /** Cấp mật khẩu tạm (khách không nhận được email khôi phục). Mật khẩu chỉ trả về một lần. */
  capMatKhauTam(id: number): Promise<{ matKhauTam: string }>;
  taoBaoVe(duLieu: { hoTen: string; sdt: string; email: string }): Promise<{ id: number; hoTen: string; sdt: string; email: string; vaiTro: 'BAO_VE'; matKhauTam: string; phaiDoiMatKhau: boolean }>;
}

export class ApiAdminTaiKhoanService implements IAdminTaiKhoanService {
  constructor(private readonly http: IHttpClient) {}
  layDanhSach(tuKhoa?: string, trangThai?: string) {
    const q = new URLSearchParams();
    if (tuKhoa?.trim()) q.set('tuKhoa', tuKhoa.trim());
    if (trangThai) q.set('trangThai', trangThai);
    const s = q.toString();
    return this.http.get<TaiKhoanAdmin[]>(`/api/admin/tai-khoan${s ? `?${s}` : ''}`);
  }
  khoa(id: number) { return this.http.put<void>(`/api/admin/tai-khoan/${id}/khoa`); }
  moKhoa(id: number) { return this.http.put<void>(`/api/admin/tai-khoan/${id}/mo-khoa`); }
  sua(id: number, duLieu: { hoTen: string; sdt: string; email: string }) { return this.http.put<void>(`/api/admin/tai-khoan/${id}`, duLieu); }
  capMatKhauTam(id: number) { return this.http.post<{ matKhauTam: string }>(`/api/admin/tai-khoan/${id}/mat-khau-tam`); }
  taoBaoVe(duLieu: { hoTen: string; sdt: string; email: string }) { return this.http.post<{ id: number; hoTen: string; sdt: string; email: string; vaiTro: 'BAO_VE'; matKhauTam: string; phaiDoiMatKhau: boolean }>('/api/admin/tai-khoan/bao-ve', duLieu); }
}
