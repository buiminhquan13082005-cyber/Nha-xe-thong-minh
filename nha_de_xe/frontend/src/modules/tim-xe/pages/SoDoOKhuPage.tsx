import { useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { useApp } from '@/app/AppContext';
import { DangTai, ThongBao } from '@/shared/ui/ui';
import { SoChay } from '@/shared/ui/SoChay';
import { useTaiDuLieu } from '@/shared/ui/useTaiDuLieu';
import { useNgheThongBao } from '@/shared/realtime/useNgheThongBao';
import { ChuThichO, LuoiOKhu } from '../components/LuoiOKhu';
import { DemNguocGiuCho } from '../components/DemNguocGiuCho';
import type { OTrenSoDo } from '../models';
import { demTrangThai, oCuaToi } from '../soDoO';

/**
 * Sơ đồ TỪNG Ô của một khu ô tô (mở từ Sơ đồ chỗ trống → chạm chấm khu ô tô → "Xem từng ô").
 * Ba màu: Trống / Có xe / Đang đỗ (ô đang giữ cho xe vừa vào khu, nhấp nháy). Không hiện biển số.
 * Người dùng: ô đang giữ cho xe của mình có viền xanh dương, đếm ngược giờ giữ và nút "Tôi đã đỗ ở ô X".
 * "Tôi đỗ ô khác…": người dùng bấm ô mình thật sự đỗ (sửa khi hệ thống đoán sai), giống app điện thoại.
 * Admin: chỉ xem. Tự tải lại mỗi 5 giây và ngay khi server đẩy sự kiện ô / khu qua SignalR.
 */
export function SoDoOKhuPage() {
  const { services, phien } = useApp();
  const laAdmin = phien?.vaiTro === 'ADMIN';
  const khuId = Number(useParams().khuId);
  const ds = useTaiDuLieu(() => services.soDoO.laySoDoOKhu(khuId), [khuId], 5_000);
  useNgheThongBao((s) => { if (['O_DO', 'KHU', 'VAO', 'RA', 'DIEU_HUONG'].includes(s.loai)) void ds.taiLai(); });

  const [dangGui, setDangGui] = useState(false);
  const [tin, setTin] = useState<{ loai: 'ok' | 'loi'; noiDung: string } | null>(null);
  const [cheDoChon, setCheDoChon] = useState(false);
  const [chon, setChon] = useState<OTrenSoDo | null>(null);
  const thoiChon = () => { setCheDoChon(false); setChon(null); };

  const sd = ds.duLieu;
  const dem = demTrangThai(sd?.o ?? []);
  const cuaToi = laAdmin ? null : oCuaToi(sd?.o ?? []);
  const veSoDo = laAdmin ? '/admin/so-do' : '/so-do';

  async function daDo(oId: number) {
    setDangGui(true); setTin(null);
    try { setTin({ loai: 'ok', noiDung: await services.soDoO.xacNhanDaDoO(oId) }); thoiChon(); await ds.taiLai(); }
    catch (e) { setTin({ loai: 'loi', noiDung: (e as Error).message }); }
    finally { setDangGui(false); }
  }

  if (!Number.isInteger(khuId) || khuId <= 0) return <ThongBao loai="loi">Khu không hợp lệ. <Link to={veSoDo}>Về sơ đồ chỗ trống</Link></ThongBao>;

  return (
    <>
      <div className="tieu-de-trang">
        <div>
          <Link to={veSoDo} className="mo">← Sơ đồ chỗ trống</Link>
          <h1>{sd?.ten ?? 'Khu ô tô'}</h1>
        </div>
        <button className="nut nut-phu nut-nho" onClick={() => ds.taiLai()} disabled={ds.dangTai}>Tải lại</button>
      </div>

      {cuaToi?.trangThai === 'DANG_DO' && sd && !cheDoChon && (
        <div className="the the-o-cua-toi" aria-live="polite">
          <div>
            <div className="nhan-nho">Mời đỗ vào ô</div>
            <div className="o-cua-toi-ma">{cuaToi.maO}</div>
            <div className="mo">Giữ ô cho bạn còn {cuaToi.giuDenLuc ? <DemNguocGiuCho hetHanLuc={cuaToi.giuDenLuc} bayGio={sd.bayGio} /> : '…'}. Hết giờ chưa đỗ thì ô được trả lại.</div>
          </div>
          <button type="button" className="nut" disabled={dangGui} onClick={() => void daDo(cuaToi.id)}>
            {dangGui ? 'Đang gửi…' : `Tôi đã đỗ ở ${cuaToi.maO}`}
          </button>
        </div>
      )}
      {cuaToi?.trangThai === 'CO_XE' && !cheDoChon && <ThongBao loai="tin">Xe của bạn đang ở ô {cuaToi.maO}.</ThongBao>}
      {tin && <ThongBao loai={tin.loai}>{tin.noiDung}</ThongBao>}
      {ds.loi && <ThongBao loai="loi">{ds.loi}</ThongBao>}

      <div className="hang-dem-o" aria-live="polite">
        <div className="the dem-o dem-o-TRONG"><SoChay className="lon" gia={dem.TRONG} /><span>Trống</span></div>
        <div className="the dem-o dem-o-DANG_DO"><SoChay className="lon" gia={dem.DANG_DO} /><span>Đang đỗ</span></div>
        <div className="the dem-o dem-o-CO_XE"><SoChay className="lon" gia={dem.CO_XE} /><span>Có xe</span></div>
      </div>

      <ChuThichO />

      {ds.dangTai && !sd && <DangTai />}
      {sd && (sd.o.length > 0
        ? (
          <>
            {cheDoChon && <ThongBao loai="tin">Bấm vào ô bạn đã đỗ xe.</ThongBao>}
            <div className="khung-luoi-o"><LuoiOKhu o={sd.o} chonId={chon?.id} onChon={cheDoChon ? setChon : undefined} /></div>
            {!laAdmin && (cheDoChon ? (
              <div className="hang-nut">
                <button type="button" className="nut" disabled={!chon || dangGui} onClick={() => chon && void daDo(chon.id)}>
                  {dangGui ? 'Đang gửi…' : chon ? `Tôi đỗ ở ${chon.maO}` : 'Chọn một ô'}
                </button>
                <button type="button" className="nut nut-phu" disabled={dangGui} onClick={thoiChon}>Thôi</button>
              </div>
            ) : (
              <div className="hang-nut">
                <button type="button" className="nut nut-phu" onClick={() => { setTin(null); setCheDoChon(true); }}>
                  {cuaToi ? 'Tôi đỗ ô khác…' : 'Tôi đã đỗ trong khu này…'}
                </button>
              </div>
            ))}
          </>
        )
        : <ThongBao loai="tin">Khu này chưa có ô nào. {laAdmin ? 'Thêm ô ở trang Quản lý bãi.' : ''}</ThongBao>)}
      {sd && <p className="mo">Cập nhật {new Date(sd.bayGio).toLocaleTimeString('vi-VN')}</p>}
    </>
  );
}
