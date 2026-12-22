import { Navigate, Outlet } from 'react-router-dom';
import { useApp } from '@/app/AppContext';
import type { VaiTro } from '@/shared/models';
import { DoiMatKhauBatBuocPage } from '../pages/DoiMatKhauBatBuocPage';
import { duongMacDinh } from '../duongDan';

/** Bảo vệ route theo vai trò. Đây chỉ là lớp giao diện; API vẫn phải kiểm tra JWT/Roles ở Backend. */
export function BaoVe({ vaiTro }: { vaiTro: VaiTro | VaiTro[] }) {
  const { phien } = useApp();
  if (!phien) return <Navigate to="/dang-nhap" replace />;
  if (phien.phaiDoiMatKhau) return <DoiMatKhauBatBuocPage />;
  const choPhep = Array.isArray(vaiTro) ? vaiTro.includes(phien.vaiTro) : phien.vaiTro === vaiTro;
  if (!choPhep) return <Navigate to={duongMacDinh(phien.vaiTro)} replace />;
  return <Outlet />;
}
