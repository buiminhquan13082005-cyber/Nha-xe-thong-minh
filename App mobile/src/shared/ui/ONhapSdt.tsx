import { useState, type Ref } from 'react';
import type { TextInputInstance, TextInputProps } from 'react-native';
import { chuanHoaKhiGoSdt, LOI_SDT, nenBaoLoiSdt } from '@/shared/utils/sdt';
import { ONhap } from './ONhap';

type Props = Omit<TextInputProps, 'value' | 'onChangeText' | 'keyboardType'> & {
  nhan?: string;
  value: string;
  onChangeText: (sdt: string) => void;
  ref?: Ref<TextInputInstance>;
};

/**
 * Ô số điện thoại (ONhapSdt.tsx của web): bàn phím số, chỉ giữ chữ số, tối đa 10 số,
 * báo "Số điện thoại sai định dạng" ngay dưới ô. Server vẫn kiểm tra lại.
 */
export function ONhapSdt({ nhan = 'Số điện thoại', value, onChangeText, onBlur, placeholder = 'Nhập số điện thoại', ...props }: Props) {
  const [daRoi, setDaRoi] = useState(false);
  return (
    <ONhap
      autoComplete="tel" textContentType="telephoneNumber"
      {...props}
      nhan={nhan} placeholder={placeholder} keyboardType="number-pad" value={value}
      onChangeText={(v) => onChangeText(chuanHoaKhiGoSdt(v))}
      onBlur={(e) => { setDaRoi(true); onBlur?.(e); }}
      loi={nenBaoLoiSdt(value, daRoi) ? LOI_SDT : null}
    />
  );
}
