// Chép và chỉnh từ nha_de_xe/frontend/src/modules/tim-xe/components/LuoiOKhu.tsx (+ lớp .o-* trong styles.css).
// Sửa màu / cách vẽ ở web thì nhớ sửa ở đây.
import { Fragment } from 'react';
import { Animated, Pressable, ScrollView, StyleSheet, Text, View } from 'react-native';
import Svg, { Circle, Path } from 'react-native-svg';
import { useVongLap } from '@/shared/ui/chuyenDong';
import { bo, chu, khoang, mau } from '@/shared/theme';
import type { OTrenSoDo, TrangThaiOSoDo } from '../models';
import { TEN_TRANG_THAI_O } from '../models';
import { chiaHang, chonDuocO, coLanSauHang, soCot } from '../soDoO';

/** Màu 3 trạng thái, khác nhau cả độ sáng (không chỉ màu), kèm chữ + hình xe để người mù màu vẫn phân biệt. */
export const MAU_O: Record<TrangThaiOSoDo, { nen: string; vien: string; chu: string }> = {
  TRONG: { nen: mau.okNen, vien: mau.ok, chu: mau.ok },
  CO_XE: { nen: mau.loiNen, vien: mau.loi, chu: mau.loi },
  DANG_DO: { nen: '#f2b544', vien: mau.canh, chu: '#3d2a05' },
};

const RONG_O = 58;
const CAO_O = 78;
const KHE = 6;

function HinhXe({ mauNet }: { mauNet: string }) {
  return (
    <Svg width={26} height={17} viewBox="0 0 34 22">
      <Path d="M3 15v-4l4-2 4-6h12l4 6 4 2v4z" fill="none" stroke={mauNet} strokeWidth={2} strokeLinejoin="round" />
      <Circle cx={9} cy={16} r={3} fill="none" stroke={mauNet} strokeWidth={2} />
      <Circle cx={25} cy={16} r={3} fill="none" stroke={mauNet} strokeWidth={2} />
    </Svg>
  );
}

const nhanO = (x: OTrenSoDo) => (x.cuaToi && x.trangThai === 'DANG_DO' ? 'Ô của bạn' : x.cuaToi ? 'Xe của bạn' : TEN_TRANG_THAI_O[x.trangThai]);

/**
 * Lưới ô của một khu ô tô: Trống xanh, Có xe đỏ + hình xe, Đang đỗ vàng NHẤP NHÁY. Ô của người đang xem viền xanh dương.
 * Làn xe vẽ giữa từng cặp hàng. Lưới rộng hơn màn hình thì vuốt ngang.
 * onChon (tuỳ chọn): chạm ô để chọn "tôi đỗ ở ô này"; ô đang giữ cho xe khác không chạm được.
 */
