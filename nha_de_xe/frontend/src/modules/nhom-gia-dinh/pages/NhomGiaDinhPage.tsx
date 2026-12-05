import { useCallback, useEffect, useState, type FormEvent, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { useApp } from '@/app/AppContext';
import { DangTai, ThongBao } from '@/shared/ui/ui';
import { HoiXacNhan } from '@/shared/ui/HoiXacNhan';
import type { Nhom, ThanhVien, TrangThaiNhom, YeuCau } from '../models';

type Tin = { loai: 'ok' | 'loi'; noiDung: string } | null;

const ngay = (s: string | null | undefined) => (s ? new Date(s).toLocaleDateString('vi-VN') : '');
const ngayGio = (s: string | null | undefined) =>
  s ? new Date(s).toLocaleString('vi-VN', { hour: '2-digit', minute: '2-digit', day: '2-digit', month: '2-digit', year: 'numeric' }) : '';
/** Chữ cái đầu của TÊN (từ cuối của họ tên Việt): "Nguyễn Văn An" → "A". */
const chuDau = (ten: string | null | undefined) => (ten?.trim().split(/\s+/).pop()?.[0] ?? '?').toUpperCase();
const tenHien = (ten: string | null | undefined, id: number) => ten?.trim() || `Tài khoản #${id}`;

const TT_YEU_CAU: Record<YeuCau['trangThai'], { chu: string; lop: string }> = {
  CHO_DUYET: { chu: 'Chờ chủ nhóm duyệt', lop: 'nhan-cho' },
  DONG_Y: { chu: 'Đã được duyệt', lop: 'nhan-ok' },
  TU_CHOI: { chu: 'Bị từ chối', lop: 'nhan-loi' },
};

/**
 * Nhóm gia đình (module 3): một nhóm dùng chung xe được chia sẻ. Chưa có nhóm: tạo nhóm hoặc xin vào bằng mã mời.
 * Đã có nhóm: thẻ đầu (tên nhóm, số thành viên), mã mời và yêu cầu chờ duyệt (chủ nhóm), danh sách thành viên,
 * cuối cùng là vùng rời / giải tán nhóm (xác nhận ngay trong trang, không dùng hộp thoại của trình duyệt).
 */
export function NhomGiaDinhPage() {
  const { services, phien } = useApp(); const api = services.nhomGiaDinh;
  const [ds, setDs] = useState<TrangThaiNhom | null>(null);
  const [tin, setTin] = useState<Tin>(null);
  const [ban, setBan] = useState(false);
  const tai = useCallback(async () => { setDs(await api.xem()); }, [api]);
  useEffect(() => { void tai().catch((er: Error) => setTin({ loai: 'loi', noiDung: er.message })); }, [tai]);

  /** Chạy một thao tác rồi tải lại nhóm. Trả true nếu thành công. */
  async function lam(viec: () => Promise<unknown>, thanhCong?: string) {
    setBan(true); setTin(null);
    try { await viec(); await tai(); if (thanhCong) setTin({ loai: 'ok', noiDung: thanhCong }); return true; }
    catch (er) { setTin({ loai: 'loi', noiDung: (er as Error).message }); return false; }
    finally { setBan(false); }
  }

  const nhom = ds?.nhom;
  return <div className="ng-trang">
    <div className="tieu-de-trang">
      <div>
        <h1 className="ng-h1">Nhóm gia đình</h1>
        <p className="mo ng-mo-ta">Người trong nhóm dùng chung được những xe chủ xe bật "Chia sẻ cho nhóm". Mỗi tài khoản thuộc tối đa một nhóm.</p>
      </div>
      <button className="nut nut-phu nut-nho" disabled={ban || !ds} onClick={() => void lam(tai)}>↻ Tải lại</button>
    </div>

    {tin && <ThongBao loai={tin.loai}>{tin.noiDung}</ThongBao>}
    {!ds ? (tin ? null : <DangTai />)
      : !nhom ? <ChuaCoNhom ds={ds} ban={ban} lam={lam} />
      : <CoNhom nhom={nhom} toi={phien?.id ?? 0} ban={ban} lam={lam} />}
  </div>;
}

type Lam = (viec: () => Promise<unknown>, thanhCong?: string) => Promise<boolean>;

// ---------------------------------------------------------------- Chưa có nhóm

function ChuaCoNhom({ ds, ban, lam }: { ds: TrangThaiNhom; ban: boolean; lam: Lam }) {
  const { services } = useApp(); const api = services.nhomGiaDinh;
  const [ten, setTen] = useState(''); const [ma, setMa] = useState('');

  return <>
    <div className="ng-hai-cot">
      <form className="the ng-the ng-buoc" onSubmit={(e: FormEvent) => { e.preventDefault(); void lam(() => api.tao(ten), 'Đã tạo nhóm. Gửi mã mời cho người thân để họ xin vào.'); }}>
        <span className="ng-icon-to" aria-hidden="true">🏠</span>
        <h2>Tạo nhóm mới</h2>
        <p className="mo">Bạn làm chủ nhóm, nhận mã mời để gửi cho người thân.</p>
        <label>Tên nhóm<input required minLength={2} maxLength={100} placeholder="VD: Gia đình nhà An" value={ten} onChange={(e) => setTen(e.target.value)} /></label>
        <button className="nut nut-rong" disabled={ban}>Tạo nhóm</button>
      </form>
      <form className="the ng-the ng-buoc" onSubmit={(e: FormEvent) => { e.preventDefault(); void lam(() => api.xinThamGia(ma), 'Đã gửi yêu cầu. Chờ chủ nhóm duyệt.').then((ok) => ok && setMa('')); }}>
        <span className="ng-icon-to" aria-hidden="true">🔑</span>
        <h2>Vào nhóm bằng mã mời</h2>
        <p className="mo">Nhập mã chủ nhóm gửi cho bạn (6 đến 10 chữ hoặc số).</p>
        <label>Mã mời<input className="ng-o-ma" required minLength={6} maxLength={10} placeholder="VD: 69C54EA0E8" autoComplete="off"
          value={ma} onChange={(e) => setMa(e.target.value.toUpperCase().replace(/[^0-9A-Z]/g, ''))} /></label>
        <button className="nut nut-rong" disabled={ban}>Gửi yêu cầu</button>
      </form>
    </div>

    <section className="the ng-the">
      <TheDau tieuDe="Yêu cầu của tôi" moTa="Các lần bạn xin vào nhóm, mới nhất ở trên." />
      {ds.yeuCauCuaToi.length === 0
        ? <p className="ng-trong">Bạn chưa xin vào nhóm nào.</p>
        : ds.yeuCauCuaToi.map((y) => {
          const tt = TT_YEU_CAU[y.trangThai] ?? { chu: y.trangThai, lop: 'nhan-tin' };
          return <Dong key={y.id} icon={<span className="ng-anh ng-anh-nhom" aria-hidden="true">👪</span>}
            ten={y.tenNhom ? `Nhóm ${y.tenNhom}` : `Nhóm #${y.nhomId}`}
            phu={<>{y.tenChuNhom && <>Chủ nhóm: {y.tenChuNhom} · </>}gửi lúc {ngayGio(y.taoLuc)}</>}
            nhan={<span className={`nhan ${tt.lop}`}>{tt.chu}</span>}
            nut={y.trangThai === 'CHO_DUYET' && <button className="nut nut-phu nut-nho" disabled={ban}
              onClick={() => void lam(() => services.nhomGiaDinh.huyYeuCau(y.id), 'Đã huỷ yêu cầu.')}>Huỷ yêu cầu</button>} />;
        })}
    </section>
  </>;
}

// ---------------------------------------------------------------- Đã có nhóm

function CoNhom({ nhom, toi, ban, lam }: { nhom: Nhom; toi: number; ban: boolean; lam: Lam }) {
  const { services } = useApp(); const api = services.nhomGiaDinh;
  const chu = nhom.chuNhomId === toi;
  const [xoa, setXoa] = useState<ThanhVien | null>(null);
  const [hoiRoi, setHoiRoi] = useState(false);
  const [daChep, setDaChep] = useState(false);
  // chủ nhóm lên đầu, rồi đến mình, rồi theo ngày vào
  const thanhVien = [...nhom.thanhVien].sort((a, b) =>
    Number(b.vaiTro === 'CHU') - Number(a.vaiTro === 'CHU') || Number(b.taiKhoanId === toi) - Number(a.taiKhoanId === toi)
    || a.thamGiaLuc.localeCompare(b.thamGiaLuc));

  async function chepMa() {
    if (!nhom.maMoi) return;
    try { await navigator.clipboard.writeText(nhom.maMoi); setDaChep(true); setTimeout(() => setDaChep(false), 2000); }
    catch { /* trình duyệt chặn clipboard: người dùng tự bôi đen mã */ }
  }

  return <>
    <section className="ng-dau">
      <div className="ng-bia" />
      <div className="ng-dau-than">
        <div className="ng-anh-to" aria-hidden="true">👪</div>
        <div className="ng-ten-nhom">{nhom.ten}</div>
        <div className="tk-phu">
          <span>{nhom.thanhVien.length} thành viên</span>
          <span className={`nhan ${chu ? 'nhan-cho' : 'nhan-tin'}`}>{chu ? 'Bạn là chủ nhóm' : 'Bạn là thành viên'}</span>
        </div>
      </div>
    </section>

    {chu && nhom.maMoi && (
      <section className="the ng-the">
        <TheDau tieuDe="Mời người thân" moTa="Gửi mã này cho người thân. Họ nhập ở mục Nhóm gia đình, bạn duyệt là xong." />
        <div className="ng-ma-khung">
          <code className="ng-ma">{nhom.maMoi}</code>
          <div className="ng-ma-nut">
            <button className="nut nut-nho" onClick={() => void chepMa()}>{daChep ? '✓ Đã chép' : 'Sao chép mã'}</button>
            <button className="nut nut-phu nut-nho" disabled={ban} onClick={() => void lam(() => api.doiMa(), 'Đã tạo mã mới. Mã cũ không dùng được nữa.')}>Tạo mã mới</button>
          </div>
        </div>
        <p className="ng-ma-han">Mã dùng được đến {ngayGio(nhom.maHetHanLuc)}. Tạo mã mới thì mã cũ hết hiệu lực ngay.</p>
      </section>
    )}

    {chu && (
      <section className={`the ng-the ${nhom.yeuCau.length ? 'ng-co-cho' : ''}`}>
        <TheDau tieuDe={<>Chờ duyệt {nhom.yeuCau.length > 0 && <span className="so-dem ng-dem">{nhom.yeuCau.length}</span>}</>}
          moTa="Kiểm tra đúng người quen rồi mới đồng ý: thành viên dùng được xe bạn chia sẻ." />
        {nhom.yeuCau.length === 0
          ? <p className="ng-trong">Không có yêu cầu mới.</p>
          : nhom.yeuCau.map((y) => (
            <Dong key={y.id} icon={<span className="ng-anh" aria-hidden="true">{chuDau(y.hoTen)}</span>}
              ten={tenHien(y.hoTen, y.taiKhoanId)}
              phu={<>{y.sdt && <>SĐT {y.sdt} · </>}gửi lúc {ngayGio(y.taoLuc)}</>}
              nut={<div className="ng-hai-nut">
                <button className="nut nut-nho" disabled={ban} onClick={() => void lam(() => api.xuLy(y.id, true), `Đã thêm ${tenHien(y.hoTen, y.taiKhoanId)} vào nhóm.`)}>✓ Đồng ý</button>
                <button className="nut nut-phu nut-nho" disabled={ban} onClick={() => void lam(() => api.xuLy(y.id, false), 'Đã từ chối yêu cầu.')}>Từ chối</button>
              </div>} />
          ))}
      </section>
    )}

    <section className="the ng-the">
      <TheDau tieuDe={`Thành viên (${nhom.thanhVien.length})`} moTa="Mọi người trong nhóm dùng chung xe có bật chia sẻ."
        nut={<Link className="nut nut-phu nut-nho" to="/xe">Xem xe được chia sẻ →</Link>} />
      {thanhVien.map((v) => (
        <div key={v.taiKhoanId} className="ng-muc">
          <Dong icon={<span className={`ng-anh ${v.vaiTro === 'CHU' ? 'ng-anh-chu' : ''}`} aria-hidden="true">{chuDau(v.hoTen)}</span>}
            ten={<>{tenHien(v.hoTen, v.taiKhoanId)}{v.taiKhoanId === toi && <span className="ng-ban"> (bạn)</span>}</>}
            phu={<>{v.sdt && <>SĐT {v.sdt} · </>}vào nhóm {ngay(v.thamGiaLuc)}</>}
            nhan={v.vaiTro === 'CHU' ? <span className="nhan nhan-cho">👑 Chủ nhóm</span> : <span className="nhan nhan-tin">Thành viên</span>}
            nut={chu && v.taiKhoanId !== toi && xoa?.taiKhoanId !== v.taiKhoanId &&
              <button className="nut nut-phu nut-nho ng-nut-xoa" disabled={ban} onClick={() => setXoa(v)}>Xoá khỏi nhóm</button>} />
          {xoa?.taiKhoanId === v.taiKhoanId && (
            <HoiXacNhan tieuDe={`Xoá ${tenHien(v.hoTen, v.taiKhoanId)} khỏi nhóm?`}
              noiDung="Người này mất quyền dùng xe được chia sẻ trong nhóm. Muốn vào lại, họ phải xin lại bằng mã mời."
              nutDongY="Xoá khỏi nhóm" ban={ban} khiHuy={() => setXoa(null)}
              khiDongY={() => void lam(() => api.xoaThanhVien(v.taiKhoanId), 'Đã xoá thành viên khỏi nhóm.').then((ok) => ok && setXoa(null))} />
          )}
        </div>
      ))}
    </section>

    <section className="the ng-the ng-nguy">
      <TheDau tieuDe={chu ? 'Giải tán nhóm' : 'Rời nhóm'}
        moTa={chu ? 'Xoá nhóm và mọi thành viên. Không hoàn tác được.' : 'Bạn sẽ không dùng được xe chia sẻ trong nhóm nữa.'}
        nut={!hoiRoi && <button className="nut nut-nguy nut-nho" disabled={ban} onClick={() => setHoiRoi(true)}>{chu ? 'Giải tán nhóm' : 'Rời nhóm'}</button>} />
      {hoiRoi && (
        <HoiXacNhan tieuDe={chu ? `Giải tán nhóm ${nhom.ten}?` : `Rời nhóm ${nhom.ten}?`}
          noiDung={chu
            ? `Tất cả ${nhom.thanhVien.length} thành viên mất quyền dùng chung xe ngay lập tức. Mã mời cũng hết hiệu lực.`
            : 'Muốn vào lại, bạn phải xin chủ nhóm mã mời mới và chờ duyệt.'}
          nutDongY={chu ? 'Giải tán nhóm' : 'Rời nhóm'} ban={ban} khiHuy={() => setHoiRoi(false)}
          khiDongY={() => void lam(() => (chu ? api.giaiTan() : api.roi()), chu ? 'Đã giải tán nhóm.' : 'Bạn đã rời nhóm.').then((ok) => ok && setHoiRoi(false))} />
      )}
    </section>
  </>;
}

// ---------------------------------------------------------------- Mảnh dùng chung

function TheDau({ tieuDe, moTa, nut }: { tieuDe: ReactNode; moTa?: string; nut?: ReactNode }) {
  return <div className="tk-the-dau">
    <div><h2>{tieuDe}</h2>{moTa && <p className="tk-mo-ta">{moTa}</p>}</div>
    {nut}
  </div>;
}

function Dong({ icon, ten, phu, nhan, nut }: { icon: ReactNode; ten: ReactNode; phu?: ReactNode; nhan?: ReactNode; nut?: ReactNode }) {
  return <div className="ng-dong">
    {icon}
    <div className="ng-dong-chu">
      <div className="ng-dong-ten">{ten}</div>
      {phu && <div className="ng-dong-phu">{phu}</div>}
    </div>
    {nhan}
    {nut}
  </div>;
}
