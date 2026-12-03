import { useState } from 'react';
import { ActivityIndicator, StyleSheet, Text, View } from 'react-native';
import { Stack, useLocalSearchParams } from 'expo-router';
import { DemNguocGiuCho } from '@/modules/tim-xe/components/KhuUi';
import { ChuThichO, LuoiOKhu, MAU_O } from '@/modules/tim-xe/components/LuoiOKhu';
import type { OTrenSoDo, TrangThaiOSoDo } from '@/modules/tim-xe/models';
import { demTrangThai, oCuaToi } from '@/modules/tim-xe/soDoO';
import { thongDiepLoi } from '@/shared/api/loiApi';
import { useAuth } from '@/shared/auth/AuthContext';
import { useNgheThongBao } from '@/shared/realtime/useNgheThongBao';
import { SoChay } from '@/shared/ui/chuyenDong';
import { kieuChung, ManHinh } from '@/shared/ui/ManHinh';
import { Nut, The, ThongBao } from '@/shared/ui/ui';
import { soId } from '@/shared/ui/useDichDen';
import { useTaiDuLieu } from '@/shared/ui/useTaiDuLieu';
import { dinhDangNgay } from '@/shared/utils/ngayGio';
import { bo, chu, khoang, mau } from '@/shared/theme';

const THE_DEM: { t: TrangThaiOSoDo; nhan: string; mauSo: string }[] = [
  { t: 'TRONG', nhan: 'Trống', mauSo: mau.ok },
  { t: 'DANG_DO', nhan: 'Đang đỗ', mauSo: mau.canh },
  { t: 'CO_XE', nhan: 'Có xe', mauSo: mau.loi },
];

/**
 * Sơ đồ TỪNG Ô của một khu ô tô (giống SoDoOKhuPage.tsx của web, phần người dùng).
 * Mở từ Sơ đồ chỗ trống (khu ô tô → "Xem từng ô"), từ Tìm xe, hoặc từ thông báo "Mời đỗ vào ô X" (hành động XEM_O_KHU).
 * Ba màu: Trống / Có xe / Đang đỗ (ô đang giữ cho xe vừa vào khu, nhấp nháy). Không hiện biển số.
 * Ô đang giữ cho xe của mình: viền xanh dương, đếm ngược và nút "Tôi đã đỗ ở ô X".
 * "Tôi đỗ ô khác…": chạm ô mình thật sự đỗ (sửa khi hệ thống đoán sai). Tự tải lại mỗi 5 giây và khi có thông báo.
 */
