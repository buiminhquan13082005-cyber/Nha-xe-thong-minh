import { useState, type InputHTMLAttributes } from 'react';
import { chuanHoaKhiGoSdt, LOI_SDT, nenBaoLoiSdt } from '@/shared/utils/sdt';

type Props = Omit<InputHTMLAttributes<HTMLInputElement>, 'value' | 'onChange' | 'type' | 'inputMode'> & {
  value: string;
  onChange: (sdt: string) => void;
};

/**
 * Ô số điện thoại dùng chung (đăng ký, đăng nhập, quên mật khẩu, Admin sửa tài khoản): chỉ nhận chữ số, tối đa 10 số,
 * báo "Số điện thoại sai định dạng" ngay dưới ô (xem nenBaoLoiSdt). Máy chủ vẫn kiểm tra lại.
 */
export function ONhapSdt({ value, onChange, onBlur, className, id, placeholder = 'Nhập số điện thoại', autoComplete = 'tel', ...rest }: Props) {
  const [daRoi, setDaRoi] = useState(false);
  const coLoi = nenBaoLoiSdt(value, daRoi);
  const idLoi = id ? `${id}-loi` : undefined;
  return (
    <>
      <input {...rest} id={id} type="tel" inputMode="numeric" autoComplete={autoComplete} placeholder={placeholder}
        className={[className, coLoi ? 'o-loi' : ''].filter(Boolean).join(' ') || undefined}
        aria-invalid={coLoi || undefined} aria-describedby={coLoi ? idLoi : undefined}
        value={value} onChange={(e) => onChange(chuanHoaKhiGoSdt(e.target.value))}
        onBlur={(e) => { setDaRoi(true); onBlur?.(e); }} />
      {coLoi && <span id={idLoi} className="loi-nho" role="alert">{LOI_SDT}</span>}
    </>
  );
}
