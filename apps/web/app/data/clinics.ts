// 診所據點資料 —— 模板 16（/clinics/）與模板 17（/clinics/{slug}/）共用。
//
// 形狀對齊 docs/08-database.md §C-7 Clinics ＋ ClinicBusinessHours ＋ ClinicPhotos。
// 內容逐字取自 mockup/17-clinic-list.html 與 mockup/08-clinic-detail.html
// （後者實際內容是二林四季皮膚科；四季診所目前沒有專屬的 mockup 明細頁，
// 缺的段落一律留空由模板整段不渲染，不杜撰，見各欄位註解）。
//
// NAP（名稱／地址／電話）與 app/data/navigation.ts 的 CLINIC_NAP 是同一組事實，
// 直接從那裡取值以確保逐字一致（docs/03-seo-geo.md §4③：NAP 不一致會降低 AI
// 對品牌實體的確信度）。navigation.ts 是唯讀檔案，這裡只讀取不改寫。
import { getClinicNap, telHref } from '~/data/navigation'
import { safeUrl } from '~/utils/safeUrl'

export type ClinicSlug = 'siji' | 'erlin'
export type TreatmentCategorySlug = 'laser' | 'microneedle' | 'photoelectric' | 'skincare'

/** ClinicBusinessHours：一天可有多列以表達午休斷點，休診日＝當天完全沒有列。
 *  day 依 schema.org 慣例 0=日 1=一…6=六。這是給 openingHoursSpecification 用
 *  的精確版本，Sat 收診時間等資訊取自 mockup 的頁尾備註文字而非表格儲存格
 *  （表格為版面簡化呈現，見下方 hoursTable 的註解）。 */
export interface ClinicBusinessHour {
  day: 0 | 1 | 2 | 3 | 4 | 5 | 6
  start: string
  end: string
}

/** c-hours 表格的顯示列。days 依表格欄位順序（一二三四五六日）記錄是否看診，
 *  刻意與上方 businessHours 分開維護 —— mockup 的表格把週六短診時段併在同一列
 *  裡用勾號表示「有看診」，實際收診時間較早，於頁尾備註文字（hoursFootnote）
 *  另外說明，兩者合起來才是完整事實，拆開存反而失真。 */
export interface ClinicHoursTableRow {
  label: string
  days: [boolean, boolean, boolean, boolean, boolean, boolean, boolean]
}

export interface ClinicPhoto {
  src: string
  width: number
  height: number
  alt: string
  caption: string
}

export interface ClinicTransportStep {
  icon: 'car' | 'bus' | 'parking'
  title: string
  points: string[]
}

export interface ClinicFaqItem {
  question: string
  answer: string
  lastReviewedOn?: string
}

export interface ClinicTreatmentGroup {
  categoryLabel: string
  categorySlug: TreatmentCategorySlug
  items: { label: string; slug?: string }[]
}

