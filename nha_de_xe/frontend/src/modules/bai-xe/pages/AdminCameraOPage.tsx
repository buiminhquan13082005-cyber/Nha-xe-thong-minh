import { useEffect, useMemo, useRef, useState } from 'react';
import { useApp } from '@/app/AppContext';
import { ThongBao } from '@/shared/ui/ui';
import { useTaiDuLieu } from '@/shared/ui/useTaiDuLieu';
import type { KetQuaNhanDienO, KhungODo, OCamera, VungO, VungOLenh } from '../models';
import { ganTheoViTri } from '../utils/ganTuDong';

type Tin = { loai: 'loi' | 'ok' | 'tin'; noiDung: string } | null;
const phanTram = (v: number) => `${Math.round(v * 100)}%`;
const hop = (v: VungO) => ({ left: `${v.x * 100}%`, top: `${v.y * 100}%`, width: `${v.rong * 100}%`, height: `${v.cao * 100}%` });
const TEN_TT = { TRONG: 'Trống', CO_XE: 'Có xe' } as const;

/**
 * Camera ô đỗ khu ô tô (module 10, AI PKLot YOLOv8n). Admin tải ảnh camera giám sát của khu:
 *  1. AI khoanh các ô: xanh = trống, đỏ = có xe.
 *  2. Lần đầu: bấm từng khung rồi chọn ô (A01, A02...) để gán, hoặc "Gợi ý gán theo vị trí"; bấm "Lưu vị trí ô".
 *  3. Các lần sau: tải ảnh mới, bấm "Cập nhật trạng thái ô": ô nào AI thấy khác trạng thái đang lưu thì đổi (nguồn AI),
 *     sơ đồ từng ô và trang Tìm xe thấy ngay.
 */
