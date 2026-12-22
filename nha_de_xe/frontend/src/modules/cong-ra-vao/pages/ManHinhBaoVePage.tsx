import { useEffect, useMemo, useRef, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useApp } from '@/app/AppContext';
import { TrinhPhatCamera } from '@/shared/camera/TrinhPhatCamera';
import { useTaiDuLieu } from '@/shared/ui/useTaiDuLieu';
import { hienThiBienSo, tenLoaiXe } from '@/shared/utils/format';
import type { CameraBai, TrangThaiCameraRuntime, TrangThaiKetNoiCamera, VaiTroCamera } from '@/modules/bai-xe/models';
import { TEN_TRANG_THAI_KET_NOI } from '@/modules/bai-xe/models';
import type { DuLieuCameraBaoVe, SoDoBaoVe, XeBaoVe } from '@/modules/bai-xe/services/baiXeService';

interface ThietBiVideo { id: string; ten: string }

const TEN_VAI_TRO: Record<VaiTroCamera, string> = {
  KHU_VAO: 'HƯỚNG VÀO KHU',
  KHU_RA: 'HƯỚNG RA KHỎI KHU',
  LOI_VAO_KHU: 'LỐI VÀO KHU',
  GIAM_SAT: 'GIÁM SÁT',
};

/**
 * Màn hình riêng cho bảo vệ: không dùng Layout quản trị thông thường để tận dụng toàn bộ màn hình.
 * - Camera IP/RTSP/NVR được phát trực tiếp qua Camera Gateway (WebRTC → tự động fallback MJPEG).
 * - Trạng thái kết nối (Trực tuyến / Lỗi kết nối / Mất kết nối / Tạm tắt) và kết quả AI đồng thời được đồng bộ qua SignalR + polling.
 */