export interface Clinic {
  slug: ClinicSlug
  name: string
  eyebrow: string
  /** 列表卡片用的英文角色標籤，例如 MEDICAL AESTHETICS。 */
  roleLabel: string
  /** 列表卡片的簡述。 */
  desc: string
  /** 明細頁 Hero 的一句話介紹。 */
  lede: string
  phone: string
  phoneHref: string
  address: string
  /** 列表卡片與 NAP 區塊用的門診時段一句話摘要，逐字取自 navigation.ts 的
   *  CLINIC_NAP.hours，與頁尾保持同一來源。 */
  hoursSummary: string
  /** <title>／meta description 用。 */
  pageDescription: string
  /** 後台 SEO 區塊的覆寫（見 _content.ts 的 seoOverridesOf）。 */
  seo: ReturnType<typeof seoOverridesOf>
  /** JSON-LD description，含門診時段摘要，對應 mockup 的 MedicalClinic JSON-LD 寫法。 */
  jsonLdDescription: string
  /** docs/03-seo-geo.md §2 MedicalClinic.medicalSpecialty，直接取自該院區自己的簡述文字。 */
  medicalSpecialty: string[]
  facebookUrl?: string
  /** Facebook 連結的顯示文字（各院區的官方粉專名稱不同）。 */
  facebookLabel?: string
  /** 院區的 LINE 官方帳號（2026-09-14 自舊站 contact.php 補齊）。
   *  ⚠️ **21 個模板都沒有渲染它** —— mockup 沒有 LINE 的版位，加上去會動到
   *  `verify:css` 把關的標記。唯一的使用者是 AI 面板的「轉 LINE 諮詢」院區分流
   *  （`getClinicLineContacts()`，2026-10-01），那裡讀的是同一個欄位。
   *  ⚠️ 每個院區其實有兩組（門診諮詢／自費美容諮詢），資料表只有一欄，
   *  這裡是門診諮詢那組；另一組記在 tools/legacy-import/contact.json。 */
  lineUrl?: string
  /** 這個院區的線上預約網址（2026-12-01，CLAUDE.md 決策 38）。兩個院區用不同的預約系統。
   *  🔴 沒填就**不顯示**這個院區的預約按鈕 —— 不要退回另一個院區或任何寫死的網址，
   *  那會把病人送進錯的院區的預約系統。 */
  bookingUrl?: string
  /** 院方自訂的「在 Google 地圖開啟」目的地（分享短網址或地標網址）。
   *  沒填就由地址推導，見 mapLinkUrl。舊站的地圖是一張手繪 png，沒有網址可抄。 */
  mapUrl?: string
  /** 地圖嵌入用的 iframe src。**一律由地址推導**，不吃 mapUrl ——
   *  Google 的分享短網址（maps.app.goo.gl）加不了 `output=embed`，
   *  拿它當 iframe src 會得到一片空白或被拒絕嵌入。 */
  mapEmbedUrl: string
  /** 「在 Google 地圖開啟」的目的地：有 mapUrl 用 mapUrl，否則以地址查詢。 */
  mapLinkUrl: string
  /** 待補：docs/08 §C-7 要求 decimal(9,6) 座標。地址已經是真的了
   *  （2026-09-14 自舊站補齊），但舊站沒有座標，不臆造 ——
   *  JSON-LD 的 geo 屬性在座標補齊前不會輸出。 */
  latitude?: number
  longitude?: number
  heroPhoto: ClinicPhoto
  /** 僅二林四季皮膚科的 mockup 有「院區環境」段落的實際照片；四季診所沒有
   *  對應素材可用，此欄位留空，模板整段不渲染。 */
  galleryPhotos?: ClinicPhoto[]
  transportInfo: ClinicTransportStep[]
  businessHours: ClinicBusinessHour[]
  hoursTable: ClinicHoursTableRow[]
  /** 表格下方那句休診說明，由 businessHours 推導（`closuresOf`）。沒有任何休診時段時是空字串。 */
  hoursFootnote: string
  /** 一週裡出現過的診次（上午／下午／晚間），依時間先後。 */
  hoursPeriods: string[]
  /** 僅二林四季皮膚科的 mockup 有「本院區可提供的療程」段落；四季診所雖然是
   *  醫學美容主力院區，但 mockup 沒有給出逐項對應清單，寧可留空也不杜撰
   *  哪些療程實際在哪個院區施作。 */
  treatmentGroups?: ClinicTreatmentGroup[]
  /** 僅二林四季皮膚科的 mockup 提到「皮膚科一般診療」，四季診所定位為醫學美容
   *  為主，本來就不適用這段內容。 */
  generalServices?: string[]
  faqs: ClinicFaqItem[]
}

