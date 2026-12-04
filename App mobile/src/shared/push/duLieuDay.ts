// Đọc phần "data" của thông báo đẩy (backend: SoanTinDay.Soan). Hàm thuần, không đụng tới expo-notifications, để test bằng jest.
import type { ThongBaoDich } from '@/modules/thong-bao/dichDen';

export type TinDayDaDoc = ThongBaoDich & { id: number | null };

const laSo = (v: unknown): v is number => typeof v === 'number' && Number.isInteger(v) && v > 0;
const laChuoi = (v: unknown): v is string => typeof v === 'string' && v.length > 0;

/**
 * data đến từ ngoài app (qua Expo / FCM / APNs): không tin kiểu, kiểm từng trường.
 * Thiếu loai / noiDung thì null (không phải tin của hệ thống này, ví dụ tin thử gửi tay từ công cụ của Expo).
 */
export function docDuLieuDay(data: unknown): TinDayDaDoc | null {
  if (!data || typeof data !== 'object') return null;
  const d = data as Record<string, unknown>;
  if (!laChuoi(d.loai) || typeof d.noiDung !== 'string') return null;
  return {
    id: laSo(d.id) ? d.id : null,
    loai: d.loai,
    noiDung: d.noiDung,
    hanhDong: laChuoi(d.hanhDong) ? d.hanhDong : null,
    thamChieuId: laSo(d.thamChieuId) ? d.thamChieuId : null,
  };
}

/** Kênh Android, khớp SoanTinDay.KenhGap / KenhThuong của backend. */
export const KENH_GAP = 'xac-nhan-ra';
export const KENH_THUONG = 'mac-dinh';
