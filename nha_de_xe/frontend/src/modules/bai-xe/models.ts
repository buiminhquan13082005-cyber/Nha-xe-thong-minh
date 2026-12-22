// Module BaiXe: sơ đồ bãi cho Admin, khớp DTO của NhaXe.Modules.BaiXe.
import type { LoaiXeMa } from '@/shared/models';

export type TinhTrangGoi = 'CON_HAN' | 'SAP_HET' | 'QUA_HAN' | 'KHONG_CO_GOI';

/** Sức chứa (lấy từ module GoiCho) ghép với số liệu của bãi. */
export interface SucChuaBai {
  loaiXeId: number;
  loaiXe: LoaiXeMa;
  sucChua: number;
  soXeGiuSuat: number;
  soXeQuaHanTrongBai: number;
  soChoConBan: number;
  soXeTrongBai: number;
  soODo: number;
  dangChiem: number;
  hetCho: boolean;
}

export interface XeTrongBai {
  luotGuiId: number;
  xeId: number;
  bienSo: string;
  loaiXeId: number;
  loaiXe: LoaiXeMa;
  chuXeId: number;
  tenChuXe: string;
  thoiGianVao: string;
  khuId: number | null;
  khu: string | null;
  oId: number | null;
  maO: string | null;
  viTriLuc: string | null;
  hetHanLuc: string | null;
  soNgayNo: number;
  soTienNo: number;
  tinhTrangGoi: TinhTrangGoi;
}

/** Trạng thái ô do Admin đặt tay, AI ô trống hoặc người dùng báo. Chỉ hai trạng thái (bỏ "Không rõ" từ V018); ô chưa ai báo là Trống. */
export type TrangThaiO = 'TRONG' | 'CO_XE';

export interface ODo {
  id: number;
  maO: string;
  xe: XeTrongBai | null;
  trangThai: TrangThaiO;
}

export interface Khu {
  id: number;
  ten: string;
  loaiXeId: number;
  loaiXe: LoaiXeMa;
  soO: number;
  soOTrong: number;
  soXe: number;
  o: ODo[];
  xeChuaRoO: XeTrongBai[];
}

export interface SoDoBai {
  capNhatLuc: string;
  sucChua: SucChuaBai[];
  khu: Khu[];
  xeChuaDinhVi: XeTrongBai[];
  xeTrongBai: XeTrongBai[];
}

// ---------- Quản lý bãi (Admin) ----------

export interface LoaiXe { id: number; ten: LoaiXeMa }
/** sucChua: số xe tối đa của khu (khu xe máy dùng để tính mức chỗ và chọn khu). */
/** maSoDo: mã chấm trên ảnh sơ đồ (R, S, HAM). dangDung = false: khu tạm tắt (không chỉ dẫn xe vào, người dùng không thấy). */
export interface KhuQuanLy { id: number; ten: string; loaiXeId: number; soO: number; soCamera: number; sucChua: number; maSoDo: string | null; dangDung: boolean }
export interface OQuanLy {
  id: number; khuId: number; maO: string; maQr: string; cameraId: number | null;
  trangThai: TrangThaiO; nguon: 'ADMIN' | 'AI' | 'USER' | null; capNhatLuc: string | null;
  /** Vị trí trên sơ đồ từng ô (hàng 1 ở trên, cột 1 sát lối vào). null: chưa đặt. */
  hang: number | null; cot: number | null;
}
/**
 * KHU_VAO: camera khu soi hướng xe đi vào (ghi xe vào khu, số xe +1). KHU_RA: soi hướng xe đi ra (số xe −1).
 * LOI_VAO_KHU: kiểu cũ, một camera dùng chung hai hướng. GIAM_SAT: camera khác.
 */
