// 「立即預約」要連到哪裡（2026-12-01，CLAUDE.md 決策 38）。
//
// 🔴 兩個院區用的是不同的預約系統（四季診所、二林四季），網址存在據點的「預約連結」。
//    沒有院區脈絡的按鈕（頁首、各頁底部、聯絡我們、AI 面板）一律連到診所據點列表，
//    由訪客在那裡挑院區再預約 —— **不要退回某一個院區的網址**，那會把另一個院區的病人
//    送進錯的預約系統。
// ⚠️ 舊敘述「全站只有一個預約網址，來源是全站設定的『線上預約網址』」已作廢；
//    設定鍵 `aifaq.handoffBookingUrl` 留在資料庫，前台不再讀它。
// ⚠️ 據點列表是站內連結，模板裡不要再帶 `ext`／`target="_blank"`。

/** 沒有院區脈絡的「立即預約」：診所據點列表。 */
export const BOOKING_HUB = '/clinics/'

/**
 * 依院區決定預約連結：
 * - 恰好一個院區、而且那個院區填了預約連結 → 那個網址（外連）
 * - 其他情況（兩個院區、或沒填）→ 診所據點列表
 */
export function bookingTarget(clinics: { bookingUrl?: string }[]): { href: string; external: boolean } {
  const only = clinics.length === 1 ? clinics[0]?.bookingUrl : undefined
  return only ? { href: only, external: true } : { href: BOOKING_HUB, external: false }
}
