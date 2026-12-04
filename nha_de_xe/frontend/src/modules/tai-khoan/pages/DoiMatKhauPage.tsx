import { useState, type FormEvent } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useApp } from '@/app/AppContext';
import { ThongBao } from '@/shared/ui/ui';
import { duongTaiKhoan } from '../duongDan';

/** Đổi mật khẩu (người dùng và Admin). Đổi xong máy chủ đóng phiên nên phải đăng nhập lại. */
export function DoiMatKhauPage() {
  const { services, phien } = useApp();
  const nav = useNavigate();
  const duong = duongTaiKhoan(phien?.vaiTro === 'ADMIN');
  const [cu, setCu] = useState(''); const [moi, setMoi] = useState(''); const [xacNhan, setXacNhan] = useState('');
  const [hien, setHien] = useState(false);
  const [loi, setLoi] = useState(''); const [ban, setBan] = useState(false);

  const dieuKien = [
    { dat: moi.length >= 8 && moi.length <= 64, chu: 'Từ 8 đến 64 ký tự' },
    { dat: moi.length > 0 && moi !== cu, chu: 'Khác mật khẩu hiện tại' },
    { dat: moi.length > 0 && moi === xacNhan, chu: 'Nhập lại khớp với mật khẩu mới' },
  ];

  async function gui(e: FormEvent) {
    e.preventDefault(); setLoi('');
    if (moi !== xacNhan) { setLoi('Mật khẩu nhập lại không khớp.'); return; }
    if (moi === cu) { setLoi('Mật khẩu mới phải khác mật khẩu hiện tại.'); return; }
    setBan(true);
    try { await services.auth.doiMatKhau(cu, moi); services.phien.luu(null, 'Đã đổi mật khẩu. Hãy đăng nhập lại.'); nav('/dang-nhap'); }
    catch (er) { setLoi((er as Error).message); setBan(false); }
  }

  const kieu = hien ? 'text' : 'password';
  return <div className="tk-trang tk-hep">
    <Link className="tk-quay-lai" to={duong.taiKhoan}>← Quay lại tài khoản</Link>
    <section className="the tk-the">
      <div className="tk-the-dau tk-the-dau-icon">
        <span className="tk-icon" aria-hidden="true">🔒</span>
        <div><h1 className="tk-tieu-de">Đổi mật khẩu</h1><p className="tk-mo-ta">Đổi xong bạn sẽ được đăng xuất và đăng nhập lại bằng mật khẩu mới.</p></div>
      </div>
      <form className="form tk-form" onSubmit={gui}>
        <label>Mật khẩu hiện tại<input type={kieu} required autoComplete="current-password" value={cu} onChange={e => setCu(e.target.value)} /></label>
        <label>Mật khẩu mới<input type={kieu} required minLength={8} maxLength={64} autoComplete="new-password" value={moi} onChange={e => setMoi(e.target.value)} /></label>
        <label>Nhập lại mật khẩu mới<input type={kieu} required autoComplete="new-password" value={xacNhan} onChange={e => setXacNhan(e.target.value)} /></label>
        <ul className="tk-dk" aria-label="Điều kiện mật khẩu mới">
          {dieuKien.map(d => <li key={d.chu} className={d.dat ? 'dat' : ''}>{d.chu}</li>)}
        </ul>
        <label className="check"><input type="checkbox" checked={hien} onChange={e => setHien(e.target.checked)} /> Hiện mật khẩu</label>
        {loi && <ThongBao loai="loi">{loi}</ThongBao>}
        <div className="hang-nut">
          <button className="nut" disabled={ban}>{ban ? 'Đang đổi…' : 'Đổi mật khẩu'}</button>
          <Link className="nut nut-phu" to={duong.taiKhoan}>Huỷ</Link>
        </div>
      </form>
    </section>
  </div>;
}
