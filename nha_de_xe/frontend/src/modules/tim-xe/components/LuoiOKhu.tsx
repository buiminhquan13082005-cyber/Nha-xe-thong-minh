import { Fragment } from 'react';
import type { OTrenSoDo } from '../models';
import { TEN_TRANG_THAI_O } from '../models';
import { chiaHang, chonDuocO, coLanSauHang, soCot } from '../soDoO';

/** Hình xe ô tô nhỏ trong ô Có xe (để không chỉ dựa vào màu: người mù màu vẫn phân biệt được). */
function HinhXe() {
  return (
    <svg className="o-hinh-xe" viewBox="0 0 34 22" aria-hidden="true">
      <path d="M3 15v-4l4-2 4-6h12l4 6 4 2v4z" /><circle cx="9" cy="16" r="3" /><circle cx="25" cy="16" r="3" />
    </svg>
  );
}

/**
 * Lưới ô của một khu ô tô: mỗi ô một màu theo trạng thái (Trống xanh, Có xe đỏ + hình xe, Đang đỗ vàng nhấp nháy).
 * Ô của người đang xem có viền xanh dương và nhãn "Ô của bạn". Làn xe vẽ giữa từng cặp hàng.
 * Chỉ trình bày, không gọi API.
 * onChon (tuỳ chọn): bấm ô để chọn "tôi đỗ ở ô này"; ô đang giữ cho xe khác không bấm được.
 */
export function LuoiOKhu({ o, gonGang = false, chonId, onChon }: {
  o: OTrenSoDo[]; gonGang?: boolean; chonId?: number | null; onChon?: (x: OTrenSoDo) => void;
}) {
  const hang = chiaHang(o);
  const cot = Math.max(1, soCot(o));
  return (
    <div className={`luoi-o ${gonGang ? 'luoi-o-gon' : ''}`} style={{ ['--so-cot' as string]: cot }}>
      {hang.map((dong, i) => (
        <Fragment key={dong[0]?.hang ?? i}>
          <div className="luoi-o-hang">
            {dong.map((x) => {
              const nhan = x.cuaToi && x.trangThai === 'DANG_DO' ? 'Ô của bạn' : x.cuaToi ? 'Xe của bạn' : TEN_TRANG_THAI_O[x.trangThai];
              const lop = `o-do o-${x.trangThai} ${x.cuaToi ? 'o-cua-toi' : ''} ${chonId === x.id ? 'o-dang-chon' : ''}`;
              const than = (
                <>
                  <span className="o-ma">{x.maO}</span>
                  {x.trangThai === 'CO_XE' && <HinhXe />}
                  <span className="o-nhan">{nhan}</span>
                </>
              );
              return onChon && chonDuocO(x) ? (
                <button key={x.id} type="button" className={`${lop} o-chon-duoc`} style={{ gridColumn: x.cot }}
                        aria-pressed={chonId === x.id} aria-label={`Ô ${x.maO}: ${nhan}`} title={`Chọn ${x.maO}`} onClick={() => onChon(x)}>
                  {than}
                </button>
              ) : (
                <div key={x.id} className={lop} style={{ gridColumn: x.cot }}
                     role="img" aria-label={`Ô ${x.maO}: ${nhan}`} title={`${x.maO}: ${nhan}`}>
                  {than}
                </div>
              );
            })}
          </div>
          {coLanSauHang(i, hang.length) && <div className="luoi-o-lan" aria-hidden="true"><span>LÀN XE</span></div>}
        </Fragment>
      ))}
    </div>
  );
}

/** Chú thích màu (dùng chung cho trang web và màn điện thoại). */
export function ChuThichO() {
  return (
    <div className="chu-thich-o">
      <span><i className="o-mau o-TRONG" /> Trống</span>
      <span><i className="o-mau o-CO_XE" /> Có xe</span>
      <span><i className="o-mau o-DANG_DO o-mau-tinh" /> Đang đỗ (nhấp nháy, giữ tối đa 5 phút)</span>
      <span><i className="o-mau o-cua-toi" /> Ô của bạn</span>
    </div>
  );
}