export function AdminCameraOPage() {
  const { services } = useApp();
  const ch = useTaiDuLieu(() => services.baiXe.layCauHinh());
  const oFile = useRef<HTMLInputElement>(null);
  const [khuId, setKhuId] = useState(0);
  const [dsO, setDsO] = useState<OCamera[]>([]);
  const [anh, setAnh] = useState<File | null>(null);
  const [urlAnh, setUrlAnh] = useState<string | null>(null);
  const [kq, setKq] = useState<KetQuaNhanDienO | null>(null);
  const [chon, setChon] = useState<number | null>(null);
  /** Thay đổi chưa lưu: oId → vùng mới (null = bỏ vùng). */
  const [doi, setDoi] = useState<Map<number, VungO | null>>(new Map());
  const [dang, setDang] = useState(false);
  const [tin, setTin] = useState<Tin>(null);

  // Khu ô tô đang dùng có ô (AI PKLot học ô đỗ ô tô)
  const dsKhu = useMemo(() => {
    const d = ch.duLieu;
    if (!d) return [];
    const oTo = new Set(d.loaiXe.filter((l) => l.ten === 'O_TO').map((l) => l.id));
    return d.khu.filter((k) => k.dangDung && oTo.has(k.loaiXeId) && k.soO > 0);
  }, [ch.duLieu]);
  useEffect(() => { if (!khuId && dsKhu.length) setKhuId(dsKhu[0].id); }, [khuId, dsKhu]);

  useEffect(() => {
    if (!khuId) return;
    setKq(null); setChon(null); setDoi(new Map()); setTin(null);
    services.baiXe.layVungO(khuId).then(setDsO).catch((e: Error) => setTin({ loai: 'loi', noiDung: e.message }));
  }, [khuId, services.baiXe]);

  useEffect(() => () => { if (urlAnh) URL.revokeObjectURL(urlAnh); }, [urlAnh]);

  // Vùng đang hiển thị của mỗi ô = vùng đã lưu, đè bởi thay đổi chưa lưu
  const vungHienTai = useMemo(() => {
    const m = new Map<number, VungO | null>(dsO.map((o) => [o.oId, o.vung]));
    doi.forEach((v, id) => m.set(id, v));
    return m;
  }, [dsO, doi]);
  const soCoVung = [...vungHienTai.values()].filter(Boolean).length;
  const maO = useMemo(() => new Map(dsO.map((o) => [o.oId, o.maO])), [dsO]);
  const aiCuaO = useMemo(() => new Map((kq?.o ?? []).map((o) => [o.oId, o])), [kq]);

  async function chay(file: File, apDung: boolean) {
    if (!khuId) return;
    setDang(true); setTin(null);
    try {
      const r = await services.baiXe.nhanDienO(khuId, file, apDung);
      setKq(r); setChon(null);
      if (apDung) {
        setDsO(r.o);
        setTin({ loai: 'ok', noiDung: r.soODaCapNhat ? `Đã cập nhật ${r.soODaCapNhat} ô theo ảnh.` : 'Trạng thái các ô đã đúng với ảnh, không ô nào phải đổi.' });
      } else if (!r.khung.length) setTin({ loai: 'tin', noiDung: 'AI không thấy ô đỗ nào trong ảnh. Thử ảnh chụp từ trên cao, thấy rõ vạch ô.' });
    } catch (e) { setTin({ loai: 'loi', noiDung: (e as Error).message }); }
    finally { setDang(false); }
  }

  function chonAnh(f: File | undefined) {
    if (!f) return;
    setAnh(f);
    setUrlAnh(URL.createObjectURL(f));
    void chay(f, false);
  }

  function gan(oId: number, v: VungO | null) {
    setDoi((m) => {
      const moi = new Map(m);
      // một khung chỉ thuộc một ô: ô khác đang giữ đúng vùng này thì bỏ
      if (v) vungHienTai.forEach((cu, id) => { if (id !== oId && cu && trung(cu, v)) moi.set(id, null); });
      moi.set(oId, v);
      return moi;
    });
  }

  function goiYGan() {
    if (!kq) return;
    const chuaGan = dsO.filter((o) => !vungHienTai.get(o.oId));
    const khungTrong = kq.khung.filter((k) => ![...vungHienTai.values()].some((v) => v && trung(v, k)));
    const ds = ganTheoViTri(khungTrong, chuaGan);
    if (!ds.length) { setTin({ loai: 'tin', noiDung: 'Không còn ô hoặc khung nào chưa gán.' }); return; }
    setDoi((m) => { const moi = new Map(m); ds.forEach((g) => moi.set(g.oId, vungCua(g.khung))); return moi; });
    setTin({ loai: 'tin', noiDung: `Đã gợi ý ${ds.length} ô theo vị trí. Xem lại nhãn trên ảnh, sai thì bấm khung để sửa, rồi bấm "Lưu vị trí ô".` });
  }

  async function luu() {
    if (!doi.size) return;
    const ds: VungOLenh[] = [...doi].map(([oId, v]) => ({ oId, x: v?.x ?? null, y: v?.y ?? null, rong: v?.rong ?? null, cao: v?.cao ?? null }));
    setDang(true);
    try {
      const so = await services.baiXe.ganVungO(khuId, ds);
      setDsO(await services.baiXe.layVungO(khuId));
      setDoi(new Map());
      setTin({ loai: 'ok', noiDung: `Đã lưu vị trí ${so} ô.` });
      if (anh) {
        const r = await services.baiXe.nhanDienO(khuId, anh, false); // ghép lại với vùng vừa lưu
        setKq(r);
      }
    } catch (e) { setTin({ loai: 'loi', noiDung: (e as Error).message }); }
    finally { setDang(false); }
  }

  const khungChon = chon != null ? kq?.khung[chon] : undefined;
  const oCuaKhung = (k: KhungODo) => [...vungHienTai].find(([, v]) => v && trung(v, k))?.[0] ?? null;

  if (ch.loi) return <ThongBao loai="loi">{ch.loi}</ThongBao>;

  return (
    <div className="co-trang">
      <div className="tieu-de-trang">
        <div>
          <h1>Camera ô đỗ</h1>
          <p className="mo">AI PKLot (YOLOv8n) nhìn ảnh camera giám sát khu ô tô và báo từng ô trống / có xe.</p>
        </div>
        {dsKhu.length > 0 && (
          <label className="co-khu">Khu
            <select value={khuId} onChange={(e) => setKhuId(Number(e.target.value))}>
              {dsKhu.map((k) => <option key={k.id} value={k.id}>{k.ten}</option>)}
            </select>
          </label>
        )}
      </div>

      {!ch.dangTai && dsKhu.length === 0 && <ThongBao loai="tin">Chưa có khu ô tô nào có ô. Thêm ô ở trang Quản lý bãi trước.</ThongBao>}
      {tin && <ThongBao loai={tin.loai}>{tin.noiDung}</ThongBao>}

      {khuId > 0 && (
        <div className="co-luoi">
          <section className="the co-anh-the">
            <div className="hang-nut co-thanh">
              <button className="nut" disabled={dang} onClick={() => oFile.current?.click()}>{anh ? 'Chọn ảnh khác' : 'Tải ảnh camera'}</button>
              <button className="nut nut-phu" disabled={dang || !anh || !soCoVung || doi.size > 0} onClick={() => anh && void chay(anh, true)}
                title={doi.size ? 'Lưu vị trí ô trước' : !soCoVung ? 'Chưa ô nào được gán vị trí trên ảnh' : ''}>Cập nhật trạng thái ô</button>
              <input ref={oFile} type="file" accept="image/jpeg,image/png" hidden onChange={(e) => { chonAnh(e.target.files?.[0]); e.target.value = ''; }} />
              {dang && <span className="mo">AI đang xem ảnh…</span>}
            </div>

            {urlAnh ? (
              <div className="co-khung-anh">
                <img src={urlAnh} alt="Ảnh camera giám sát" />
                {/* vùng đã gán (nét đứt) */}
                {[...vungHienTai].map(([id, v]) => v && (
                  <div key={`v${id}`} className={`co-vung ${doi.has(id) ? 'moi' : ''}`} style={hop(v)}><span>{maO.get(id)}</span></div>
                ))}
                {/* khung AI */}
                {kq?.khung.map((k) => (
                  <button key={k.chiSo} type="button" style={hop(k)}
                    className={`co-hop ${k.coXe ? 'co-xe' : 'trong'} ${chon === k.chiSo ? 'dang-chon' : ''}`}
                    title={`${k.coXe ? 'Có xe' : 'Trống'} · ${phanTram(k.doTinCay)}`}
                    aria-label={`Khung ${k.chiSo + 1}: ${k.coXe ? 'có xe' : 'trống'}`}
                    onClick={() => setChon(k.chiSo === chon ? null : k.chiSo)} />
                ))}
              </div>
            ) : (
              <div className="co-trong-anh">
                <p>Tải ảnh chụp từ camera giám sát của khu (JPEG / PNG, nhìn từ trên cao, thấy rõ vạch ô).</p>
                <p className="mo">Ảnh chỉ dùng để AI xem, không lưu lại trên máy chủ.</p>
              </div>
            )}

            {kq && (
              <div className="co-chu-thich">
                <span><i className="co-mau trong" /> Trống: {kq.soKhungTrong}</span>
                <span><i className="co-mau co-xe" /> Có xe: {kq.soKhungCoXe}</span>
                <span><i className="co-mau vung" /> Vị trí ô đã gán: {soCoVung}/{dsO.length}</span>
              </div>
            )}
          </section>

          <aside className="co-ben">
            {khungChon ? (
              <div className="the co-gan">
                <h3>Khung {khungChon.chiSo + 1}</h3>
                <p className="mo">AI thấy: <b className={khungChon.coXe ? 'chu-loi' : ''}>{khungChon.coXe ? 'có xe' : 'trống'}</b> · {phanTram(khungChon.doTinCay)}</p>
                <label>Khung này là ô
                  <select value={oCuaKhung(khungChon) ?? ''} onChange={(e) => {
                    const id = Number(e.target.value);
                    const cu = oCuaKhung(khungChon);
                    if (!id) { if (cu) gan(cu, null); return; }
                    if (cu && cu !== id) gan(cu, null);
                    gan(id, vungCua(khungChon));
                  }}>
                    <option value="">Chưa gán</option>
                    {dsO.map((o) => <option key={o.oId} value={o.oId}>{o.maO}{vungHienTai.get(o.oId) ? ' (đã có vị trí)' : ''}</option>)}
                  </select>
                </label>
                <button className="nut nut-phu nut-nho" onClick={() => setChon(null)}>Xong</button>
              </div>
            ) : (
              <div className="the co-huong-dan">
                <h3>Cách dùng</h3>
                <ol>
                  <li>Tải ảnh camera. AI khoanh ô: <b className="co-chu-trong">xanh</b> trống, <b className="chu-loi">đỏ</b> có xe.</li>
                  <li>Lần đầu: bấm từng khung, chọn đó là ô nào (hoặc bấm gợi ý bên dưới), rồi <b>Lưu vị trí ô</b>.</li>
                  <li>Các lần sau chỉ cần tải ảnh mới và bấm <b>Cập nhật trạng thái ô</b>.</li>
                </ol>
              </div>
            )}

            <div className="hang-nut">
              <button className="nut nut-phu nut-nho" disabled={dang || !kq?.khung.length} onClick={goiYGan}>Gợi ý gán theo vị trí</button>
              <button className="nut nut-nho" disabled={dang || !doi.size} onClick={() => void luu()}>Lưu vị trí ô{doi.size ? ` (${doi.size})` : ''}</button>
              {doi.size > 0 && <button className="nut nut-phu nut-nho" disabled={dang} onClick={() => setDoi(new Map())}>Huỷ thay đổi</button>}
            </div>

            <div className="the co-ds">
              <h3>Ô của khu</h3>
              <ul>
                {dsO.map((o) => {
                  const ai = aiCuaO.get(o.oId);
                  const v = vungHienTai.get(o.oId);
                  return (
                    <li key={o.oId}>
                      <code>{o.maO}</code>
                      <span className={`nhan ${o.trangThai === 'CO_XE' ? 'nhan-loi' : 'nhan-ok'}`}>{TEN_TT[o.trangThai]}</span>
                      <span className="mo co-ai">
                        {!v ? 'chưa có vị trí' : ai?.trangThaiAi ? `AI: ${TEN_TT[ai.trangThaiAi]}${ai.daCapNhat ? ' · vừa đổi' : ''}` : kq ? 'AI không thấy ô' : 'có vị trí'}
                      </span>
                      {v && <button className="nut-x" title={`Bỏ vị trí ô ${o.maO}`} aria-label={`Bỏ vị trí ô ${o.maO}`} onClick={() => gan(o.oId, null)}>×</button>}
                    </li>
                  );
                })}
              </ul>
            </div>
          </aside>
        </div>
      )}
    </div>
  );
}

const vungCua = (k: VungO): VungO => ({ x: k.x, y: k.y, rong: k.rong, cao: k.cao });
/** Hai vùng gần như trùng nhau (lệch dưới 0,5 % ảnh): coi là cùng một khung. */
const trung = (a: VungO, b: VungO) =>
  Math.abs(a.x - b.x) < 0.005 && Math.abs(a.y - b.y) < 0.005 && Math.abs(a.rong - b.rong) < 0.005 && Math.abs(a.cao - b.cao) < 0.005;
