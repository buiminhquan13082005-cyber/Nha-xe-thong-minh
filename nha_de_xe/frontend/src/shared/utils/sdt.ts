/**
 * Số điện thoại trong hệ thống: đúng 10 chữ số, bắt đầu bằng 0. Máy chủ (ThongTinDangKy.ChuanHoaSdt) vẫn kiểm tra lại y như vậy;
 * ở đây chỉ để chặn ngay trên ô nhập, người dùng không phải bấm gửi mới biết sai.
 */
export const LOI_SDT = 'Số điện thoại sai định dạng';

/**
 * Chuẩn hoá trong lúc gõ: chỉ giữ chữ số (chữ, dấu cách, dấu chấm... tự bỏ), tối đa 10 số.
 * Dán "+84 912 345 678" hoặc "84912345678" thì đổi đầu 84 thành 0 (giống máy chủ).
 */
export function chuanHoaKhiGoSdt(nhap: string): string {
  let so = nhap.replace(/\D/g, '');
  if (nhap.trim().startsWith('+84') || (so.startsWith('84') && so.length === 11)) so = '0' + so.slice(2);
  return so.slice(0, 10);
}

/** Hiển thị dễ đọc: 0987654321 → 0987 654 321 (chuỗi khác 10 số thì giữ nguyên). */
export const hienThiSdt = (sdt: string) => sdt.replace(/^(\d{4})(\d{3})(\d{3})$/, '$1 $2 $3');

export const sdtHopLe = (sdt: string) => /^0[0-9]{9}$/.test(sdt);

/** null nếu đúng định dạng, ngược lại là câu báo lỗi. */
export const loiSdt = (sdt: string): string | null => (sdtHopLe(sdt) ? null : LOI_SDT);

/**
 * Có hiện lỗi dưới ô chưa: ô trống thì chưa. Hiện ngay khi số đầu không phải 0, khi đã gõ đủ 10 số mà sai,
 * hoặc khi đã rời ô mà chưa đủ 10 số (không báo lỗi giữa lúc đang gõ dở).
 */
export function nenBaoLoiSdt(sdt: string, daRoiO: boolean): boolean {
  return sdt.length > 0 && !sdtHopLe(sdt) && (daRoiO || sdt.length >= 10 || sdt[0] !== '0');
}
