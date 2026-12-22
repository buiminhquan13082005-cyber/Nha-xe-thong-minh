import { useState, type FormEvent } from 'react';
import { DangTai, ThongBao } from '@/shared/ui/ui';
import { useTaiDuLieu } from '@/shared/ui/useTaiDuLieu';
import { useApp } from '@/app/AppContext';
import { dinhDangNgay } from '@/shared/utils/format';
import type { TaiKhoanAdmin } from '../services/adminTaiKhoanService';
import { ONhapSdt } from '@/shared/ui/ONhapSdt';
import { hienThiSdt, loiSdt } from '@/shared/utils/sdt';

/** Admin: danh sách tài khoản, tìm theo tên / SĐT, khoá và mở khoá (không khoá được tài khoản quản trị). */
export function AdminTaiKhoanPage() {
  const { services } = useApp();
  const [tuKhoa, setTuKhoa] = useState('');
  const [loc, setLoc] = useState({ tuKhoa: '', trangThai: '' });
  const ds = useTaiDuLieu(() => services.adminTaiKhoan.layDanhSach(loc.tuKhoa, loc.trangThai), [loc]);
  const [loi, setLoi] = useState<string | null>(null);
  const [ok, setOk] = useState<string | null>(null);
  const [suaId, setSuaId] = useState<number | null>(null);
  const [suaForm, setSuaForm] = useState({ hoTen: '', sdt: '', email: '' });
  const [dangLuuSua, setDangLuuSua] = useState(false);
  const [matKhauTam, setMatKhauTam] = useState<{ ten: string; sdt: string; mk: string } | null>(null);
  const [daChep, setDaChep] = useState(false);
  const [formBaoVe, setFormBaoVe] = useState({ hoTen: '', sdt: '', email: '' });
  const [dangTaoBaoVe, setDangTaoBaoVe] = useState(false);

  /** Admin tạo tài khoản bảo vệ riêng; mật khẩu chỉ hiển thị một lần. */
  async function taoTaiKhoanBaoVe(e: FormEvent) {
    e.preventDefault(); setLoi(null); setOk(null); setMatKhauTam(null); setDaChep(false);
    const ls = loiSdt(formBaoVe.sdt); if (ls) { setLoi(ls); return; }
    setDangTaoBaoVe(true);
    try {
      const kq = await services.adminTaiKhoan.taoBaoVe(formBaoVe);
      setMatKhauTam({ ten: kq.hoTen, sdt: kq.sdt, mk: kq.matKhauTam });
      setOk(`Đã tạo tài khoản nhân viên bảo vệ ${kq.hoTen}. Hãy chuyển mật khẩu tạm cho nhân viên qua kênh an toàn.`);
      setFormBaoVe({ hoTen: '', sdt: '', email: '' });
      await ds.taiLai();
    } catch (e) { setLoi((e as Error).message); }
    finally { setDangTaoBaoVe(false); }
  }

  /** Cấp lại mật khẩu tạm sau khi xác minh danh tính nhân viên/người dùng. */
  async function capMatKhauTam(t: TaiKhoanAdmin) {
    if (!confirm(`Cấp mật khẩu tạm cho ${t.hoTen} (${t.sdt})?\n\nPhiên đang đăng nhập sẽ bị thu hồi, mật khẩu cũ hết hiệu lực và tài khoản phải đổi mật khẩu ngay lần tiếp theo.`)) return;
    setLoi(null); setOk(null); setMatKhauTam(null); setDaChep(false);
    try {
      const { matKhauTam: mk } = await services.adminTaiKhoan.capMatKhauTam(t.id);
      setMatKhauTam({ ten: t.hoTen, sdt: t.sdt, mk });
      await ds.taiLai();
    } catch (e) { setLoi((e as Error).message); }
  }

  async function doi(id: number, ten: string, khoa: boolean) {
    if (khoa && !confirm(`Khoá tài khoản ${ten}? Người này sẽ bị đăng xuất và không đăng nhập được.`)) return;
    setLoi(null); setOk(null);
    try {
      await (khoa ? services.adminTaiKhoan.khoa(id) : services.adminTaiKhoan.moKhoa(id));
      setOk(`${khoa ? 'Đã khoá' : 'Đã mở khoá'} ${ten}.`);
      await ds.taiLai();
    } catch (e) { setLoi((e as Error).message); }
  }

  async function luuSua(id: number) {
    setLoi(null); setOk(null);
    const ls = loiSdt(suaForm.sdt); if (ls) { setLoi(ls); return; }
    setDangLuuSua(true);
    try {
      await services.adminTaiKhoan.sua(id, suaForm);
      setOk('Đã cập nhật thông tin tài khoản.'); setSuaId(null); await ds.taiLai();
    } catch (e) { setLoi((e as Error).message); }
    finally { setDangLuuSua(false); }
  }

  return (
    <>
      <h1>Quản lý tài khoản</h1>
      <section className="the" style={{ marginBottom: 16 }}>
        <h2 style={{ marginTop: 0 }}>Tạo tài khoản nhân viên bảo vệ</h2>
        <p className="mo">Tài khoản được gán vai trò BAO_VE, không có quyền quản trị. Mật khẩu khởi tạo được tạo ngẫu nhiên và bắt buộc đổi sau lần đăng nhập đầu tiên.</p>
        <form className="form tk-form" onSubmit={(e) => void taoTaiKhoanBaoVe(e)}>
          <label>Họ và tên<input required minLength={2} maxLength={100} value={formBaoVe.hoTen} onChange={(e) => setFormBaoVe({ ...formBaoVe, hoTen: e.target.value })} placeholder="Nguyễn Văn Bảo" /></label>
          <label>Số điện thoại<ONhapSdt aria-label="Số điện thoại bảo vệ" id="sdt-bao-ve" value={formBaoVe.sdt} onChange={(v) => setFormBaoVe({ ...formBaoVe, sdt: v })} /></label>
          <label>Email khôi phục<input required type="email" maxLength={255} value={formBaoVe.email} onChange={(e) => setFormBaoVe({ ...formBaoVe, email: e.target.value })} placeholder="baove@example.com" /></label>
          <div className="hang-nut"><button className="nut" disabled={dangTaoBaoVe}>{dangTaoBaoVe ? 'Đang tạo tài khoản…' : 'Tạo tài khoản bảo vệ'}</button></div>
        </form>
      </section>
      <form className="the hang-form" onSubmit={(e) => { e.preventDefault(); setLoc({ ...loc, tuKhoa }); }}>
        <input value={tuKhoa} onChange={(e) => setTuKhoa(e.target.value)} placeholder="Tìm theo tên hoặc số điện thoại" />
        <select value={loc.trangThai} onChange={(e) => setLoc({ ...loc, trangThai: e.target.value })} aria-label="Trạng thái">
          <option value="">Mọi trạng thái</option>
          <option value="HOAT_DONG">Đang hoạt động</option>
          <option value="KHOA">Đã khoá</option>
        </select>
        <button className="nut">Tìm</button>
      </form>
      {ok && <ThongBao loai="ok">{ok}</ThongBao>}
      {loi && <ThongBao loai="loi">{loi}</ThongBao>}
      {matKhauTam && (
        <div className="the mk-tam" role="status">
          <div className="mk-tam-chu">
            <strong>Mật khẩu tạm của {matKhauTam.ten} ({matKhauTam.sdt})</strong>
            <p className="mo">Chỉ hiện một lần. Tài khoản phải đặt mật khẩu mới khi đăng nhập.</p>
          </div>
          <code className="mk-tam-ma">{matKhauTam.mk}</code>
          <div className="hang-nut">
            <button className="nut nut-nho" onClick={() => void navigator.clipboard?.writeText(matKhauTam.mk).then(() => setDaChep(true)).catch(() => { /* trình duyệt chặn: Admin tự chép */ })}>
              {daChep ? 'Đã chép ✓' : 'Sao chép'}
            </button>
            <button className="nut nut-phu nut-nho" onClick={() => setMatKhauTam(null)}>Đóng</button>
          </div>
        </div>
      )}
      {ds.loi && <ThongBao loai="loi">{ds.loi}</ThongBao>}
      {ds.dangTai && !ds.duLieu && <DangTai />}
      {ds.duLieu && (
        <div className="bang-cuon">
          <table className="bang">
            <thead><tr><th>Người dùng</th><th>SĐT</th><th>Trạng thái</th><th>Đăng nhập gần nhất</th><th className="tka-cot-nut">Thao tác</th></tr></thead>
            <tbody>
              {ds.duLieu.map((t) => (
                <tr key={t.id}>
                  <td className="tka-nguoi">{suaId === t.id ? <div className="tka-sua">
                      <input aria-label="Họ tên" placeholder="Họ tên" value={suaForm.hoTen} onChange={(e) => setSuaForm({ ...suaForm, hoTen: e.target.value })} />
                      <input aria-label="Email" placeholder="Email" type="email" value={suaForm.email} onChange={(e) => setSuaForm({ ...suaForm, email: e.target.value })} />
                    </div> : <>
                      <strong>{t.hoTen}</strong>{t.vaiTro === 'ADMIN' && <span className="nhan nhan-tin tka-vai">Quản trị</span>}{t.vaiTro === 'BAO_VE' && <span className="nhan nhan-cho tka-vai">Bảo vệ</span>}
                      <span className="tka-email">{t.email ?? 'Chưa có email'}</span>
                    </>}</td>
                  <td>{suaId === t.id ? <ONhapSdt aria-label="Số điện thoại" id={`sdt-${t.id}`} value={suaForm.sdt} onChange={(v) => setSuaForm({ ...suaForm, sdt: v })} /> : hienThiSdt(t.sdt)}</td>
                  <td>
                    <div className="tka-tt">
                      <span className={`nhan ${t.trangThai === 'KHOA' ? 'nhan-loi' : 'nhan-ok'}`}>{t.trangThai === 'KHOA' ? 'Đã khoá' : 'Hoạt động'}</span>
                      {t.dangTamKhoaDangNhap && <span className="nhan nhan-cho" title="Nhập sai mật khẩu nhiều lần, tạm khoá đăng nhập một lúc">Tạm khoá đăng nhập</span>}
                    </div>
                  </td>
                  <td>{dinhDangNgay(t.dangNhapLuc)}</td>
                  <td className="tka-cot-nut">
                    {suaId === t.id ? (
                      <div className="hang-nut tka-nut">
                        <button className="nut nut-nho" disabled={dangLuuSua} onClick={() => void luuSua(t.id)}>Lưu</button>
                        <button className="nut nut-phu nut-nho" onClick={() => setSuaId(null)}>Huỷ</button>
                      </div>
                    ) : <div className="hang-nut tka-nut">
                      <button className="nut nut-phu nut-nho" onClick={() => { setSuaId(t.id); setSuaForm({ hoTen: t.hoTen, sdt: t.sdt, email: t.email ?? '' }); }}>Sửa</button>
                      {t.vaiTro !== 'ADMIN' && t.trangThai !== 'KHOA' && (
                        <button className="nut nut-phu nut-nho" title="Cấp mật khẩu tạm (khách quên mật khẩu, không nhận được email)" onClick={() => void capMatKhauTam(t)}>🔑 Mật khẩu tạm</button>
                      )}
                      {t.vaiTro !== 'ADMIN' && (t.trangThai === 'KHOA'
                        ? <button className="nut nut-phu nut-nho" onClick={() => void doi(t.id, t.hoTen, false)}>Mở khoá</button>
                        : <button className="nut nut-nguy nut-nho" onClick={() => void doi(t.id, t.hoTen, true)}>Khoá</button>)}
                    </div>}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </>
  );
}
