import { useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { useApp } from '@/app/AppContext';
import { ThongBao } from '@/shared/ui/ui';
import { ONhapSdt } from '@/shared/ui/ONhapSdt';
import { hienThiSdt, loiSdt } from '@/shared/utils/sdt';
import { KhungXacThuc } from '../components/KhungXacThuc';

/**
 * Quên mật khẩu, 2 bước (cùng khung với Đăng nhập / Đăng ký):
 *  1. Nhập số điện thoại → hệ thống gửi MÃ 6 SỐ tới email lúc đăng ký (email không được xác minh, nhập sai thì không nhận được).
 *  2. Nhập mã + mật khẩu mới. Mã hiệu lực 15 phút, sai 5 lần thì mã bị huỷ và phải đợi 15 phút mới xin mã mới.
 */
export function QuenMatKhauPage() {
  const { services } = useApp();
  const [buoc, setBuoc] = useState<1 | 2 | 3>(1);
  const [sdt, setSdt] = useState('');
  const [ma, setMa] = useState('');
  const [matKhau, setMatKhau] = useState('');
  const [xacNhan, setXacNhan] = useState('');
  const [hienMk, setHienMk] = useState(false);
  const [loi, setLoi] = useState('');
  const [tin, setTin] = useState('');
  const [ban, setBan] = useState(false);

  async function guiMa(e?: FormEvent) {
    e?.preventDefault(); setLoi(''); setTin('');
    const ls = loiSdt(sdt); if (ls) { setLoi(ls); return; }
    setBan(true);
    try { setTin((await services.auth.quenMatKhau(sdt)).thongDiep); setBuoc(2); }
    catch (er) { setLoi((er as Error).message); }
    finally { setBan(false); }
  }

  async function datLai(e: FormEvent) {
    e.preventDefault(); setLoi('');
    if (matKhau.length < 8 || matKhau.length > 64) { setLoi('Mật khẩu mới phải từ 8 đến 64 ký tự.'); return; }
    if (matKhau !== xacNhan) { setLoi('Mật khẩu nhập lại không khớp.'); return; }
    setBan(true);
    try { await services.auth.datLaiMatKhau(sdt, ma, matKhau); setBuoc(3); setTin(''); }
    catch (er) { setLoi((er as Error).message); }
    finally { setBan(false); }
  }

  const chan = <p className="xt-mo-ta">Nhớ ra mật khẩu? <Link to="/dang-nhap" className="xt-lien-ket">Đăng nhập</Link></p>;

  if (buoc === 3) return (
    <KhungXacThuc nhan="Khôi phục mật khẩu" tieuDe="Đã đặt lại mật khẩu">
      <div className="xt-form">
        <ThongBao loai="ok">Đã đổi mật khẩu cho số {hienThiSdt(sdt)}.</ThongBao>
        <Link className="nut xt-nut" to="/dang-nhap">Đăng nhập</Link>
      </div>
    </KhungXacThuc>
  );

  if (buoc === 1) return (
    <KhungXacThuc nhan="Khôi phục mật khẩu · Bước 1/2" tieuDe="Quên mật khẩu?"
      moTa="Mã 6 số sẽ gửi tới email đã đăng ký." chan={chan}>
      <form className="xt-form" onSubmit={guiMa}>
        <div className="xt-truong">
          <label htmlFor="sdt">Số điện thoại</label>
          <ONhapSdt id="sdt" className="o-nhap" required value={sdt} onChange={setSdt} />
        </div>
        {loi && <ThongBao loai="loi">{loi}</ThongBao>}
        <button className="nut xt-nut" disabled={ban}>{ban ? 'Đang gửi mã…' : 'Gửi mã qua email'}</button>
      </form>
    </KhungXacThuc>
  );

  return (
    <KhungXacThuc nhan="Khôi phục mật khẩu · Bước 2/2" tieuDe="Nhập mã và mật khẩu mới"
      moTa={`Đã gửi mã tới email của số ${hienThiSdt(sdt)}. Không thấy thì xem mục Spam.`} chan={chan}>
      <form className="xt-form" onSubmit={datLai}>
        {tin && <ThongBao loai="tin">{tin}</ThongBao>}
        <div className="xt-truong">
          <label htmlFor="ma">Mã 6 số trong email</label>
          <input id="ma" className="o-nhap xt-o-ma" required inputMode="numeric" pattern="[0-9]{6}" maxLength={6} placeholder="••••••" title="Mã gồm 6 chữ số"
                 value={ma} onChange={(e) => setMa(e.target.value.replace(/\D/g, '').slice(0, 6))} autoComplete="one-time-code" autoFocus />
        </div>
        <div className="xt-truong">
          <label htmlFor="mk">Mật khẩu mới</label>
          <input id="mk" className="o-nhap" required type={hienMk ? 'text' : 'password'} minLength={8} maxLength={64} autoComplete="new-password"
                 placeholder="Từ 8 đến 64 ký tự" value={matKhau} onChange={(e) => setMatKhau(e.target.value)} />
        </div>
        <div className="xt-truong">
          <label htmlFor="mk2">Nhập lại mật khẩu mới</label>
          <input id="mk2" className="o-nhap" required type={hienMk ? 'text' : 'password'} autoComplete="new-password"
                 placeholder="Nhập lại mật khẩu mới" value={xacNhan} onChange={(e) => setXacNhan(e.target.value)} />
        </div>
        <label className="xt-hien"><input type="checkbox" checked={hienMk} onChange={(e) => setHienMk(e.target.checked)} /> Hiện mật khẩu</label>
        {loi && <ThongBao loai="loi">{loi}</ThongBao>}
        <button className="nut xt-nut" disabled={ban || ma.length !== 6}>{ban ? 'Đang đặt lại…' : 'Đặt lại mật khẩu'}</button>
        <div className="xt-phu">
          <button type="button" className="xt-nut-chu" disabled={ban} onClick={() => void guiMa()}>Gửi lại mã</button>
          <button type="button" className="xt-nut-chu" disabled={ban} onClick={() => { setBuoc(1); setLoi(''); setTin(''); setMa(''); }}>Đổi số điện thoại</button>
        </div>
      </form>
    </KhungXacThuc>
  );
}
