import { useState, type FormEvent, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { useApp } from '@/app/AppContext';
import { DangTai, ThongBao } from '@/shared/ui/ui';
import { useTaiDuLieu } from '@/shared/ui/useTaiDuLieu';
import type { ThongTinCuaToi } from '../models';
import { duongTaiKhoan } from '../duongDan';

/** "0383542109" -> "0383 542 109" */
const hienThiSdt = (sdt: string) => sdt.replace(/^(\d{4})(\d{3})(\d{3})$/, '$1 $2 $3');
/** Chữ cái đầu của tên gọi (từ cuối của họ tên), làm ảnh đại diện. */
const chuDau = (hoTen: string) => (hoTen.trim().split(/\s+/).pop() ?? '').charAt(0).toUpperCase() || '?';
const ngay = (iso: string) => new Date(iso).toLocaleDateString('vi-VN', { day: '2-digit', month: '2-digit', year: 'numeric' });

/** Trang "Tài khoản" của người dùng: xem thông tin, tự sửa họ tên và email, sang trang đổi mật khẩu. */
export function TaiKhoanCuaToiPage() {
  const { services, phien } = useApp();
  const tai = useTaiDuLieu(() => services.auth.layThongTinCuaToi());
  const [daLuu, setDaLuu] = useState<ThongTinCuaToi | null>(null);
  const [dangSua, setDangSua] = useState(false);
  const [thanhCong, setThanhCong] = useState('');
  const tt = daLuu ?? tai.duLieu;

  function khiLuu(kq: ThongTinCuaToi) {
    setDaLuu(kq); setDangSua(false); setThanhCong('Đã cập nhật thông tin tài khoản.');
    if (phien) services.phien.luu({ ...phien, hoTen: kq.hoTen }); // tên ở menu bên trái đổi theo ngay
  }

  if (!tt) return tai.dangTai ? <DangTai /> : <ThongBao loai="loi">{tai.loi ?? 'Không tải được thông tin tài khoản.'}</ThongBao>;
  const laAdmin = tt.vaiTro === 'ADMIN';

  return <div className="tk-trang">
    <section className="tk-dau" aria-label="Hồ sơ">
      <div className="tk-bia" aria-hidden="true" />
      <div className="tk-dau-than">
        <div className="tk-anh" aria-hidden="true">{chuDau(tt.hoTen)}</div>
        <div className="tk-ten">{tt.hoTen}</div>
        <div className="tk-phu">
          <span>{hienThiSdt(tt.sdt)}</span>
          <span className="nhan nhan-tin">{laAdmin ? 'Quản trị' : 'Thành viên'}</span>
        </div>
      </div>
    </section>

    {thanhCong && <ThongBao loai="ok">{thanhCong}</ThongBao>}

    <section className="the tk-the">
      <div className="tk-the-dau">
        <div><h2>Thông tin cá nhân</h2><p className="tk-mo-ta">Họ tên và email bạn dùng với nhà xe.</p></div>
        {!dangSua && <button className="nut nut-phu nut-nho" onClick={() => { setThanhCong(''); setDangSua(true); }}>✎ Cập nhật</button>}
      </div>
      {dangSua
        ? <FormSuaThongTin tt={tt} khiLuu={khiLuu} khiHuy={() => setDangSua(false)} />
        : <>
          <Dong icon="👤" nhan="Họ tên">{tt.hoTen}</Dong>
          <Dong icon="📱" nhan="Số điện thoại" goiY={laAdmin ? 'Dùng để đăng nhập. Sửa ở mục Hệ thống → Tài khoản.' : 'Dùng để đăng nhập. Cần đổi thì liên hệ nhân viên bãi xe.'}>{hienThiSdt(tt.sdt)}</Dong>
          <Dong icon="✉️" nhan="Email" goiY="Nhận mã khi bạn quên mật khẩu.">{tt.email ?? <span className="tk-trong">Chưa có</span>}</Dong>
          <Dong icon="📅" nhan="Ngày tham gia">{ngay(tt.taoLuc)}</Dong>
        </>}
    </section>

    <section className="the tk-the">
      <div className="tk-the-dau"><div><h2>Bảo mật</h2><p className="tk-mo-ta">Giữ tài khoản và xe của bạn an toàn.</p></div></div>
      <div className="tk-dong tk-dong-nut">
        <span className="tk-icon" aria-hidden="true">🔒</span>
        <span className="tk-gt">Mật khẩu<span className="tk-goi-y">Sau khi đổi mật khẩu, bạn cần đăng nhập lại.</span></span>
        <Link className="nut nut-nho" to={duongTaiKhoan(laAdmin).doiMatKhau}>Đổi mật khẩu</Link>
      </div>
    </section>
  </div>;
}

/** Một dòng thông tin: biểu tượng, nhãn, giá trị và chú thích nhỏ (nếu có). */
function Dong({ icon, nhan, goiY, children }: { icon: string; nhan: string; goiY?: string; children: ReactNode }) {
  return <div className="tk-dong">
    <span className="tk-icon" aria-hidden="true">{icon}</span>
    <span className="tk-nhan">{nhan}</span>
    <span className="tk-gt">{children}{goiY && <span className="tk-goi-y">{goiY}</span>}</span>
  </div>;
}

function FormSuaThongTin({ tt, khiLuu, khiHuy }: { tt: ThongTinCuaToi; khiLuu: (kq: ThongTinCuaToi) => void; khiHuy: () => void }) {
  const { services } = useApp();
  const [hoTen, setHoTen] = useState(tt.hoTen);
  const [email, setEmail] = useState(tt.email ?? '');
  const [matKhau, setMatKhau] = useState('');
  const [loi, setLoi] = useState('');
  const [ban, setBan] = useState(false);
  // Đổi email phải nhập mật khẩu hiện tại (máy chủ cũng kiểm): mã khôi phục mật khẩu sẽ gửi tới email mới
  const doiEmail = email.trim().toLowerCase() !== (tt.email ?? '');

  async function gui(e: FormEvent) {
    e.preventDefault(); setLoi(''); setBan(true);
    try { khiLuu(await services.auth.capNhatThongTinCuaToi(hoTen, email, doiEmail ? matKhau : undefined)); }
    catch (er) { setLoi((er as Error).message); setBan(false); }
  }

  return <form className="form tk-form" onSubmit={gui}>
    <label>Họ tên<input required minLength={2} maxLength={100} autoComplete="name" value={hoTen} onChange={e => setHoTen(e.target.value)} /></label>
    <label>Email<input type="email" required maxLength={255} autoComplete="email" value={email} onChange={e => setEmail(e.target.value)} /></label>
    {doiEmail && <label>Mật khẩu hiện tại
      <input type="password" required autoComplete="current-password" value={matKhau} onChange={e => setMatKhau(e.target.value)} />
      <span className="tk-goi-y">Đổi email cần nhập mật khẩu, vì mã quên mật khẩu sẽ gửi tới email mới.</span>
    </label>}
    {loi && <ThongBao loai="loi">{loi}</ThongBao>}
    <div className="hang-nut">
      <button className="nut" disabled={ban}>{ban ? 'Đang lưu…' : 'Lưu thay đổi'}</button>
      <button type="button" className="nut nut-phu" disabled={ban} onClick={khiHuy}>Huỷ</button>
    </div>
  </form>;
}