export type VaiTroCamera = 'KHU_VAO' | 'KHU_RA' | 'LOI_VAO_KHU' | 'GIAM_SAT';
export type TrangThaiKetNoiCamera = 'CHUA_KIEM_TRA' | 'TRUC_TUYEN' | 'LOI_KET_NOI' | 'MAT_KET_NOI' | 'TAM_TAT';
export interface CameraBai {
  id: number; khuId: number; ten: string; nguonAnh: string; dangBat: boolean; vaiTro: VaiTroCamera;
  trangThaiKetNoi?: TrangThaiKetNoiCamera;
  loiKetNoi?: string | null;
  ketNoiCuoiLuc?: string | null;
  kiemTraCuoiLuc?: string | null;
  soLoiLienTiep?: number;
}
export interface TrangThaiCameraRuntime {
  cameraId: number;
  khuId: number;
  ten: string;
  vaiTro: VaiTroCamera;
  dangBat: boolean;
  trangThaiKetNoi: TrangThaiKetNoiCamera;
  loiKetNoi: string | null;
  ketNoiCuoiLuc: string | null;
  kiemTraCuoiLuc: string | null;
  soLoiLienTiep: number;
  aiKetQuaCuoi?: string | null;
  aiLuc?: string | null;
  aiMs?: number | null;
}
export interface KetQuaQuetDongThoi {
  tongCameraBat: number;
  soCameraDaQuet: number;
  soTrucTuyen: number;
  soLoiHoacMatKetNoi: number;
  chiTiet: TrangThaiCameraRuntime[];
}
export const TEN_TRANG_THAI_KET_NOI: Record<TrangThaiKetNoiCamera, string> = {
  CHUA_KIEM_TRA: 'Chưa kiểm tra',
  TRUC_TUYEN: 'Trực tuyến',
  LOI_KET_NOI: 'Lỗi kết nối',
  MAT_KET_NOI: 'Mất kết nối',
  TAM_TAT: 'Tạm tắt',
};
export interface CauHinhBai { loaiXe: LoaiXe[]; khu: KhuQuanLy[]; o: OQuanLy[]; camera: CameraBai[] }

export interface KhuLenh { ten: string; loaiXeId: number; sucChua?: number | null; dangDung?: boolean | null }
export interface OLenh { khuId: number; maO: string; cameraId: number | null; hang: number | null; cot: number | null }
export interface CameraLenh { khuId: number; ten: string; nguonAnh: string; dangBat: boolean; vaiTro?: VaiTroCamera }

// ---------- Chỗ trống (khách) ----------

export interface OChoTrong { id: number; maO: string; trangThai: TrangThaiO }
export interface KhuChoTrong { id: number; ten: string; loaiXeId: number; soO: number; soTrong: number; soCoXe: number; o: OChoTrong[] }
export interface ChoTrong { capNhatLuc: string; khu: KhuChoTrong[] }

export const TEN_TRANG_THAI_O: Record<TrangThaiO, string> = { TRONG: 'Trống', CO_XE: 'Có xe' };

export const TEN_VAI_TRO_CAMERA: Record<VaiTroCamera, string> = {
  KHU_VAO: 'Camera khu · hướng vào', KHU_RA: 'Camera khu · hướng ra', LOI_VAO_KHU: 'Lối vào khu (2 hướng, cũ)', GIAM_SAT: 'Giám sát',
};

// ---------- Camera ô đỗ + AI PKLot (Admin) ----------

/** Hình chữ nhật trên ảnh camera, tỉ lệ 0..1 theo chiều rộng / cao ảnh. */
export interface VungO { x: number; y: number; rong: number; cao: number }
/** Một ô AI khoanh trên ảnh. oId / maO: ô đã gán vùng trùng với khung này (null: chưa thuộc ô nào). */
export interface KhungODo extends VungO { chiSo: number; coXe: boolean; doTinCay: number; oId: number | null; maO: string | null }
/** trangThaiAi: AI thấy gì ở ô này (null: ô chưa gán vùng hoặc không khớp khung nào). daCapNhat: lần này đã đổi trạng thái ô. */
export interface OCamera {
  oId: number; maO: string; hang: number | null; cot: number | null; vung: VungO | null;
  trangThai: TrangThaiO; trangThaiAi: TrangThaiO | null; doTinCay: number | null; daCapNhat: boolean;
}
export interface KetQuaNhanDienO {
  khuId: number; tenKhu: string; soKhungTrong: number; soKhungCoXe: number; soOCoVung: number; soODaCapNhat: number;
  khung: KhungODo[]; o: OCamera[];
}
/** Gán vùng cho ô (x..cao đủ) hoặc bỏ vùng (x = null). */
export interface VungOLenh { oId: number; x: number | null; y: number | null; rong: number | null; cao: number | null }