export default function SoDoOKhuScreen() {
  const { services } = useAuth();
  const khuId = soId(useLocalSearchParams<{ khuId: string }>().khuId);
  const ds = useTaiDuLieu(() => (khuId ? services.soDoO.laySoDoOKhu(khuId) : Promise.reject(new Error('Khu không hợp lệ.'))),
    [services, khuId], 5_000);
  useNgheThongBao((s) => { if (['O_DO', 'KHU', 'VAO', 'RA', 'DIEU_HUONG'].includes(s.loai)) void ds.taiNgam(); });

  const [dangKeo, setDangKeo] = useState(false);
  const [dangGui, setDangGui] = useState(false);
  const [tin, setTin] = useState<{ loai: 'ok' | 'loi'; noiDung: string } | null>(null);
  const [cheDoChon, setCheDoChon] = useState(false);
  const [chon, setChon] = useState<OTrenSoDo | null>(null);

  const sd = ds.duLieu;
  const dem = demTrangThai(sd?.o ?? []);
  const cuaToi = oCuaToi(sd?.o ?? []);

  async function daDo(oId: number) {
    if (dangGui) return;
    setDangGui(true); setTin(null);
    try {
      setTin({ loai: 'ok', noiDung: await services.soDoO.xacNhanDaDoO(oId) });
      setCheDoChon(false); setChon(null);
      await ds.taiNgam();
    } catch (e) { setTin({ loai: 'loi', noiDung: thongDiepLoi(e) }); }
    finally { setDangGui(false); }
  }

  async function keo() { setDangKeo(true); await ds.taiLai(); setDangKeo(false); }
  function thoiChon() { setCheDoChon(false); setChon(null); }

  return (
    <ManHinh vien={[]} dangKeo={dangKeo} onKeo={() => void keo()}>
      <Stack.Screen options={{ title: sd?.ten ?? 'Sơ đồ từng ô' }} />

      {cuaToi?.trangThai === 'DANG_DO' && sd && !cheDoChon && (
        <The style={s.theCuaToi}>
          <Text style={s.nhanNho}>MỜI ĐỖ VÀO Ô</Text>
          <Text style={s.maCuaToi} accessibilityLiveRegion="polite">{cuaToi.maO}</Text>
          <Text style={kieuChung.mo}>
            Giữ ô cho bạn còn {cuaToi.giuDenLuc ? <DemNguocGiuCho hetHanLuc={cuaToi.giuDenLuc} bayGio={sd.bayGio} /> : '…'}.
            {' '}Hết giờ chưa đỗ thì ô được trả lại cho xe khác.
          </Text>
          <Nut nhan={`Tôi đã đỗ ở ${cuaToi.maO}`} onPress={() => void daDo(cuaToi.id)} dangGui={dangGui} />
        </The>
      )}
      {cuaToi?.trangThai === 'CO_XE' && !cheDoChon && <ThongBao loai="tin">Xe của bạn đang ở ô {cuaToi.maO}.</ThongBao>}
      {tin && <ThongBao loai={tin.loai}>{tin.noiDung}</ThongBao>}
      {ds.loi && (
        <>
          <ThongBao loai="loi">{ds.loi}</ThongBao>
          {!sd && <Nut kieu="phu" nhan="Thử lại" onPress={() => void ds.taiLai()} />}
        </>
      )}

      {sd && (
        <View style={s.hangDem}>
          {THE_DEM.map((d) => (
            <View key={d.t} style={[s.dem, { borderColor: MAU_O[d.t].vien }]}>
              <SoChay gia={dem[d.t]} style={[s.demSo, { color: d.mauSo }]} />
              <Text style={kieuChung.moNho}>{d.nhan}</Text>
            </View>
          ))}
        </View>
      )}

      <ChuThichO />

      {ds.dangTai && !sd && <ActivityIndicator color={mau.chinh} style={{ paddingVertical: khoang.xl }} />}
      {sd && (sd.o.length > 0 ? (
        <>
          {cheDoChon && <ThongBao loai="tin">Chạm vào ô bạn đã đỗ xe.</ThongBao>}
          <View style={s.khungLuoi}>
            <LuoiOKhu o={sd.o} chonId={chon?.id} onChon={cheDoChon ? setChon : undefined} />
          </View>
          {cheDoChon ? (
            <View style={kieuChung.hangNut}>
              <Nut nhan={chon ? `Tôi đỗ ở ${chon.maO}` : 'Chọn một ô'} tat={!chon} dangGui={dangGui}
                onPress={() => chon && void daDo(chon.id)} style={kieuChung.nutGian} />
              <Nut kieu="phu" nhan="Thôi" onPress={thoiChon} tat={dangGui} style={kieuChung.nutGian} />
            </View>
          ) : (
            <Nut kieu="phu" nhan={cuaToi ? 'Tôi đỗ ô khác…' : 'Tôi đã đỗ trong khu này…'} onPress={() => { setTin(null); setCheDoChon(true); }} />
          )}
          <Text style={kieuChung.moNho}>Cập nhật {dinhDangNgay(sd.bayGio).split(' ')[1] ?? ''} · tự tải lại mỗi 5 giây</Text>
        </>
      ) : <ThongBao loai="tin">Khu này chưa có ô nào trên sơ đồ.</ThongBao>)}
    </ManHinh>
  );
}

const s = StyleSheet.create({
  theCuaToi: { gap: khoang.s, borderColor: mau.tin, borderWidth: 2, backgroundColor: mau.tinNen },
  nhanNho: { fontSize: chu.nho, fontWeight: '700', letterSpacing: 1, color: mau.tin },
  maCuaToi: { fontSize: 34, fontWeight: '800', color: mau.chu },
  hangDem: { flexDirection: 'row', gap: khoang.s },
  dem: { flex: 1, backgroundColor: mau.the, borderRadius: bo.vua, borderWidth: 1, borderLeftWidth: 5, paddingVertical: khoang.m, paddingHorizontal: khoang.m },
  demSo: { fontSize: 26, fontWeight: '800' },
  khungLuoi: { backgroundColor: mau.the, borderRadius: bo.lon, borderWidth: 1, borderColor: mau.vien, padding: khoang.s },
});
