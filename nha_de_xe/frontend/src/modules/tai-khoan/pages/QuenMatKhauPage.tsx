import { useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { useApp } from '@/app/AppContext';
import { ThongBao } from '@/shared/ui/ui';
import { ONhapSdt } from '@/shared/ui/ONhapSdt';
import { loiSdt } from '@/shared/utils/sdt';

/**
 * Quên mật khẩu: nhập số điện thoại → hệ thống gửi MÃ 6 SỐ tới email lúc đăng ký (email không được xác minh,
 * nhập sai email thì không nhận được mã). Nhập mã + mật khẩu mới để đặt lại. Mã hiệu lực 15 phút,
 * nhập sai 5 lần thì mã bị huỷ và phải đợi 15 phút mới xin mã mới.
 */
export function QuenMatKhauPage() {
  const { services } = useApp();
  const [sdt, setSdt] = useState('');
  const [ma, setMa] = useState('');
  const [matKhau, setMatKhau] = useState('');
  const [xacNhan, setXacNhan] = useState('');
  const [loi, setLoi] = useState('');
  const [tin, setTin] = useState('');
  const [ban, setBan] = useState(false);
  async function gui(e: FormEvent, datLai: boolean) {
    e.preventDefault(); setLoi(''); setTin('');
    const ls = loiSdt(sdt); if (ls) { setLoi(ls); return; }
    if (datLai && matKhau !== xacNhan) { setLoi('Mật khẩu xác nhận không khớp.'); return; }
    setBan(true);
    try {
      if (datLai) {
        await services.auth.datLaiMatKhau(sdt, ma, matKhau);
        setTin('Đã đặt lại mật khẩu. Hãy đăng nhập bằng mật khẩu mới.'); setMa(''); setMatKhau(''); setXacNhan('');
      } else setTin((await services.auth.quenMatKhau(sdt)).thongDiep);
    } catch (er) { setLoi((er as Error).message); }
    finally { setBan(false); }
  }
  return <div className="trang-dang-nhap"><div className="the form dang-nhap">
    <h1>Khôi phục mật khẩu</h1>
    <p className="mo">Mã 6 số sẽ được gửi tới email bạn đã nhập lúc đăng ký. Không thấy thư thì xem cả mục Spam / Quảng cáo.</p>
    <form className="form" onSubmit={e => void gui(e, false)}>
      <label>Số điện thoại<ONhapSdt id="sdt" required value={sdt} onChange={setSdt} /></label>
      <button className="nut nut-phu" disabled={ban}>Gửi mã qua email</button>
    </form>
    <form className="form" onSubmit={e => void gui(e, true)}>
      <label>Mã 6 số trong email
        <input required inputMode="numeric" pattern="[0-9]{6}" maxLength={6} placeholder="VD: 482913" title="Mã gồm 6 chữ số"
               value={ma} onChange={e => setMa(e.target.value.replace(/\D/g, '').slice(0, 6))} autoComplete="one-time-code" />
      </label>
      <label>Mật khẩu mới<input required type="password" minLength={8} maxLength={64} autoComplete="new-password" value={matKhau} onChange={e => setMatKhau(e.target.value)} /></label>
      <label>Nhập lại mật khẩu<input required type="password" autoComplete="new-password" value={xacNhan} onChange={e => setXacNhan(e.target.value)} /></label>
      <button className="nut" disabled={ban || !sdt}>{ban ? 'Đang xử lý…' : 'Đặt lại mật khẩu'}</button>
    </form>
    {loi && <ThongBao loai="loi">{loi}</ThongBao>}{tin && <ThongBao loai="ok">{tin}</ThongBao>}
    <Link to="/dang-nhap">Về đăng nhập</Link>
  </div></div>;
}
