import type { ReactNode } from 'react';

/** Hỏi lại ngay trong trang trước thao tác không hoàn tác (thay cho window.confirm). */
export function HoiXacNhan({ tieuDe, noiDung, nutDongY, ban, khiDongY, khiHuy }:
  { tieuDe: string; noiDung: ReactNode; nutDongY: string; ban: boolean; khiDongY: () => void; khiHuy: () => void }) {
  return <div className="hoi" role="alertdialog" aria-label={tieuDe}>
    <div className="hoi-icon" aria-hidden="true">!</div>
    <div className="hoi-than">
      <strong>{tieuDe}</strong>
      <p>{noiDung}</p>
      <div className="hang-nut">
        <button className="nut nut-nguy nut-nho" disabled={ban} onClick={khiDongY} autoFocus>{nutDongY}</button>
        <button className="nut nut-phu nut-nho" disabled={ban} onClick={khiHuy}>Không, quay lại</button>
      </div>
    </div>
  </div>;
}
