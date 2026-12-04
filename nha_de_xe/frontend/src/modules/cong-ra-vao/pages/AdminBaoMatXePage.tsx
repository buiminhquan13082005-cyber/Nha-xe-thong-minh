import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useApp } from '@/app/AppContext';
import { DangTai, ThongBao } from '@/shared/ui/ui';
import { useTaiDuLieu } from '@/shared/ui/useTaiDuLieu';
import { dinhDangNgay, hienThiBienSo } from '@/shared/utils/format';
import type { BaoMatXe, TrangThaiBaoMat } from '../models';

const TAB: { ma: TrangThaiBaoMat; ten: string }[] = [
  { ma: 'CHO_XU_LY', ten: 'Chờ xử lý' },
  { ma: 'DA_XU_LY', ten: 'Đã xử lý' },
];

/**
 * Admin: các lần khách báo mất xe / báo sai lượt gửi (từ trang Ra vào).
 * Xem lượt gửi và ảnh đối chứng ở Cổng ra, liên hệ khách, rồi đánh dấu đã xử lý kèm ghi chú. Tự tải lại mỗi 15 giây.
 */
export function AdminBaoMatXePage() {
  const { services } = useApp();
  const [tab, setTab] = useState<TrangThaiBaoMat>('CHO_XU_LY');
  const ds = useTaiDuLieu(() => services.congRaVao.layBaoMatXe(tab), [tab], 15_000);
  const [moXuLy, setMoXuLy] = useState<number | null>(null); // báo cáo đang mở ô ghi chú
  const [ghiChu, setGhiChu] = useState('');
  const [ban, setBan] = useState(false);
  const [loi, setLoi] = useState<string | null>(null);
  const [ok, setOk] = useState<string | null>(null);

  async function xacNhanXuLy(b: BaoMatXe) {
    setLoi(null); setOk(null); setBan(true);
    try {
      await services.congRaVao.xuLyBaoMatXe(b.id, ghiChu);
      setOk(`Đã đánh dấu xử lý báo cáo của xe ${hienThiBienSo(b.bienSo)}.`);
      setMoXuLy(null); setGhiChu('');
      await ds.taiLai();
    } catch (e) { setLoi((e as Error).message); }
    finally { setBan(false); }
  }

  return (
    <>
      <h1>Báo mất xe</h1>
      <p className="mo">Khách báo mất xe hoặc lượt ra vào sai từ trang Ra vào. Bấm "Xem lượt" để xem ảnh đối chứng ở Cổng ra, liên hệ khách, rồi đánh dấu đã xử lý.</p>
      <div className="tab" role="tablist">
        {TAB.map((t) => (
          <button key={t.ma} role="tab" aria-selected={tab === t.ma} className={tab === t.ma ? 'chon' : ''}
            onClick={() => { setTab(t.ma); setMoXuLy(null); setOk(null); setLoi(null); }}>{t.ten}</button>
        ))}
      </div>
      {ok && <ThongBao loai="ok">{ok}</ThongBao>}
      {loi && <ThongBao loai="loi">{loi}</ThongBao>}
      {ds.loi && <ThongBao loai="loi">{ds.loi}</ThongBao>}
      {ds.dangTai && !ds.duLieu && <DangTai />}
      {ds.duLieu && (ds.duLieu.length === 0
        ? <p className="mo">{tab === 'CHO_XU_LY' ? 'Không có báo cáo nào đang chờ xử lý.' : 'Chưa có báo cáo nào được xử lý.'}</p>
        : (
          <div className="bang-cuon">
            <table className="bang">
              <thead>
                <tr><th>Lúc báo</th><th>Biển số</th><th>Người báo</th><th>Lý do</th>{tab === 'DA_XU_LY' && <th>Đã xử lý</th>}<th>Thao tác</th></tr>
              </thead>
              <tbody>
                {ds.duLieu.map((b) => (
                  <tr key={b.id}>
                    <td>{dinhDangNgay(b.taoLuc)}</td>
                    <td className="bien-so nho">{hienThiBienSo(b.bienSo)}</td>
                    <td><strong>{b.nguoiBao}</strong>{b.sdtNguoiBao && <div className="mo">{b.sdtNguoiBao}</div>}</td>
                    <td className="o-ly-do-dai">{b.lyDo}</td>
                    {tab === 'DA_XU_LY' && (
                      <td className="o-ly-do-dai">
                        <strong>{b.adminXuLy}</strong> · {dinhDangNgay(b.xuLyLuc)}
                        {b.ghiChuXuLy && <div className="mo">{b.ghiChuXuLy}</div>}
                      </td>
                    )}
                    <td>
                      {moXuLy === b.id ? (
                        <div className="bm-xu-ly">
                          <input aria-label="Ghi chú xử lý" placeholder="Ghi chú (không bắt buộc)" maxLength={255} autoFocus
                            value={ghiChu} onChange={(e) => setGhiChu(e.target.value)} />
                          <div className="hang-nut">
                            <button className="nut nut-nho" disabled={ban} onClick={() => void xacNhanXuLy(b)}>{ban ? 'Đang lưu…' : 'Xác nhận'}</button>
                            <button className="nut nut-phu nut-nho" disabled={ban} onClick={() => setMoXuLy(null)}>Huỷ</button>
                          </div>
                        </div>
                      ) : (
                        <div className="hang-nut">
                          <Link className="nut nut-phu nut-nho" to={`/admin/cong/ra?luot=${b.luotGuiId}`}>Xem lượt</Link>
                          {b.trangThai === 'CHO_XU_LY' && (
                            <button className="nut nut-nho" onClick={() => { setMoXuLy(b.id); setGhiChu(''); }}>Đã xử lý</button>
                          )}
                        </div>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        ))}
    </>
  );
}
