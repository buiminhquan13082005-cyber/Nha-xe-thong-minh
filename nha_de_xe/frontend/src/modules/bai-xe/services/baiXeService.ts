import type { CameraLenh, CameraBai, CauHinhBai, ChoTrong, KetQuaNhanDienO, KetQuaQuetDongThoi, KhuLenh, KhuQuanLy, OCamera, OLenh, SoDoBai, TrangThaiCameraRuntime, TrangThaiO, VungOLenh } from '../models';
import type { IHttpClient } from '@/shared/api/httpClient';
import type { LoaiXeMa } from '@/shared/models';


export interface DuLieuCameraBaoVe { khu: Pick<KhuQuanLy, 'id' | 'ten' | 'sucChua' | 'dangDung'>[]; camera: CameraBai[] }
export interface XeBaoVe { luotGuiId: number; bienSo: string; loaiXe: LoaiXeMa; khuId: number | null; maO: string | null; tenChuXe: string }
export interface SoDoBaoVe { capNhatLuc: string; khu: { id: number; ten: string; soXe: number }[]; xeChuaDinhVi: XeBaoVe[]; xeTrongBai: XeBaoVe[] }

/** Mọi lời gọi API của module BaiXe. Trang chỉ biết interface này (DIP), không biết đường dẫn API. */
export interface IBaiXeService {
  laySoDoBai(): Promise<SoDoBai>;
  layCauHinh(): Promise<CauHinhBai>;
  layCauHinhBaoVe(): Promise<DuLieuCameraBaoVe>;
  laySoDoBaoVe(): Promise<SoDoBaoVe>;
  themKhu(l: KhuLenh): Promise<number>;
  suaKhu(id: number, l: KhuLenh): Promise<void>;
  xoaKhu(id: number): Promise<void>;
  themO(l: OLenh): Promise<number>;
  suaO(id: number, l: OLenh): Promise<void>;
  xoaO(id: number): Promise<void>;
  datTrangThaiO(id: number, trangThai: TrangThaiO): Promise<void>;
  themCamera(l: CameraLenh): Promise<number>;
  suaCamera(id: number, l: CameraLenh): Promise<void>;
  xoaCamera(id: number): Promise<void>;
  layTrangThaiCamera(): Promise<TrangThaiCameraRuntime[]>;
  kiemTraCamera(id: number): Promise<TrangThaiCameraRuntime>;
  quetAiTatCaCamera(): Promise<KetQuaQuetDongThoi>;
  layChoTrong(): Promise<ChoTrong>;
  /** Camera ô đỗ (AI PKLot): các ô của khu kèm vùng đã gán trên ảnh camera. */
  layVungO(khuId: number): Promise<OCamera[]>;
  /** apDung = false: chỉ xem AI thấy gì. true: cập nhật trạng thái các ô đã gán vùng. */
  nhanDienO(khuId: number, anh: Blob, apDung: boolean): Promise<KetQuaNhanDienO>;
  ganVungO(khuId: number, ds: VungOLenh[]): Promise<number>;
}

export class ApiBaiXeService implements IBaiXeService {
  constructor(private readonly http: IHttpClient) {}
  laySoDoBai() { return this.http.get<SoDoBai>('/api/admin/bai'); }
  layCauHinh() { return this.http.get<CauHinhBai>('/api/admin/bai/cau-hinh'); }
  layCauHinhBaoVe() { return this.http.get<DuLieuCameraBaoVe>('/api/bao-ve/bai/cau-hinh'); }
  laySoDoBaoVe() { return this.http.get<SoDoBaoVe>('/api/bao-ve/bai/so-do'); }
  async themKhu(l: KhuLenh) { return (await this.http.post<{ id: number }>('/api/admin/bai/khu', l)).id; }
  suaKhu(id: number, l: KhuLenh) { return this.http.put<void>(`/api/admin/bai/khu/${id}`, l); }
  xoaKhu(id: number) { return this.http.del<void>(`/api/admin/bai/khu/${id}`); }
  async themO(l: OLenh) { return (await this.http.post<{ id: number }>('/api/admin/bai/o', l)).id; }
  suaO(id: number, l: OLenh) { return this.http.put<void>(`/api/admin/bai/o/${id}`, l); }
  xoaO(id: number) { return this.http.del<void>(`/api/admin/bai/o/${id}`); }
  datTrangThaiO(id: number, trangThai: TrangThaiO) { return this.http.put<void>(`/api/admin/bai/o/${id}/trang-thai`, { trangThai }); }
  themCamera(l: CameraLenh) { return this.http.post<{ id: number }>('/api/admin/bai/camera', l).then((r) => r.id); }
  suaCamera(id: number, l: CameraLenh) { return this.http.put<void>(`/api/admin/bai/camera/${id}`, l); }
  xoaCamera(id: number) { return this.http.del<void>(`/api/admin/bai/camera/${id}`); }
  layTrangThaiCamera() { return this.http.get<TrangThaiCameraRuntime[]>('/api/camera-gateway/trang-thai'); }
  kiemTraCamera(id: number) { return this.http.post<TrangThaiCameraRuntime>(`/api/admin/bai/camera/${id}/kiem-tra`); }
  quetAiTatCaCamera() { return this.http.post<KetQuaQuetDongThoi>('/api/admin/bai/camera/quet-ai-ngay'); }
  layChoTrong() { return this.http.get<ChoTrong>('/api/bai/cho-trong'); }
  layVungO(khuId: number) { return this.http.get<OCamera[]>(`/api/admin/camera-o/khu/${khuId}`); }
  nhanDienO(khuId: number, anh: Blob, apDung: boolean) {
    const f = new FormData();
    f.append('anh', anh, anh instanceof File ? anh.name : 'camera.jpg');
    return this.http.postForm<KetQuaNhanDienO>(`/api/admin/camera-o/khu/${khuId}/nhan-dien?apDung=${apDung}`, f);
  }
  async ganVungO(khuId: number, danhSach: VungOLenh[]) {
    return (await this.http.put<{ soO: number }>(`/api/admin/camera-o/khu/${khuId}/vung`, { danhSach })).soO;
  }
}
