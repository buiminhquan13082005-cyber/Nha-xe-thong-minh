import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useApp } from '@/app/AppContext';
import { kiemTraAnh } from '../utils/anhGiayDangKy';
import { ChonAnh } from './AnhGiayDangKy';
import type { XeDuocDung } from '../models';
import { dinhDangNgay, dinhDangTien, hienThiBienSo, tenLoaiXe } from '@/shared/utils/format';
import { NhanTrangThai } from './GoiChoUi';
import { ThongBao } from '@/shared/ui/ui';
import { HoiXacNhan } from '@/shared/ui/HoiXacNhan';

export function XeThe({ xe, onDoi }: { xe: XeDuocDung; onDoi?: () => Promise<void> | void }) {
  const { services } = useApp();
  const [dangLuuXe, setDangLuuXe] = useState(false);
  const [loiXe, setLoiXe] = useState<string | null>(null);
  const [hoiXoa, setHoiXoa] = useState(false);
  const daDuyet = xe.trangThaiDuyet === 'DA_DUYET';
  // Gộp lý do chưa xoá được thành một dòng (trước đây hiện 2 dòng giải thích dưới nút Xoá)
  const lyDoKhongXoa = xe.dangTrongBai && xe.conHan ? 'Chỉ xoá được khi xe đã ra bãi và không còn gói.'
    : xe.dangTrongBai ? 'Chỉ xoá được khi xe đã ra bãi.' : xe.conHan ? 'Chỉ xoá được khi không còn gói.' : null;
  const canAnh = xe.laChuXe && (xe.trangThaiDuyet === 'TU_CHOI' || (xe.trangThaiDuyet === 'CHO_DUYET' && !xe.coAnhGiayDangKy));
  return (
    <article className="the xe-the" data-dich={`xe-${xe.xeId}`}>
      <div className="xe-dau">
        <div>
          <div className="bien-so">{hienThiBienSo(xe.bienSo)}</div>
          <div className="mo">{tenLoaiXe(xe.loaiXe)}{!xe.laChuXe && ` · Xe của ${xe.tenChuXe} (chia sẻ trong nhóm)`}</div>
        </div>
        <NhanTrangThai tt={xe.trangThaiDuyet} />
      </div>

      <dl className="xe-tt">
        <div><dt>Gói hiện tại</dt><dd>{xe.goiHienTai ?? (xe.conHan ? 'Gói chưa bắt đầu' : 'Chưa có')}</dd></div>
        <div><dt>Hết hạn</dt><dd className={xe.hetHanLuc && !xe.conHan ? 'chu-loi' : ''}>{dinhDangNgay(xe.hetHanLuc)}{xe.hetHanLuc && !xe.conHan && ' (đã hết)'}</dd></div>
        <div><dt>Trong bãi</dt><dd>{xe.dangTrongBai ? 'Đang gửi' : 'Không'}</dd></div>
      </dl>

      {xe.soNgayNo > 0 && (
        <div className="thong-bao thong-bao-loi">
          Quá hạn {xe.soNgayNo} ngày, còn nợ <strong>{dinhDangTien(xe.soTienNo)}</strong>
        </div>
      )}
      {xe.trangThaiDuyet === 'CHO_DUYET' && xe.coAnhGiayDangKy && <p className="mo">Duyệt xong mới mua được gói.</p>}
      {xe.trangThaiDuyet === 'TU_CHOI' && (
        <div className="thong-bao thong-bao-loi">Admin từ chối duyệt. Lý do: {boDauCham(xe.lyDoTuChoi) || 'không ghi'}. Tải ảnh mới để gửi lại.</div>
      )}
      {xe.trangThaiDuyet === 'CHO_DUYET' && !xe.coAnhGiayDangKy && (
        <div className="thong-bao thong-bao-canh-bao">Xe chưa có ảnh giấy đăng ký nên Admin chưa duyệt được.</div>
      )}
      {canAnh && <TaiAnhLai xeId={xe.xeId} guiLai={xe.trangThaiDuyet === 'TU_CHOI'} onXong={onDoi} />}
      {xe.goiBiHuyLyDo && xe.trangThaiDuyet !== 'BI_GO' && (
        <div className="thong-bao thong-bao-loi">
          Gói {xe.goiBiHuyTen} bị Admin huỷ ngày {dinhDangNgay(xe.goiBiHuyLuc)}. Lý do: {xe.goiBiHuyLyDo}
        </div>
      )}
      {xe.trangThaiDuyet === 'BI_GO' && (
        <div className="thong-bao thong-bao-loi">Xe bị Admin gỡ khỏi hệ thống. Lý do: {boDauCham(xe.lyDoGo) || 'không ghi'}.</div>
      )}

      {xe.laChuXe && xe.trangThaiDuyet !== 'BI_GO' && (
        <div className="xe-chia-se">
          <label className="xe-cong-tac">
            <input type="checkbox" checked={xe.chiaSeNhom} disabled={dangLuuXe || xe.dangTrongBai && xe.chiaSeNhom}
              onChange={async (e) => {
                setLoiXe(null); setDangLuuXe(true);
                try { await services.xe.doiChiaSe(xe.xeId, e.target.checked); await onDoi?.(); }
                catch (err) { setLoiXe((err as Error).message); }
                finally { setDangLuuXe(false); }
              }} />
            <span>Chia sẻ cho nhóm gia đình{xe.chiaSeNhom && xe.dangTrongBai && <small>Không tắt được khi xe còn trong bãi.</small>}</span>
          </label>
        </div>
      )}
      {loiXe && <ThongBao loai="loi">{loiXe}</ThongBao>}
      {hoiXoa && (
        <HoiXacNhan tieuDe={`Xoá xe ${hienThiBienSo(xe.bienSo)}?`}
          noiDung="Hệ thống vẫn giữ lịch sử gửi xe, nhưng xe biến mất khỏi danh sách và không hoàn tác được."
          nutDongY="Xoá xe" ban={dangLuuXe} khiHuy={() => setHoiXoa(false)}
          khiDongY={async () => {
            setLoiXe(null); setDangLuuXe(true);
            try { await services.xe.xoaXe(xe.xeId); setHoiXoa(false); await onDoi?.(); }
            catch (err) { setLoiXe((err as Error).message); }
            finally { setDangLuuXe(false); }
          }} />
      )}
      <div className="hang-nut xe-nut">
        {xe.soNgayNo > 0 && <Link className="nut nut-nguy" to={`/phi-qua-han/${xe.xeId}`}>Trả phí quá hạn</Link>}
        {daDuyet && xe.laChuXe && (
          <Link className="nut" to={`/mua-goi?xe=${xe.xeId}`}>{xe.conHan ? 'Gia hạn gói' : 'Mua gói'}</Link>
        )}
        {xe.laChuXe && xe.trangThaiDuyet !== 'BI_GO' && !hoiXoa && (
          <button className="xe-nut-xoa" disabled={dangLuuXe || !!lyDoKhongXoa} title={lyDoKhongXoa ?? 'Xoá xe khỏi danh sách'}
            onClick={() => { setLoiXe(null); setHoiXoa(true); }}>Xoá xe</button>
        )}
      </div>
      {xe.laChuXe && xe.trangThaiDuyet !== 'BI_GO' && lyDoKhongXoa && <p className="xe-ghi-chu-xoa">{lyDoKhongXoa}</p>}
    </article>
  );
}