// ── 資料來源：content/clinics.json（docs/09 §3）──────────────────────────
//
// ⚠️ 版面用的字串（英文小標、英文角色標籤、時段表格、JSON-LD 的固定描述）留在前台 ——
//    它們由設計稿決定，不是院方會在後台改的內容（見 _presentation.ts 的分類原則）。
//    真正的內容（地址、電話、門診時段、交通資訊、照片、介紹）都在資料庫。

import { REL, TERM, UNIT, img, loadCategoryTerms, loadUnit, parseBlocks, relationsOf, seoOverridesOf, termsOf, type ContentRecord } from './_content'
import { eyebrowFor } from './_presentation'
// ⚠️ CLINIC_NAP 已在檔案上方 import 過（2026-09-11 搬遷時這裡多了一份重複的）。
//    Vite 會把相同的 import 去重，所以前台建置一直是綠的，但在標準 ES module
//    裡「同一個識別字宣告兩次」是語法錯誤 —— dump.mjs 用裸 Node 跑就會當場失敗。

/** 版面字串：與內容無關，改版面才會動。 */
const PRESENTATION: Record<string, {
  eyebrow: string
  roleLabel: string
  medicalSpecialty: string[]
  facebookUrl?: string
  facebookLabel?: string
}> = {
  siji: {
    eyebrow: 'SIJI CLINIC',
    roleLabel: 'MEDICAL AESTHETICS',
    // ⚠️ 牙科（允赫齒科）是二林的另一家診所，不是四季診所的科別 ——
    //    這裡原本掛著 CosmeticDentistry，等於在 JSON-LD 裡對 Google 宣稱一件不存在的事。
    medicalSpecialty: ['Dermatology'],
    facebookUrl: 'https://www.facebook.com/20skin4g88/',
    facebookLabel: '四季診所',
  },
  erlin: {
    eyebrow: 'ERLIN CLINIC',
    roleLabel: 'DERMATOLOGY',
    medicalSpecialty: ['Dermatology'],
    facebookUrl: 'https://www.facebook.com/20skin.tw',
    facebookLabel: '20SKIN 美醫集團',
  },
}

/** `04-23103389` → `tel:+886423103389`。由電話推導，不另存一份 ——
 *  兩者分岔時使用者會撥到一支不存在的號碼，而畫面上顯示的號碼看起來完全正確。 */

/** 地圖網址：兩支都以地址查詢，**不需要 API 金鑰**，院方不必開 GCP 專案。
 *  `output=embed` 是 Google 地圖的免金鑰嵌入形式（官方的 Maps Embed API 要金鑰，
 *  而金鑰在純靜態站等於公開，還得綁 referrer 與計費帳號）。
 *  座標（latitude／longitude）補齊與否都不影響這兩支網址 —— 它們查的是地址。
 *  ⚠️ 地址錯了，地圖就會指到別的地方，而畫面上不會有任何異常。地址的單一來源是
 *  資料庫（經 CLINIC_NAP 對齊頁尾），不要在這裡另外寫死一份。 */
const mapQuery = (address: string) => encodeURIComponent(address)
export const mapEmbedUrlOf = (address: string) =>
  address ? `https://www.google.com/maps?q=${mapQuery(address)}&hl=zh-TW&z=16&output=embed` : ''
/** 官方文件化的 Maps URLs 形式（api=1），比 output=embed 穩定，適合給人點。 */
export const mapLinkUrlOf = (address: string) =>
  address ? `https://www.google.com/maps/search/?api=1&query=${mapQuery(address)}` : ''

/** ⚠️ 允赫齒科頁（data/pages.ts 的 getDentalPage）也用這一支 —— 時段表的推導全站只有一份。 */
export function hoursTableOf(hours: { dayOfWeek: number; startTime: string; endTime: string }[]): ClinicHoursTableRow[] {
  const rows = new Map<string, ClinicHoursTableRow>()
  for (const h of hours) {
    const label = `${h.startTime.slice(0, 5)}–${h.endTime.slice(0, 5)}`
    const row = rows.get(label) ?? { label, days: [false, false, false, false, false, false, false] }
    // ⚠️ 欄位順序是「一二三四五六日」（HOURS_WEEKDAY_LABELS），而 DoctorSchedules／
    //    ClinicBusinessHours 的 DayOfWeek 是 0＝星期日（docs/08 §C-7）。差一格就整排錯開。
    row.days[(h.dayOfWeek + 6) % 7] = true
    rows.set(label, row)
  }
  return [...rows.values()]
}

