// Thông báo đẩy khi app đóng / chạy nền (Expo Push). Mọi lời gọi expo-notifications nằm trong file này.
// Không lấy được mã (máy ảo, từ chối quyền, Expo Go trên Android, thiếu projectId) thì trả null: app vẫn chạy như cũ
// bằng SignalR + hỏi lại định kỳ, chỉ là app đóng thì không được báo.
import Constants, { ExecutionEnvironment } from 'expo-constants';
import * as Device from 'expo-device';
import * as Notifications from 'expo-notifications';
import { Platform } from 'react-native';
import { KENH_GAP, KENH_THUONG } from './duLieuDay';

/**
 * App đang mở thì KHÔNG hiện băng-rôn hệ thống: đã có thẻ nổi (ThongBaoContext) và màn xác nhận tự bật (RaVaoContext).
 * Vẫn để tin trong khay thông báo.
 */
export function caiDatKhiAppDangMo() {
  Notifications.setNotificationHandler({
    handleNotification: async () => ({
      shouldShowBanner: false, shouldShowList: true, shouldPlaySound: false, shouldSetBadge: false,
    }),
  });
}

/** Expo Go trên Android không nhận được push từ xa (từ SDK 53): cần bản development build. */
export const khongHoTroDay = () =>
  !Device.isDevice || (Platform.OS === 'android' && Constants.executionEnvironment === ExecutionEnvironment.StoreClient);

async function taoKenhAndroid() {
  if (Platform.OS !== 'android') return;
  // Tạo kênh TRƯỚC khi xin quyền: Android 13+ chỉ hiện hộp thoại xin quyền khi app đã có ít nhất một kênh
  await Notifications.setNotificationChannelAsync(KENH_GAP, {
    name: 'Xác nhận xe ra', importance: Notifications.AndroidImportance.MAX,
    vibrationPattern: [0, 500, 200, 500], sound: 'default', bypassDnd: false,
    lockscreenVisibility: Notifications.AndroidNotificationVisibility.PUBLIC,
  });
  await Notifications.setNotificationChannelAsync(KENH_THUONG, {
    name: 'Thông báo chung', importance: Notifications.AndroidImportance.DEFAULT,
  });
}

/**
 * Xin quyền (nếu chưa hỏi) rồi lấy mã đẩy Expo. Không bao giờ ném lỗi.
 * hoiQuyen = false: chỉ lấy mã nếu ĐÃ được cấp quyền (mở lại app), không bật hộp thoại.
 */
export async function layMaDay(hoiQuyen: boolean): Promise<string | null> {
  try {
    if (khongHoTroDay()) return null;
    await taoKenhAndroid();
    let quyen = await Notifications.getPermissionsAsync();
    if (!quyen.granted && quyen.canAskAgain && hoiQuyen) quyen = await Notifications.requestPermissionsAsync();
    if (!quyen.granted) return null;
    const projectId = Constants.expoConfig?.extra?.eas?.projectId ?? Constants.easConfig?.projectId;
    if (!projectId) {
      if (__DEV__) console.warn('[day] Thiếu extra.eas.projectId trong app.json: chạy "eas init" một lần.');
      return null;
    }
    return (await Notifications.getExpoPushTokenAsync({ projectId })).data;
  } catch (e) {
    if (__DEV__) console.warn('[day] Không lấy được mã đẩy:', String(e));
    return null;
  }
}

/** Hệ điều hành cấp mã mới khi app đang chạy (hiếm): gửi lại cho server. */
export function ngheDoiMaDay(cb: () => void): () => void {
  if (khongHoTroDay()) return () => {};
  const sub = Notifications.addPushTokenListener(() => cb());
  return () => sub.remove();
}

/** Tin đẩy tới lúc app đang mở: dùng như một tín hiệu "tải lại" bổ sung cho SignalR (khi SignalR nối nhầm bản API). */
export function ngheTinDayToi(cb: (data: unknown) => void): () => void {
  const sub = Notifications.addNotificationReceivedListener((n) => cb(n.request.content.data));
  return () => sub.remove();
}

export { useLastNotificationResponse } from 'expo-notifications';
