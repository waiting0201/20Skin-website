// Google Search Console 的網站擁有權驗證檔（www.20skin.tw，2026-11-30）。
//
// 🔴 **不要刪**：驗證通過之後 Google 仍會定期重新檢查，檔案不見就失去擁有權。
// ⚠️ 不放 public/：SWA 的 `trailingSlash: auto` 會把真實存在的 `/xxx.html` 301 成 `/xxx`，
//    而 Google 要的是原網址直接 200。路由改寫（staticwebapp.config.json）試過，無效。
//    這裡沒有實體檔案，請求落到 navigationFallback 交給 Nuxt，就不會被轉址。
export default defineEventHandler((event) => {
  setHeader(event, 'Content-Type', 'text/html; charset=utf-8')
  return 'google-site-verification: google3a4cb9cefccfec08.html'
})
