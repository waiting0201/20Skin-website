// 後台填的網址 → 可以放進 href 的網址；不是就回空字串（2026-11-26 上線前稽核）。
//
// 🔴 Vue 的 SSR **不會**過濾 href 的協定。選單的外部網址、據點的 LINE／地圖連結、
//    允赫齒科的 LINE／Facebook、頁尾社群連結、線上預約網址，全部是後台改得動的字串 ——
//    存一個 `javascript:…` 進去，就是在全站每一頁對每一位點下去的訪客執行任意程式碼
//    （等於決策 18 關掉的那條路換一個入口）。
// ⚠️ 只收：`http(s)://主機`、站內路徑 `/…`（不收 `//` 與 `/\`，瀏覽器會把它當成站外網址）、
//    `#…`、`mailto:`、`tel:`。內文的行內連結另有 `inlineRuns.ts` 的 safeHref（規則一致，多了舊站網址改寫）。
export function safeUrl(v: unknown): string {
  if (typeof v !== 'string') return ''
  const s = v.trim()
  if (!s || /[\s\u0000-\u001f]/.test(s)) return ''
  if (/^\/(?![/\\])/.test(s) || s.startsWith('#')) return s
  if (/^(mailto|tel):./i.test(s)) return s
  if (/^https?:\/\/[^/\\]/i.test(s)) return s
  return ''
}

const ESC: Record<string, string> = { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }
const escapeHtml = (s: string) => s.replace(/[&<>"']/g, (c) => ESC[c] as string)

/**
 * 法務頁條文（後台改得動的字串）→ 可以交給 v-html 的 HTML。
 *
 * 🔴 原本直接 v-html，註解說「靜態資料、我們自己寫的」—— 2026-09-11 搬進資料庫之後就不是了，
 *    有法務頁編輯權的帳號貼一段 `<img onerror>` 就會對每一位訪客執行。
 * 做法：整段先跳脫，只把 `<a href="合格網址">文字</a>` 這一種還原（條文裡唯一用到的標記，
 * 「聯絡我們」那一句）。其他任何標記都會以文字原樣顯示出來，不會被執行。
 */
export function legalParagraphHtml(raw: string): string {
  return escapeHtml(raw).replace(
    /&lt;a href=&quot;([^&]*)&quot;&gt;(.*?)&lt;\/a&gt;/g,
    (whole, href: string, text: string) => {
      const url = safeUrl(href)
      return url ? `<a href="${escapeHtml(url)}">${text}</a>` : text
    },
  )
}
