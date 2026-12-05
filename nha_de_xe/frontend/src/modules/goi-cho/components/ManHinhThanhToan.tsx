import { useEffect, useState } from 'react';
import { toDataURL } from 'qrcode';
import { useApp } from '@/app/AppContext';
import { ThongBao } from '@/shared/ui/ui';
import { dinhDangTien } from '@/shared/utils/format';
import type { DonThanhToan } from '../models';

/** "mm:ss" còn lại tới lúc hết hạn; âm thì 00:00. */
export function conLaiMmSs(hetHanLuc: string, bayGio: number): string {
  const giay = Math.max(0, Math.floor((new Date(hetHanLuc).getTime() - bayGio) / 1000));
  return `${String(Math.floor(giay / 60)).padStart(2, '0')}:${String(giay % 60).padStart(2, '0')}`;
}

/**
 * Màn thanh toán qua cổng (giả lập, giao thức như PaymentGateway của dự án Cinema): mã QR, số tiền, đếm ngược 10 phút.
 * Nút "Giả lập: tôi đã quét" thay cho việc mở app ngân hàng quét mã: cổng giả ký HMAC rồi gọi callback về nhà xe.
 * Tự hỏi lại trạng thái mỗi 3 giây (đơn có thể vừa hết hạn hoặc vừa được trả ở tab khác).
 */
export function ManHinhThanhToan({ donBanDau, khiKetThuc, khiDong }: {
  donBanDau: DonThanhToan;
  /** Gọi một lần khi đơn rời trạng thái chờ (thành công / thất bại / huỷ) để trang tải lại dữ liệu. */
  khiKetThuc?: (don: DonThanhToan) => void;
  khiDong: () => void;
}) {
  const { services } = useApp();
  const [don, setDon] = useState(donBanDau);
  const [anhQr, setAnhQr] = useState<string | null>(null);
  const [bayGio, setBayGio] = useState(Date.now());
  const [ban, setBan] = useState<'tra' | 'huy' | null>(null);
  const [loi, setLoi] = useState<string | null>(null);
  const dangCho = don.trangThai === 'CHO' || don.trangThai === 'DANG_XU_LY';

  useEffect(() => {
    if (!don.noiDungQr) return;
    toDataURL(don.noiDungQr, { width: 220, margin: 1 }).then(setAnhQr).catch(() => setAnhQr(null));
  }, [don.noiDungQr]);

  // Đồng hồ đếm ngược + hỏi lại trạng thái
  useEffect(() => {
    if (!dangCho) return;
    const dem = window.setInterval(() => setBayGio(Date.now()), 1000);
    const hoi = window.setInterval(() => {
      if (document.hidden) return;
      services.goiCho.xemDon(don.maDon).then(setDon).catch(() => { /* lỗi mạng thoáng qua: giữ trạng thái cũ */ });
    }, 3000);
    return () => { window.clearInterval(dem); window.clearInterval(hoi); };
  }, [dangCho, don.maDon, services]);

  // Hết giờ trên đồng hồ: hỏi server ngay (server chuyển đơn sang THAT_BAI)
  const het = dangCho && new Date(don.hetHanLuc).getTime() <= bayGio;
  useEffect(() => {
    if (het) services.goiCho.xemDon(don.maDon).then(setDon).catch(() => { /* thử lại ở lần hỏi sau */ });
  }, [het, don.maDon, services]);

  useEffect(() => { if (!dangCho) khiKetThuc?.(don); }, [dangCho]); // eslint-disable-line react-hooks/exhaustive-deps

  async function lam(viec: 'tra' | 'huy') {
    setBan(viec); setLoi(null);
    try { setDon(await (viec === 'tra' ? services.goiCho.giaLapQuet(don.maDon) : services.goiCho.huyDon(don.maDon))); }
    catch (e) { setLoi((e as Error).message); }
    finally { setBan(null); }
  }

  return (
    <div className="the tt-khung" role="region" aria-label="Thanh toán qua cổng">
      <div className="tt-dau">
        <h3>Quét mã để thanh toán</h3>
        <span className="nhan nhan-tin">Cổng thanh toán giả lập</span>
      </div>

      {dangCho ? (
        <div className="tt-qr">
          <div className="tt-anh">
            {anhQr ? <img src={anhQr} alt={`Mã QR thanh toán đơn ${don.maDon}`} /> : <div className="tt-anh-trong">Đang tạo mã QR…</div>}
          </div>
          <div className="tt-chu">
            <div className="tt-tien">{dinhDangTien(don.soTien)}</div>
            <dl className="xe-tt ngang">
              <div><dt>Nội dung</dt><dd>{don.noiDung}</dd></div>
              <div><dt>Mã đơn</dt><dd className="tt-ma">{don.maDon}</dd></div>
              <div><dt>Hết hạn sau</dt><dd className="tt-dem">{conLaiMmSs(don.hetHanLuc, bayGio)}</dd></div>
            </dl>
            <p className="mo">Mở app ngân hàng quét mã để trả (giả lập đã quét: cổng thanh toán ký HMAC kết quả rồi báo về nhà xe,
              đúng chữ ký thì gói mới được kích hoạt).</p>
            {loi && <ThongBao loai="loi">{loi}</ThongBao>}
            <div className="hang-nut">
              <button className="nut" disabled={ban !== null || don.trangThai !== 'CHO'} onClick={() => void lam('tra')}>
                {ban === 'tra' ? 'Đang xác nhận với cổng…' : 'Giả lập: tôi đã quét và trả tiền'}
              </button>
              <button className="nut nut-phu" disabled={ban !== null || don.trangThai !== 'CHO'} onClick={() => void lam('huy')}>
                {ban === 'huy' ? 'Đang huỷ…' : 'Huỷ thanh toán'}
              </button>
            </div>
          </div>
        </div>
      ) : (
        <>
          {don.trangThai === 'THANH_CONG' && (
            <ThongBao loai="ok">
              Thanh toán thành công {dinhDangTien(don.soTien)}: {don.noiDung}. Mã giao dịch <strong>{don.maGiaoDich}</strong>.
            </ThongBao>
          )}
          {don.trangThai === 'THAT_BAI' && <ThongBao loai="loi">Thanh toán không thành công. {don.lyDo}</ThongBao>}
          {don.trangThai === 'HUY' && <ThongBao loai="tin">Đã huỷ đơn {don.maDon}. Bạn chưa bị trừ tiền.</ThongBao>}
          <div className="hang-nut"><button className="nut nut-phu" onClick={khiDong}>Đóng</button></div>
        </>
      )}
    </div>
  );
}
