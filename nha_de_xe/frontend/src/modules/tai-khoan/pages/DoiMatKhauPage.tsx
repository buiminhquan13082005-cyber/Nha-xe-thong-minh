import { Link } from 'react-router-dom';
import { useApp } from '@/app/AppContext';
import { ThongBao } from '@/shared/ui/ui';
import { duongTaiKhoan } from '../duongDan';
import { useDoiMatKhau } from '../hooks/useDoiMatKhau';

/** Đổi mật khẩu (người dùng và Admin). Đổi xong máy chủ đóng phiên nên phải đăng nhập lại. */
export function DoiMatKhauPage() {
  const { phien } = useApp();
  const duong = duongTaiKhoan(phien?.vaiTro === 'ADMIN');
  const f = useDoiMatKhau();

  return <div className="tk-trang tk-hep">
    <Link className="tk-quay-lai" to={duong.taiKhoan}>← Quay lại tài khoản</Link>
    <section className="the tk-the">
      <div className="tk-the-dau tk-the-dau-icon">
        <span className="tk-icon" aria-hidden="true">🔒</span>
        <div><h1 className="tk-tieu-de">Đổi mật khẩu</h1><p className="tk-mo-ta">Đổi xong bạn sẽ được đăng xuất và đăng nhập lại bằng mật khẩu mới.</p></div>
      </div>
      <form className="form tk-form" onSubmit={f.gui}>
        <label>Mật khẩu hiện tại<input type={f.kieuO} required autoComplete="current-password" value={f.cu} onChange={e => f.setCu(e.target.value)} /></label>
        <label>Mật khẩu mới<input type={f.kieuO} required minLength={8} maxLength={64} autoComplete="new-password" value={f.moi} onChange={e => f.setMoi(e.target.value)} /></label>
        <label>Nhập lại mật khẩu mới<input type={f.kieuO} required autoComplete="new-password" value={f.xacNhan} onChange={e => f.setXacNhan(e.target.value)} /></label>
        <DieuKienMatKhau ds={f.dieuKien} />
        <label className="check"><input type="checkbox" checked={f.hien} onChange={e => f.setHien(e.target.checked)} /> Hiện mật khẩu</label>
        {f.loi && <ThongBao loai="loi">{f.loi}</ThongBao>}
        <div className="hang-nut">
          <button className="nut" disabled={f.ban}>{f.ban ? 'Đang đổi…' : 'Đổi mật khẩu'}</button>
          <Link className="nut nut-phu" to={duong.taiKhoan}>Huỷ</Link>
        </div>
      </form>
    </section>
  </div>;
}

/** Ba điều kiện của mật khẩu mới, tự đánh dấu ✓ khi gõ. */
export function DieuKienMatKhau({ ds }: { ds: { dat: boolean; chu: string }[] }) {
  return <ul className="tk-dk" aria-label="Điều kiện mật khẩu mới">
    {ds.map(d => <li key={d.chu} className={d.dat ? 'dat' : ''}>{d.chu}</li>)}
  </ul>;
}
