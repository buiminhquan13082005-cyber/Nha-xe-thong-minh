import { useState, type FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { useApp } from '@/app/AppContext';

/** Trạng thái + kiểm tra + gửi của form đổi mật khẩu. Đổi xong máy chủ đóng phiên nên chuyển về trang đăng nhập. */
export function useDoiMatKhau(thongDiepXong = 'Đã đổi mật khẩu. Hãy đăng nhập lại.') {
  const { services } = useApp();
  const nav = useNavigate();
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
    try { await services.auth.doiMatKhau(cu, moi); services.phien.luu(null, thongDiepXong); nav('/dang-nhap'); }
    catch (er) { setLoi((er as Error).message); setBan(false); }
  }

  return { cu, setCu, moi, setMoi, xacNhan, setXacNhan, hien, setHien, loi, ban, dieuKien, gui, kieuO: hien ? 'text' : 'password' };
}