/** 診次名稱：依開始時間分成上午／下午／晚間。 */
const periodOf = (startTime: string) => {
  const hour = Number(startTime.slice(0, 2))
  return hour < 12 ? '上午' : hour < 17 ? '下午' : '晚間'
}
const PERIOD_ORDER = ['上午', '下午', '晚間']
const WEEK_ORDER = [1, 2, 3, 4, 5, 6, 0]
const WEEK_LABEL = ['日', '一', '二', '三', '四', '五', '六']

/**
 * 表格下方的休診說明（「週三上午、週六晚間、週日休診。」）與診次清單，**由 businessHours 推導**。
 *
 * 🔴 2026-11-13 前這句話依 slug 寫死在 PRESENTATION：後台把週三上午改成看診，表格打勾了，
 *    表格正下方（據點頁、據點列表、首頁、醫師頁共五處）仍寫「週三上午休診」。
 * ⚠️ 以「診次」而不是表格的列來判斷 —— 週六短診是另一列（起訖時間不同），
 *    照列算會把週六上午說成休診。
 * ⚠️ 沒有時段資料、或沒有任何休診時段時回空字串，不編造。
 */
function closuresOf(hours: { dayOfWeek: number; startTime: string }[]): { footnote: string; periods: string[] } {
  const open = new Map<number, Set<string>>()
  for (const h of hours) open.set(h.dayOfWeek, (open.get(h.dayOfWeek) ?? new Set()).add(periodOf(h.startTime)))
  const periods = PERIOD_ORDER.filter((p) => [...open.values()].some((s) => s.has(p)))
  if (!periods.length) return { footnote: '', periods }

  const partial: string[] = []
  const full: string[] = []
  for (const day of WEEK_ORDER) {
    const closed = periods.filter((p) => !open.get(day)?.has(p))
    if (closed.length === periods.length) full.push(`週${WEEK_LABEL[day]}`)
    else if (closed.length) partial.push(`週${WEEK_LABEL[day]}${closed.join('、')}`)
  }
  const parts = [...partial, ...full]
  return { footnote: parts.length ? `${parts.join('、')}休診。` : '', periods }
}

const toPhoto = (value: unknown, caption: string, fallbackAlt: string): ClinicPhoto => {
  const i = img(value)
  return { src: i?.src ?? '', width: i?.width ?? 0, height: i?.height ?? 0, alt: i?.alt || fallbackAlt, caption }
}

/**
 * 據點頁「本院區可提供的療程」：後台據點的「可提供療程」關聯，依療程分類分組。
 *
 * 🔴 2026-11-12 前這一區**永遠不會出現** —— 樣板與 JSON-LD 的 `availableService` 都寫好了，
 *    但沒有任何地方把關聯組成 `treatmentGroups`，後台挑了、發布了，據點頁一個字都不會變。
 * ⚠️ 分類從關聯目標的網址讀（`/treatments/{分類}/{療程}/`），不另外載整個療程單元 ——
 *    首頁也會呼叫 getClinics()，SSR 取過的東西全部會進 payload（決策 14）。
 * ⚠️ 還沒發布的療程沒有網址，不列（列了只會是一個點不進去的標籤）。
 *    分組順序跟著分類的排序，組內順序跟著後台挑選器裡的順序。
 */