/** Tải ảnh cho xe chưa có ảnh, hoặc gửi lại xe bị từ chối. */
function TaiAnhLai({ xeId, guiLai, onXong }: { xeId: number; guiLai: boolean; onXong?: () => Promise<void> | void }) {
  const { services } = useApp();
  const [anh, setAnh] = useState<File | null>(null);
  const [dangGui, setDangGui] = useState(false);
  const [loi, setLoi] = useState<string | null>(null);
  async function gui() {
    const l = kiemTraAnh(anh); if (l) { setLoi(l); return; }
    setDangGui(true); setLoi(null);
    try { await services.xe.taiAnhGiayDangKy(xeId, anh!); await onXong?.(); }
    catch (e) { setLoi((e as Error).message); }
    finally { setDangGui(false); }
  }
  return (
    <div className="tai-anh-lai">
      <ChonAnh tep={anh} onChon={setAnh} />
      {loi && <div className="thong-bao thong-bao-loi">{loi}</div>}
      <button className="nut nut-nho" disabled={dangGui || !anh} onClick={gui}>{dangGui ? 'Đang gửi…' : guiLai ? 'Gửi lại để duyệt' : 'Tải ảnh lên'}</button>
    </div>
  );
}

/** Lý do Admin gõ thường có dấu chấm cuối; câu hiển thị tự thêm dấu chấm nên bỏ bớt để không ra "..". */
function boDauCham(s: string | null | undefined) {
  return (s ?? '').trim().replace(/[.。!\s]+$/u, '');
}