export function ManHinhBaoVePage() {
  const { services, phien, dangXuat } = useApp();
  const nav = useNavigate();
  const root = useRef<HTMLDivElement>(null);
  const cauHinh = useTaiDuLieu<DuLieuCameraBaoVe>(() => services.baiXe.layCauHinhBaoVe(), [], 30_000);
  const soDo = useTaiDuLieu<SoDoBaoVe>(() => services.baiXe.laySoDoBaoVe(), [], 5_000);
  const trangThaiPoll = useTaiDuLieu<TrangThaiCameraRuntime[]>(() => services.baiXe.layTrangThaiCamera(), [], 10_000);
  const [realtimeCam, setRealtimeCam] = useState<Record<number, TrangThaiCameraRuntime>>({});
  const [thietBi, setThietBi] = useState<ThietBiVideo[]>([]);
  const [loiWebcam, setLoiWebcam] = useState('');
  const [gio, setGio] = useState(new Date());
  const [cameraPhongTo, setCameraPhongTo] = useState<number | null>(null);
  const [toanManHinh, setToanManHinh] = useState(false);

  useEffect(() => {
    const id = window.setInterval(() => setGio(new Date()), 1_000);
    return () => window.clearInterval(id);
  }, []);

  useEffect(() => {
    void lietKeThietBi().then(setThietBi).catch(() => setThietBi([]));
    const doi = () => setToanManHinh(!!document.fullscreenElement);
    document.addEventListener('fullscreenchange', doi);
    return () => document.removeEventListener('fullscreenchange', doi);
  }, []);

  // Đồng bộ trạng thái kết nối & AI camera theo thời gian thực qua SignalR
  useEffect(() => {
    return services.thoiGianThuc.ngheCamera((ev) => {
      setRealtimeCam((cu) => ({
        ...cu,
        [ev.cameraId]: {
          cameraId: ev.cameraId,
          khuId: ev.khuId,
          ten: ev.ten,
          vaiTro: ev.vaiTro as VaiTroCamera,
          dangBat: ev.dangBat,
          trangThaiKetNoi: ev.trangThaiKetNoi,
          loiKetNoi: ev.loiKetNoi,
          ketNoiCuoiLuc: ev.ketNoiCuoiLuc,
          kiemTraCuoiLuc: ev.kiemTraCuoiLuc,
          soLoiLienTiep: ev.soLoiLienTiep,
          aiKetQuaCuoi: ev.aiKetQuaCuoi,
          aiLuc: ev.aiLuc,
          aiMs: ev.aiMs,
        },
      }));
    });
  }, [services]);

  const trangThaiTheoId = useMemo(() => {
    const map: Record<number, TrangThaiCameraRuntime> = {};
    for (const item of trangThaiPoll.duLieu ?? []) map[item.cameraId] = item;
    for (const [k, v] of Object.entries(realtimeCam)) map[Number(k)] = v;
    return map;
  }, [trangThaiPoll.duLieu, realtimeCam]);

  const cameras = cauHinh.duLieu?.camera ?? [];
  const khu = cauHinh.duLieu?.khu ?? [];
  const nhomCamera = useMemo(() => {
    const nhom: { khu: DuLieuCameraBaoVe['khu'][number] | null; camera: CameraBai[] }[] = khu
      .map((k) => ({ khu: k, camera: cameras.filter((c) => c.khuId === k.id) }))
      .filter((x) => x.camera.length > 0);
    const idKhu = new Set(khu.map((k) => k.id));
    const roi = cameras.filter((c) => !idKhu.has(c.khuId));
    if (roi.length) nhom.push({ khu: null, camera: roi });
    return nhom;
  }, [khu, cameras]);

  const dsXe: XeBaoVe[] = soDo.duLieu?.xeTrongBai ?? [];
  const tongXe = soDo.duLieu?.xeTrongBai.length ?? 0;
  const chuaDinhVi = soDo.duLieu?.xeChuaDinhVi ?? [];
  const soCameraBat = cameras.filter((c) => c.dangBat).length;

  const trangThaiCua = (c: CameraBai): TrangThaiKetNoiCamera =>
    !c.dangBat ? 'TAM_TAT' : (trangThaiTheoId[c.id]?.trangThaiKetNoi ?? c.trangThaiKetNoi ?? 'CHUA_KIEM_TRA');

  const cameraLoi = cameras.filter((c) => c.dangBat && (trangThaiCua(c) === 'MAT_KET_NOI' || trangThaiCua(c) === 'LOI_KET_NOI'));
  const soTrucTuyen = cameras.filter((c) => c.dangBat && trangThaiCua(c) === 'TRUC_TUYEN').length;

  async function xinQuyenWebcam() {
    setLoiWebcam('');
    try {
      if (!navigator.mediaDevices?.getUserMedia) throw new Error('Trình duyệt không hỗ trợ camera. Hãy mở bằng localhost hoặc HTTPS.');
      const stream = await navigator.mediaDevices.getUserMedia({ video: true, audio: false });
      stream.getTracks().forEach((t) => t.stop());
      setThietBi(await lietKeThietBi());
    } catch (e) {
      setLoiWebcam((e as Error).message || 'Không thể truy cập webcam.');
    }
  }

  async function doiToanManHinh() {
    try {
      if (document.fullscreenElement) await document.exitFullscreen();
      else if (root.current?.requestFullscreen) await root.current.requestFullscreen();
    } catch (e) {
      setLoiWebcam(`Không thể bật toàn màn hình: ${(e as Error).message}`);
    }
  }

  async function thoat() {
    try { await services.auth.dangXuat(); } finally { dangXuat(); nav('/dang-nhap'); }
  }

  const token = phien?.token ?? services.phien.layToken();

  return (
    <main className="bv-man-hinh" ref={root}>
      <header className="bv-thanh-tren">
        <div className="bv-nhan-dien-he-thong">
          <div className="bv-logo">NX</div>
          <div>
            <div className="bv-tieu-de-he-thong">TRUNG TÂM GIÁM SÁT NHÀ XE</div>
            <div className="bv-phu-de">Màn hình bảo vệ · {phien?.hoTen ?? 'Nhân viên trực'}</div>
          </div>
        </div>
        <div className="bv-thanh-cong-cu">
          <div className="bv-dong-ho"><span className="bv-cham-song" />{gio.toLocaleTimeString('vi-VN')} <small>{gio.toLocaleDateString('vi-VN')}</small></div>
          <button type="button" className="bv-nut" onClick={() => { void cauHinh.taiLai(); void soDo.taiLai(); void trangThaiPoll.taiLai(); }}>↻ Làm mới dữ liệu</button>
          <button type="button" className="bv-nut" onClick={() => void xinQuyenWebcam()}>▣ Cho phép webcam</button>
          <button type="button" className="bv-nut bv-nut-noi-bat" onClick={() => void doiToanManHinh()}>{toanManHinh ? 'Thu nhỏ ⤢' : 'Toàn màn hình ⛶'}</button>
          {phien?.vaiTro === 'ADMIN' ? <button type="button" className="bv-nut bv-nut-thoat" onClick={() => nav('/admin/cong/vao')}>Màn hình nghiệp vụ</button> : <button type="button" className="bv-nut" onClick={() => nav('/bao-ve/tai-khoan')}>Tài khoản bảo vệ</button>}
          <button type="button" className="bv-nut bv-nut-thoat" onClick={() => void thoat()}>Đăng xuất</button>
        </div>
      </header>

      <section className="bv-thong-ke">
        <div className="bv-chi-so">
          <span>CAMERA TRỰC TUYẾN</span>
          <strong>{soTrucTuyen} / {soCameraBat}</strong>
          <small>{cameras.length} camera đã cấu hình</small>
        </div>
        <div className={`bv-chi-so ${cameraLoi.length ? 'bv-can-chu-y' : ''}`}>
          <span>CAMERA LỖI / MẤT KẾT NỐI</span>
          <strong>{cameraLoi.length}</strong>
          <small>{cameraLoi.length ? 'Cần kiểm tra kết nối nguồn IP/RTSP' : 'Mọi camera đang ổn định'}</small>
        </div>
        <div className="bv-chi-so">
          <span>XE ĐANG TRONG BÃI</span>
          <strong>{tongXe}</strong>
          <small>{khu.filter((k) => k.dangDung).length} khu đang sử dụng</small>
        </div>
        <div className={`bv-chi-so ${chuaDinhVi.length ? 'bv-can-chu-y' : ''}`}>
          <span>XE CHƯA ĐỊNH VỊ</span>
          <strong>{chuaDinhVi.length}</strong>
          <small>{chuaDinhVi.length ? 'Camera khu chưa ghi nhận được vị trí' : 'Không có xe tồn đọng'}</small>
        </div>
      </section>

      {(cauHinh.loi || soDo.loi || loiWebcam) && (
        <div className="bv-loi">{cauHinh.loi || soDo.loi || loiWebcam}</div>
      )}

      {cameraLoi.length > 0 && (
        <section className="bv-canh-bao-camera" role="alert">
          <strong>Cảnh báo kết nối camera ({cameraLoi.length})</strong>
          <div className="bv-danh-sach-loi-cam">
            {cameraLoi.map((c) => {
              const rt = trangThaiTheoId[c.id];
              const tt = trangThaiCua(c);
              return (
                <div className="bv-chip-loi-cam" key={c.id}>
                  <b>{c.ten}</b>
                  <span>{TEN_TRANG_THAI_KET_NOI[tt]}{rt?.soLoiLienTiep ? ` (${rt.soLoiLienTiep} lần)` : ''}</span>
                  <small>{rt?.loiKetNoi ?? c.loiKetNoi ?? 'Không nhận được khung hình'}</small>
                </div>
              );
            })}
          </div>
        </section>
      )}

      <section className="bv-khoi-camera">
        <div className="bv-muc-tieu-de">
          <div><h1>Giám sát camera toàn bãi</h1><p>Phát luồng IP/RTSP/NVR qua gateway WebRTC/MJPEG và nhận diện AI đồng thời trên tất cả camera.</p></div>
          <div className="bv-chu-thich">
            <span><i className="bv-dot bv-dot-on" /> Trực tuyến</span>
            <span><i className="bv-dot bv-dot-warn" /> Lỗi kết nối</span>
            <span><i className="bv-dot bv-dot-err" /> Mất kết nối</span>
            <span><i className="bv-dot bv-dot-off" /> Tạm tắt</span>
          </div>
        </div>

        {cauHinh.dangTai && !cauHinh.duLieu && <div className="bv-trong">Đang tải danh sách camera…</div>}
        {cauHinh.duLieu && cameras.length === 0 && (
          <div className="bv-trong">
            <strong>Chưa có camera được cấu hình.</strong>
            <span>Vào Quản lý bãi → Camera để khai báo camera IP/RTSP/NVR và gắn vào từng khu.</span>
            {phien?.vaiTro === 'ADMIN' && <Link to="/admin/quan-ly-bai" className="bv-lien-ket">Mở cấu hình camera</Link>}
          </div>
        )}

        {nhomCamera.map(({ khu: k, camera: ds }) => {
          const tenKhu = k?.ten ?? 'Camera chưa gắn khu';
          const soLieu = k ? soDo.duLieu?.khu.find((x) => x.id === k.id) : undefined;
          const xeCuaKhu = k ? dsXe.filter((x) => x.khuId === k.id) : [];
          return (
            <section className="bv-nhom-khu" key={k?.id ?? 'khong-khu'}>
              <header className="bv-dau-khu">
                <div><span className="bv-ma-khu">KHU VỰC</span><h2>{tenKhu}</h2><small>{ds.length} camera · {ds.filter((c) => c.dangBat).length} đang bật</small></div>
                <div className="bv-so-xe-khu"><strong>{soLieu?.soXe ?? xeCuaKhu.length}</strong><span>xe được ghi nhận trong khu</span></div>
                {k && <div className="bv-suc-chua"><span>Sức chứa</span><b>{k.sucChua}</b></div>}
              </header>
              <div className={`bv-luoi-camera ${cameraPhongTo && ds.some((c) => c.id === cameraPhongTo) ? 'bv-co-camera-phong-to' : ''}`}>
                {ds.map((camera) => (
                  <CameraBaoVeThe
                    key={camera.id}
                    camera={camera}
                    runtime={trangThaiTheoId[camera.id]}
                    tenKhu={tenKhu}
                    thietBi={thietBi}
                    token={token}
                    phongTo={cameraPhongTo === camera.id}
                    onPhongTo={() => setCameraPhongTo((id) => id === camera.id ? null : camera.id)}
                  />
                ))}
              </div>
              {k && (
                <div className="bv-xe-trong-khu">
                  <div className="bv-xe-trong-khu-dau"><strong>Xe đang được ghi nhận tại {tenKhu}</strong><span>{xeCuaKhu.length} xe</span></div>
                  {xeCuaKhu.length ? (
                    <div className="bv-danh-sach-xe">
                      {xeCuaKhu.map((x) => (
                        <div className="bv-xe-chip" key={x.luotGuiId}>
                          <b>{hienThiBienSo(x.bienSo)}</b>
                          <span>{tenLoaiXe(x.loaiXe)}</span>
                          <small>{x.maO ? `Ô ${x.maO}` : 'Chưa xác định ô'}</small>
                        </div>
                      ))}
                    </div>
                  ) : <p className="bv-khong-co-xe">Chưa có lượt gửi nào được ghi nhận tại khu này.</p>}
                </div>
              )}
            </section>
          );
        })}
      </section>

      <section className="bv-giai-thich">
        <div className="bv-giai-thich-icon">◎</div>
        <div>
          <strong>Hệ thống kết nối camera &amp; nhận diện AI đồng thời như thế nào?</strong>
          <p>Các camera IP / RTSP / NVR được kết nối qua gateway <b>go2rtc</b> (phát WebRTC độ trễ thấp và tự động dự phòng MJPEG qua <code>/api/camera-gateway</code> có xác thực JWT). Backend chạy worker AI đồng thời trên tất cả camera đang bật: camera <b>Hướng vào / Hướng ra khu</b> đọc biển số bằng Model A + PaddleOCR, camera <b>Giám sát ô đỗ</b> nhận diện ô trống bằng PKLot. Trạng thái mất kết nối / lỗi kết nối được đồng bộ tức thời qua SignalR và lưu trong CSDL.</p>
          {phien?.vaiTro === 'ADMIN' && <div className="bv-lien-ket-nghiep-vu"><Link to="/admin/camera-khu">Mở màn hình xử lý AI camera khu →</Link><Link to="/admin/bai-xe">Danh sách xe và vị trí hiện tại →</Link><Link to="/admin/quan-ly-bai">Cấu hình khu và camera →</Link></div>}
        </div>
      </section>

      {chuaDinhVi.length > 0 && (
        <section className="bv-chua-dinh-vi">
          <div><strong>Xe đang trong bãi nhưng chưa xác định được khu</strong><span>{chuaDinhVi.length} trường hợp cần kiểm tra</span></div>
          <div className="bv-danh-sach-xe">
            {chuaDinhVi.map((x) => <div className="bv-xe-chip bv-xe-chip-canh" key={x.luotGuiId}><b>{hienThiBienSo(x.bienSo)}</b><span>{x.tenChuXe}</span><small>Chưa có khu ghi nhận</small></div>)}
          </div>
          {phien?.vaiTro === 'ADMIN' && <Link to="/admin/bai-xe" className="bv-lien-ket">Mở danh sách xe trong bãi để xử lý →</Link>}
        </section>
      )}

      <footer className="bv-chan-trang">NHÀ XE THÔNG MINH · MÀN HÌNH DÀNH CHO BẢO VỆ · ĐỒNG BỘ SIGNALR &amp; CẬP NHẬT TỰ ĐỘNG</footer>
    </main>
  );
}