function treatmentGroupsOf(categories: ContentRecord[], record: ContentRecord): ClinicTreatmentGroup[] {
  const groups = new Map<string, ClinicTreatmentGroup>()
  for (const r of relationsOf(record, REL.clinicToTreatment).slice().sort((a, b) => a.sortOrder - b.sortOrder)) {
    const m = /^\/treatments\/([^/]+)\/([^/]+)\/$/.exec(r.toUrlPath ?? '')
    const categorySlug = m?.[1]
    const slug = m?.[2]
    if (!categorySlug || !slug || !r.toIsPublished) continue
    const category = categories.find((t) => t.slug === categorySlug)
    if (!category) continue
    const group = groups.get(categorySlug) ?? { categoryLabel: category.title, categorySlug: categorySlug as TreatmentCategorySlug, items: [] }
    group.items.push({ label: r.toTitle ?? '', slug })
    groups.set(categorySlug, group)
  }
  return categories.map((t) => groups.get(t.slug as string)).filter((g): g is ClinicTreatmentGroup => Boolean(g))
}

function toClinic(faqs: ContentRecord[], nap: Awaited<ReturnType<typeof getClinicNap>>, categories: ContentRecord[], record: ContentRecord): Clinic {
  const f = record.fields
  const slug = record.slug as ClinicSlug
  const look = PRESENTATION[slug] ?? {
    eyebrow: '', roleLabel: '', medicalSpecialty: [],
  }
  const napRow = nap.find((n) => n.slug === record.slug)
  const hours = ((f.businessHours ?? []) as { dayOfWeek: number; startTime: string; endTime: string; sortOrder: number }[])
    .slice()
    .sort((a, b) => a.dayOfWeek - b.dayOfWeek || a.sortOrder - b.sortOrder)
  const closures = closuresOf(hours)
  const photos = (f.photos ?? []) as { image: unknown; caption: string | null; sortOrder: number }[]
  const intro = parseBlocks<{ lede: string | null } | null>(f.intro, null)

  return {
    slug,
    name: record.title,
    eyebrow: look.eyebrow || eyebrowFor(slug),
    roleLabel: look.roleLabel,
    desc: record.summary ?? '',
    lede: intro?.lede ?? record.summary ?? '',
    phone: (f.phone as string) ?? '',
    phoneHref: telHref((f.phone as string) ?? ''),
    address: (f.address as string) ?? '',
    // ⚠️ 門診時段的一句話摘要與頁尾共用同一份 NAP 主資料（docs/03 §4 ③：
    //    任何不一致都會降低 AI 對這個實體的確信度）。
    hoursSummary: napRow?.hours ?? '',
    pageDescription: (record.seo?.metaDescription as string) ?? record.summary ?? '',
    seo: seoOverridesOf(record),
    // 結構化資料的描述＝這個據點的摘要（後台改得到）。原本是依 slug 寫死、內含路名的一句話，
    // 院區搬遷時 JSON-LD 的 address 會換、description 不會。
    jsonLdDescription: record.summary ?? '',
    medicalSpecialty: look.medicalSpecialty,
    facebookUrl: look.facebookUrl,
    lineUrl: safeUrl(f.lineUrl) || undefined,
    bookingUrl: safeUrl(f.bookingUrl) || undefined,
    mapUrl: safeUrl(f.mapUrl) || undefined,
    mapEmbedUrl: mapEmbedUrlOf((f.address as string) ?? ''),
    mapLinkUrl: safeUrl(f.mapUrl) || mapLinkUrlOf((f.address as string) ?? ''),
    facebookLabel: look.facebookLabel,
    latitude: (f.latitude as number) || undefined,
    longitude: (f.longitude as number) || undefined,
    heroPhoto: toPhoto(photos[0]?.image, photos[0]?.caption ?? '', record.title),
    galleryPhotos: photos.slice(1).map((p) => toPhoto(p.image, p.caption ?? '', record.title)),
    treatmentGroups: treatmentGroupsOf(categories, record),
    transportInfo: parseBlocks<ClinicTransportStep[]>(f.transportInfo, []),
    businessHours: hours.map((h) => ({
      day: h.dayOfWeek as ClinicBusinessHour['day'],
      start: h.startTime.slice(0, 5),
      end: h.endTime.slice(0, 5),
    })),
    // 時段表格由 businessHours 推導：同一組起訖時間是一列，該列標出星期幾有這個時段。
    // ⚠️ 不另存一份 —— 兩份會分岔。mockup 那份手寫表格就已經分岔了：它把週六標成
    //    09:00–13:00，而 businessHours 是 09:00–12:30；二林的 15:00–21:00 也被拆成兩段。
    //    頁面上的時間與實際門診時間不一樣，是這個專案裡最不該發生的錯。
    hoursTable: hoursTableOf(hours),
    hoursFootnote: closures.footnote,
    hoursPeriods: closures.periods,
    faqs: relationsOf(record, REL.clinicToFaq).map((r) => {
      const faq = faqs.find((x) => x.slug === r.toSlug)
      return {
        question: faq?.title ?? (r.toTitle as string),
        answer: (faq?.fields.webAnswer as string) ?? '',
        lastReviewedOn: (faq?.fields.lastReviewedOn as string) ?? undefined,
      }
    }),
  }
}

