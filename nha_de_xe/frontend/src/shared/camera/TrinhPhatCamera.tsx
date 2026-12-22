import { useEffect, useRef, useState } from 'react';

export type CheDoPhatCamera = 'WEBRTC' | 'MJPEG' | 'SNAPSHOT';

interface Props {
  cameraId: number;
  nguonAnh: string;
  token: string | null;
  onLoi?: (loi: string | null) => void;
}

const laRtsp = (url: string) => /^rtsps?:\/\//i.test(url.trim());
const laHttp = (url: string) => /^https?:\/\//i.test(url.trim());
const laVideoFile = (url: string) => /\.(mp4|webm|ogg|m3u8)(\?.*)?$/i.test(url.trim());

/**
 * Trình phát luồng camera qua Gateway (/api/camera-gateway/{id}/webrtc và /mjpeg):
 * - Với camera IP / RTSP / NVR: ưu tiên WebRTC (WHEP độ trễ thấp), nếu gateway WebRTC chưa sẵn sàng hoặc rớt kết nối
 *   sẽ tự động chuyển sang luồng MJPEG, và có nút chuyển đổi thủ công giữa WebRTC / MJPEG.
 * - Mọi luồng RTSP/NVR đều đi qua backend có xác thực JWT, không để lộ mật khẩu camera ra trình duyệt.
 */
export function TrinhPhatCamera({ cameraId, nguonAnh, token, onLoi }: Props) {
  const nguon = nguonAnh.trim();
  const canGateway = laRtsp(nguon) || (laHttp(nguon) && !laVideoFile(nguon));
  const [cheDo, setCheDo] = useState<CheDoPhatCamera>(laRtsp(nguon) ? 'WEBRTC' : 'MJPEG');
  const [loiPhat, setLoiPhat] = useState<string | null>(null);
  const [lanThu, setLanThu] = useState(0);

  useEffect(() => {
    setCheDo(laRtsp(nguon) ? 'WEBRTC' : 'MJPEG');
    setLoiPhat(null);
  }, [cameraId, nguon]);

  useEffect(() => {
    onLoi?.(loiPhat);
  }, [loiPhat, onLoi]);

  if (!nguon) {
    return (
      <div className="bv-feed-placeholder">
        <b>CHƯA CẤU HÌNH NGUỒN</b>
        <span>Nhập URL RTSP/NVR hoặc IP camera trong Quản lý bãi → Camera.</span>
      </div>
    );
  }

  if (laVideoFile(nguon)) {
    return <VideoTrucTiep url={nguon} onLoi={setLoiPhat} />;
  }

  if (!canGateway) {
    return <AnhTinhFeed url={nguon} />;
  }

  const queryToken = token ? `?access_token=${encodeURIComponent(token)}` : '';
  const mjpegUrl = `/api/camera-gateway/${cameraId}/mjpeg${queryToken}${queryToken ? '&' : '?'}r=${lanThu}`;

  return (
    <>
      {cheDo === 'WEBRTC' ? (
        <WebRtcFeed
          cameraId={cameraId}
          token={token}
          lanThu={lanThu}
          onFallbackMjpeg={(lyDo) => {
            setLoiPhat(lyDo);
            setCheDo('MJPEG');
          }}
          onKetNoi={() => setLoiPhat(null)}
        />
      ) : (
        <MjpegGatewayFeed
          url={mjpegUrl}
          onKetNoi={() => setLoiPhat(null)}
          onLoi={(tin) => setLoiPhat(tin)}
          onThuLai={() => {
            setLoiPhat(null);
            setLanThu((n) => n + 1);
          }}
        />
      )}
      <div className="bv-gateway-bar">
        <button
          type="button"
          className={`bv-mode-btn ${cheDo === 'WEBRTC' ? 'chon' : ''}`}
          onClick={() => { setLoiPhat(null); setCheDo('WEBRTC'); setLanThu((n) => n + 1); }}
        >
          WebRTC
        </button>
        <button
          type="button"
          className={`bv-mode-btn ${cheDo === 'MJPEG' ? 'chon' : ''}`}
          onClick={() => { setLoiPhat(null); setCheDo('MJPEG'); setLanThu((n) => n + 1); }}
        >
          MJPEG
        </button>
      </div>
    </>
  );
}