function CameraBaoVeThe({
  camera,
  runtime,
  tenKhu,
  thietBi,
  token,
  phongTo,
  onPhongTo,
}: {
  camera: CameraBai;
  runtime?: TrangThaiCameraRuntime;
  tenKhu: string;
  thietBi: ThietBiVideo[];
  token: string | null;
  phongTo: boolean;
  onPhongTo: () => void;
}) {
  const [thietBiId, setThietBiId] = useState('');
  const [loiClient, setLoiClient] = useState<string | null>(null);

  const trangThai: TrangThaiKetNoiCamera = !camera.dangBat
    ? 'TAM_TAT'
    : (runtime?.trangThaiKetNoi ?? camera.trangThaiKetNoi ?? 'CHUA_KIEM_TRA');
  const loiHien = runtime?.loiKetNoi ?? camera.loiKetNoi ?? loiClient;

  const dotClass = trangThai === 'TRUC_TUYEN'
    ? 'bv-dot-on'
    : trangThai === 'MAT_KET_NOI'
      ? 'bv-dot-err'
      : trangThai === 'LOI_KET_NOI'
        ? 'bv-dot-warn'
        : trangThai === 'CHUA_KIEM_TRA'
          ? 'bv-dot-canh'
          : 'bv-dot-off';

  return (
    <article className={`bv-the-camera ${!camera.dangBat ? 'bv-camera-tat' : ''} ${trangThai === 'MAT_KET_NOI' ? 'bv-camera-mat-ket-noi' : ''} ${phongTo ? 'bv-camera-phong-to' : ''}`}>
      <header className="bv-camera-dau">
        <div className="bv-camera-ten">
          <i className={`bv-dot ${dotClass}`} title={TEN_TRANG_THAI_KET_NOI[trangThai]} />
          <div>
            <strong>{camera.ten}</strong>
            <small>{tenKhu} · #{camera.id} · {TEN_TRANG_THAI_KET_NOI[trangThai]}</small>
          </div>
        </div>
        <span className="bv-camera-vai-tro">{TEN_VAI_TRO[camera.vaiTro]}</span>
      </header>
      <div className="bv-khung-feed">
        {!camera.dangBat ? (
          <div className="bv-feed-placeholder"><b>CAMERA ĐANG TẮT</b><span>Bật camera trong Quản lý bãi để hiển thị.</span></div>
        ) : thietBiId ? (
          <WebcamFeed deviceId={thietBiId} />
        ) : (
          <TrinhPhatCamera cameraId={camera.id} nguonAnh={camera.nguonAnh} token={token} onLoi={setLoiClient} />
        )}
        <span className="bv-feed-overlay">CAM {String(camera.id).padStart(2, '0')} · {TEN_VAI_TRO[camera.vaiTro]}</span>
        <button className="bv-phong-to" onClick={onPhongTo}>{phongTo ? 'Thu nhỏ' : 'Phóng to'} ⛶</button>
      </div>
      {(loiHien || runtime?.aiKetQuaCuoi) && (
        <div className="bv-camera-thong-tin-them">
          {loiHien && <div className="bv-camera-loi" title={loiHien}>⚠ {loiHien}</div>}
          {runtime?.aiKetQuaCuoi && (
            <div className="bv-camera-ai">
              AI: {runtime.aiKetQuaCuoi}{runtime.aiMs != null ? ` (${runtime.aiMs} ms)` : ''}
            </div>
          )}
        </div>
      )}
      <footer className="bv-camera-chan">
        <label>Đầu vào hình ảnh
          <select value={thietBiId} onChange={(e) => setThietBiId(e.target.value)}>
            <option value="">Nguồn đã cấu hình</option>
            {thietBi.map((t) => <option key={t.id} value={t.id}>{t.ten}</option>)}
          </select>
        </label>
        <small title={camera.nguonAnh}>Nguồn: {tomTatNguon(camera.nguonAnh)}</small>
      </footer>
    </article>
  );
}

