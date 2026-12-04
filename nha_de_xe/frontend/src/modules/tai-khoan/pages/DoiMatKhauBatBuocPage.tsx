import { useNavigate } from 'react-router-dom';
import { useApp } from '@/app/AppContext';
import { ThongBao } from '@/shared/ui/ui';
import { KhungXacThuc } from '../components/KhungXacThuc';
import { useDoiMatKhau } from '../hooks/useDoiMatKhau';
import { DieuKienMatKhau } from './DoiMatKhauPage';

/**
 * Đăng nhập bằng mật khẩu tạm Admin cấp: chỉ thấy màn này cho tới khi đặt mật khẩu mới (BaoVe hiện thay mọi trang).
 * Không nằm trong Layout để không gọi các API khác (máy chủ cũng chặn chúng bằng 403 PHAI_DOI_MAT_KHAU).
 */
export function DoiMatKhauBatBuocPage() {
  const { services, dangXuat } = useApp();
  const nav = useNavigate();
  const f = useDoiMatKhau('Đã đặt mật khẩu mới. Hãy đăng nhập lại bằng mật khẩu mới.');

  async function thoat() {
    try { await services.auth.dangXuat(); } catch { /* lỗi mạng: vẫn thoát trên máy này */ }
    dangXuat(); nav('/dang-nhap');
  }

  return (
    <KhungXacThuc nhan="Mật khẩu tạm" tieuDe="Đặt mật khẩu mới"
      moTa="Bạn vừa đăng nhập bằng mật khẩu tạm do nhân viên bãi xe cấp. Hãy đặt mật khẩu của riêng bạn để tiếp tục."
      chan={<p className="xt-mo-ta">Không phải bạn? <button type="button" className="xt-lien-ket nut-chu" onClick={() => void thoat()}>Đăng xuất</button></p>}>
      <form className="xt-form" onSubmit={f.gui}>
        <div className="xt-truong">
          <label htmlFor="mk-tam">Mật khẩu tạm</label>
          <input id="mk-tam" className="o-nhap" type={f.kieuO} required autoComplete="current-password" value={f.cu} onChange={e => f.setCu(e.target.value)} />
        </div>
        <div className="xt-truong">
          <label htmlFor="mk-moi">Mật khẩu mới</label>
          <input id="mk-moi" className="o-nhap" type={f.kieuO} required minLength={8} maxLength={64} autoComplete="new-password" value={f.moi} onChange={e => f.setMoi(e.target.value)} />
        </div>
        <div className="xt-truong">
          <label htmlFor="mk-lai">Nhập lại mật khẩu mới</label>
          <input id="mk-lai" className="o-nhap" type={f.kieuO} required autoComplete="new-password" value={f.xacNhan} onChange={e => f.setXacNhan(e.target.value)} />
        </div>
        <DieuKienMatKhau ds={f.dieuKien} />
        <label className="xt-hien"><input type="checkbox" checked={f.hien} onChange={e => f.setHien(e.target.checked)} /> Hiện mật khẩu</label>
        {f.loi && <ThongBao loai="loi">{f.loi}</ThongBao>}
        <button className="nut xt-nut" disabled={f.ban}>{f.ban ? 'Đang lưu…' : 'Đặt mật khẩu mới'}</button>
      </form>
    </KhungXacThuc>
  );
}