export function LuoiOKhu({ o, chonId, onChon }: { o: OTrenSoDo[]; chonId?: number | null; onChon?: (x: OTrenSoDo) => void }) {
  const hang = chiaHang(o);
  const cot = Math.max(1, soCot(o));
  const coDangDo = o.some((x) => x.trangThai === 'DANG_DO');
  const { v } = useVongLap(1200, { bat: coDangDo });
  const nhapNhay = v.interpolate({ inputRange: [0, 0.5, 1], outputRange: [1, 0.5, 1] });
  const rong = cot * RONG_O + (cot - 1) * KHE;

  return (
    <ScrollView horizontal showsHorizontalScrollIndicator contentContainerStyle={{ paddingVertical: 4, paddingHorizontal: 4 }}>
      <View style={{ width: rong, gap: KHE }}>
        {hang.map((dong, i) => (
          <Fragment key={dong[0]?.hang ?? i}>
            <View style={{ height: CAO_O }}>
              {dong.map((x) => {
                const m = MAU_O[x.trangThai];
                const nhan = nhanO(x);
                const duocChon = !!onChon && chonDuocO(x);
                const dangChon = chonId === x.id;
                const than = (
                  <>
                    <Text style={[s.ma, { color: m.chu }]}>{x.maO}</Text>
                    {x.trangThai === 'CO_XE' && <HinhXe mauNet={m.chu} />}
                    <Text style={[s.nhan, { color: m.chu }]} numberOfLines={2}>{nhan}</Text>
                  </>
                );
                const kieu = [s.o, { backgroundColor: m.nen, borderColor: m.vien }, x.cuaToi && s.cuaToi, dangChon && s.dangChon];
                return (
                  <Pressable key={x.id} disabled={!duocChon} onPress={() => onChon?.(x)}
                    accessibilityRole={duocChon ? 'button' : 'image'}
                    accessibilityLabel={`Ô ${x.maO}: ${nhan}${dangChon ? ', đang chọn' : ''}`}
                    accessibilityState={duocChon ? { selected: dangChon } : undefined}
                    style={({ pressed }) => [s.viTri, { left: (x.cot - 1) * (RONG_O + KHE) }, pressed && { opacity: 0.7 }]}>
                    {x.trangThai === 'DANG_DO'
                      ? <Animated.View style={[...kieu, { opacity: nhapNhay }]}>{than}</Animated.View>
                      : <View style={kieu}>{than}</View>}
                  </Pressable>
                );
              })}
            </View>
            {coLanSauHang(i, hang.length) && (
              <View style={s.lan} accessible={false}><Text style={s.lanChu}>LÀN XE</Text></View>
            )}
          </Fragment>
        ))}
      </View>
    </ScrollView>
  );
}

/** Chú thích màu dưới lưới. */
export function ChuThichO() {
  return (
    <View style={s.chuThich}>
      {(['TRONG', 'CO_XE', 'DANG_DO'] as const).map((t) => (
        <View key={t} style={s.chuThichMuc}>
          <View style={[s.oMau, { backgroundColor: MAU_O[t].nen, borderColor: MAU_O[t].vien }]} />
          <Text style={s.chuThichChu}>{t === 'DANG_DO' ? 'Đang đỗ (nhấp nháy, giữ tối đa 5 phút)' : TEN_TRANG_THAI_O[t]}</Text>
        </View>
      ))}
      <View style={s.chuThichMuc}>
        <View style={[s.oMau, s.cuaToi, { backgroundColor: mau.the, borderColor: mau.vien }]} />
        <Text style={s.chuThichChu}>Ô của bạn</Text>
      </View>
    </View>
  );
}

const s = StyleSheet.create({
  viTri: { position: 'absolute', top: 0, width: RONG_O, height: CAO_O },
  o: {
    flex: 1, borderRadius: 8, borderWidth: 2,
    paddingVertical: 6, paddingHorizontal: 2, alignItems: 'center', justifyContent: 'space-between',
  },
  // web dùng outline 3px xanh dương; RN không có outline nên viền dày hơn
  cuaToi: { borderColor: mau.tin, borderWidth: 4 },
  dangChon: { borderColor: mau.chu, borderWidth: 4, borderStyle: 'dashed' },
  ma: { fontWeight: '700', fontSize: 14 },
  nhan: { fontSize: 10, fontWeight: '600', textAlign: 'center', lineHeight: 12 },
  lan: {
    height: 34, borderRadius: 8, backgroundColor: mau.the2, borderTopWidth: 2, borderBottomWidth: 2, borderColor: mau.vien,
    borderStyle: 'dashed', alignItems: 'center', justifyContent: 'center',
  },
  lanChu: { color: mau.chuGoiY, fontSize: 11, letterSpacing: 3, fontWeight: '600' },
  chuThich: { flexDirection: 'row', flexWrap: 'wrap', columnGap: khoang.l, rowGap: 6 },
  chuThichMuc: { flexDirection: 'row', alignItems: 'center', gap: 6 },
  chuThichChu: { fontSize: chu.nho, color: mau.mo },
  oMau: { width: 18, height: 18, borderRadius: bo.nho - 2, borderWidth: 2 },
});