function WebcamFeed({ deviceId }: { deviceId: string }) {
  const video = useRef<HTMLVideoElement>(null);
  const [loi, setLoi] = useState('');
  useEffect(() => {
    let huy = false;
    let stream: MediaStream | null = null;
    setLoi('');
    navigator.mediaDevices.getUserMedia({ video: { deviceId: { exact: deviceId }, width: { ideal: 1280 }, height: { ideal: 720 } }, audio: false })
      .then(async (s) => {
        if (huy) { s.getTracks().forEach((t) => t.stop()); return; }
        stream = s;
        if (video.current) { video.current.srcObject = s; await video.current.play(); }
      })
      .catch((e: Error) => { if (!huy) setLoi(e.name === 'NotAllowedError' ? 'Chưa được cấp quyền webcam.' : e.message); });
    return () => {
      huy = true;
      stream?.getTracks().forEach((t) => t.stop());
      if (video.current) video.current.srcObject = null;
    };
  }, [deviceId]);
  if (loi) return <div className="bv-feed-placeholder"><b>WEBCAM KHÔNG KẾT NỐI</b><span>{loi}</span></div>;
  return <video className="bv-feed-media" ref={video} muted playsInline autoPlay />;
}

async function lietKeThietBi(): Promise<ThietBiVideo[]> {
  if (!navigator.mediaDevices?.enumerateDevices) return [];
  const ds = await navigator.mediaDevices.enumerateDevices();
  return ds.filter((d) => d.kind === 'videoinput').map((d, i) => ({ id: d.deviceId, ten: d.label || `Webcam ${i + 1}` }));
}

function tomTatNguon(url: string) {
  if (!url.trim()) return 'chưa khai báo';
  if (/^rtsps?:\/\//i.test(url)) return 'RTSP/NVR · WebRTC/MJPEG';
  try { return new URL(url, window.location.origin).host; } catch { return 'nguồn nội bộ'; }
}