/**
 * 院區的「代號 → 名稱」對照，依據點清單的排序。
 *
 * ⚠️ **刻意不用 `getClinics()`** —— 那一支還會拉 FAQ 單元與全站設定（NAP），
 *    只要名字與順序的頁面（醫師列表）會因此每個請求多打兩支 API。
 *    `loadUnit` 的去重是同一個請求內共用，所以這裡與 `getDoctors()` 共用同一次取得。
 *
 * 🔴 名稱取 `record.title`＝**已發布的快照標題**（決策 14），順序取即時的 `sortOrder`
 *    （決策 30：拖完立刻生效）。
 */
export async function getClinicOptions(): Promise<{ slug: ClinicSlug; name: string }[]> {
  const clinics = await loadUnit(UNIT.clinic)
  return clinics
    .slice()
    .sort((a, b) => a.sortOrder - b.sortOrder || a.id - b.id)
    .map((r) => ({ slug: r.slug as ClinicSlug, name: r.title }))
}

export async function getClinics(): Promise<Clinic[]> {
  const [clinics, nap, terms] = await Promise.all([loadUnit(UNIT.clinic), getClinicNap(), loadCategoryTerms()])
  const categories = termsOf(terms, TERM.treatmentCategory)
  // 🔴 只取被院區關聯到的那幾題 FAQ，不要 `loadUnit(UNIT.faq)`（2026-10-02）——
  //    首頁與據點頁都會呼叫這一支，整個 FAQ 單元（gzip 5 KB）跟著進 hydration payload，
  //    而兩個院區合計只關聯了幾題。
  const faqIds = [...new Set(clinics.flatMap((c) => relationsOf(c, REL.clinicToFaq).map((r) => r.toContentItemId)))]
  const faqs = await recordsByIds(faqIds)
  return clinics
    .slice()
    .sort((a, b) => a.sortOrder - b.sortOrder || a.id - b.id)
    .map((record) => toClinic(faqs, nap, categories, record))
}

export async function findClinic(slug: string): Promise<Clinic | undefined> {
  return (await getClinics()).find((c) => c.slug === slug)
}

const DAY_NAMES = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'] as const

/** docs/03-seo-geo.md §2：MedicalClinic 的 openingHoursSpecification，支援午休斷點
 *  （同一天多列即可，不用「開始／結束＋午休開始／午休結束」四欄位硬撐）。 */
export function clinicOpeningHours(clinic: Clinic) {
  return clinic.businessHours.map((h) => ({
    '@type': 'OpeningHoursSpecification',
    dayOfWeek: `https://schema.org/${DAY_NAMES[h.day]}`,
    opens: h.start,
    closes: h.end,
  }))
}