function WebRtcFeed({
  cameraId,
  token,
  lanThu,
  onFallbackMjpeg,
  onKetNoi,
}: {
  cameraId: number;
  token: string | null;
  lanThu: number;
  onFallbackMjpeg: (lyDo: string) => void;
  onKetNoi: () => void;
}) {
  const videoRef = useRef<HTMLVideoElement>(null);
  const [dangNoi, setDangNoi] = useState(true);

  useEffect(() => {
    let huy = false;
    setDangNoi(true);

    if (typeof RTCPeerConnection === 'undefined') {
      onFallbackMjpeg('Trình duyệt không hỗ trợ WebRTC, đang chuyển sang MJPEG.');
      return;
    }

    const pc = new RTCPeerConnection({ iceServers: [] });
    const abort = new AbortController();
    pc.addTransceiver('video', { direction: 'recvonly' });

    pc.ontrack = (ev) => {
      if (huy) return;
      const stream = ev.streams[0] ?? new MediaStream([ev.track]);
      if (videoRef.current) {
        videoRef.current.srcObject = stream;
        void videoRef.current.play().catch(() => {});
      }
      setDangNoi(false);
      onKetNoi();
    };

    pc.onconnectionstatechange = () => {
      if (huy) return;
      if (pc.connectionState === 'failed' || pc.connectionState === 'disconnected') {
        onFallbackMjpeg('WebRTC mất kết nối, tự chuyển sang luồng MJPEG.');
      }
    };

    (async () => {
      try {
        const offer = await pc.createOffer();
        await pc.setLocalDescription(offer);
        await choIceHoanTat(pc, 2000);
        if (huy) return;

        const headers: Record<string, string> = { 'Content-Type': 'application/sdp' };
        if (token) headers.Authorization = `Bearer ${token}`;

        const res = await fetch(`/api/camera-gateway/${cameraId}/webrtc`, {
          method: 'POST',
          headers,
          body: pc.localDescription?.sdp ?? offer.sdp ?? '',
          signal: abort.signal,
        });

        if (!res.ok) {
          let msg = `WebRTC HTTP ${res.status}`;
          try {
            const j = await res.json();
            if (j?.thongDiep) msg = j.thongDiep;
          } catch { /* ignore */ }
          if (!huy) onFallbackMjpeg(msg);
          return;
        }

        const answerSdp = await res.text();
        if (huy) return;
        await pc.setRemoteDescription({ type: 'answer', sdp: answerSdp });
      } catch (e) {
        if (!huy) onFallbackMjpeg((e as Error).message || 'Không kết nối được WebRTC, chuyển sang MJPEG.');
      }
    })();

    return () => {
      huy = true;
      abort.abort();
      pc.close();
      if (videoRef.current) videoRef.current.srcObject = null;
    };
  }, [cameraId, token, lanThu]); // eslint-disable-line react-hooks/exhaustive-deps

  return (
    <>
      <video ref={videoRef} className="bv-feed-media" autoPlay muted playsInline />
      {dangNoi && (
        <div className="bv-feed-placeholder bv-feed-loading">
          <b>ĐANG KẾT NỐI WEBRTC…</b>
          <span>Đang thương lượng luồng từ gateway camera</span>
        </div>
      )}
    </>
  );
}

function MjpegGatewayFeed({
  url,
  onKetNoi,
  onLoi,
  onThuLai,
}: {
  url: string;
  onKetNoi: () => void;
  onLoi: (tin: string) => void;
  onThuLai: () => void;
}) {
  const [loi, setLoi] = useState(false);

  useEffect(() => { setLoi(false); }, [url]);

  if (loi) {
    return (
      <div className="bv-feed-placeholder">
        <b>MẤT LUỒNG CAMERA</b>
        <span>Không nhận được hình từ gateway MJPEG. Kiểm tra camera IP/RTSP hoặc dịch vụ go2rtc.</span>
        <button type="button" className="bv-nut" onClick={onThuLai}>↻ Thử kết nối lại</button>
      </div>
    );
  }

  return (
    <img
      className="bv-feed-media"
      src={url}
      alt="Luồng MJPEG camera"
      onLoad={onKetNoi}
      onError={() => {
        setLoi(true);
        onLoi('Không tải được luồng MJPEG từ gateway.');
      }}
    />
  );
}

function VideoTrucTiep({ url, onLoi }: { url: string; onLoi: (tin: string | null) => void }) {
  const [loi, setLoi] = useState(false);
  return !loi ? (
    <video
      className="bv-feed-media"
      src={url}
      autoPlay
      muted
      playsInline
      controls
      onLoadedData={() => onLoi(null)}
      onError={() => { setLoi(true); onLoi('Không phát được luồng video.'); }}
    />
  ) : (
    <div className="bv-feed-placeholder">
      <b>KHÔNG PHÁT ĐƯỢC LUỒNG</b>
      <span>Kiểm tra URL, quyền truy cập hoặc định dạng stream.</span>
    </div>
  );
}

function AnhTinhFeed({ url }: { url: string }) {
  const [lanTai, setLanTai] = useState(0);
  const [loi, setLoi] = useState(false);
  useEffect(() => {
    const id = window.setInterval(() => setLanTai((n) => n + 1), 3_000);
    return () => window.clearInterval(id);
  }, []);
  const src = `${url}${url.includes('?') ? '&' : '?'}_cam_refresh=${lanTai}`;
  if (loi) {
    return (
      <div className="bv-feed-placeholder">
        <b>KHÔNG TẢI ĐƯỢC ẢNH</b>
        <span>Kiểm tra địa chỉ nguồn ảnh và kết nối mạng.</span>
      </div>
    );
  }
  return <img className="bv-feed-media" src={src} alt="Luồng ảnh camera" onError={() => setLoi(true)} />;
}

function choIceHoanTat(pc: RTCPeerConnection, timeoutMs: number): Promise<void> {
  if (pc.iceGatheringState === 'complete') return Promise.resolve();
  return new Promise((resolve) => {
    const t = window.setTimeout(resolve, timeoutMs);
    const onChange = () => {
      if (pc.iceGatheringState === 'complete') {
        window.clearTimeout(t);
        pc.removeEventListener('icegatheringstatechange', onChange);
        resolve();
      }
    };
    pc.addEventListener('icegatheringstatechange', onChange);
  });
}
