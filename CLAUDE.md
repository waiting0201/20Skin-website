# 20SKIN 網站改版專案

20SKIN 美醫集團（四季診所／二林四季皮膚科）網站改版的**規劃專案**。

產出有四類：規劃文件（`docs/`）、客戶交付的 PDF（`output/`）、三份靜態設計 mockup，
以及 **2026-09-11 起進場的正式站原始碼**（`apps/web` 前台、`apps/admin` 後台）。

> 舊敘述「這個 repo 沒有正式站的原始碼」已作廢。

分析對象：https://www.20skin.tw/index2.php（現行線上網站，PHP）

---

## 目錄結構

```
CLAUDE.md              ← 你在這裡。專案索引與工作慣例
STATUS.md              ★ 進度總表：做到哪裡了（狀態的單一真相來源）
pnpm-workspace.yaml    packages = apps/*
.github/workflows/     web.yml（前台 SSR function ＋ 後台 SPA）、api.yml（獨立 Function App）
                       ⚠️ 觸發分支是 main —— 那是本機 public 推上 GitHub 之後的名字
                       （refspec public:main，比照 NTI）。✅ **兩條都跑得通、會真的部署**
                       （2026-09-17 覆核；舊敘述「已觸發但缺 secrets」作廢）。
                       ⚠️ 同一個 push 會**同時**觸發兩條、互不等待 —— web 的部署後 smoke test
                       可能打在 api 的遷移／重新部署中間（2026-09-17 實際踩到：sitemap 回 503，
                       站台其實正常）。兩邊的 curl 都要帶 --retry，見 web.yml 的註解
                       🔴 **`--retry` 只重試逾時與 5xx，傳輸層的失敗它一次都不重試**
                       （2026-09-17 第二次踩到：部署切換後的第一個請求，curl exit 23，
                       整個步驟 1.17 秒、零輸出。App Insights 顯示那一秒 SSR 正在算繪首頁、
                       26 支 API 全部 200 —— 站台是好的，斷的是傳輸）。因此
                       **一律再加 `--retry-all-errors --retry-connrefused`**，
                       且**不可以寫成 `CODE=$(curl …)`** —— `bash -e` 之下 curl 自己失敗
                       會讓步驟當場結束，連它的錯誤訊息都印不出來，事後查不出打到什麼
                       🔴 **有 `--retry` 時輸出不可以是 `-o /dev/null`**（2026-11-11 重現）：
                       重試前 curl 要截斷輸出檔，Linux 截斷 /dev/null 失敗 → exit 23。
                       也就是第一次拿到帶內容的 503，**重試本身就把步驟弄紅**，`--retry` 等於沒有作用。
                       寫到 `mktemp` 的暫存檔。⚠️ macOS 的 curl 不會，本機測不出來
apps/
  web/                 前台：Nuxt 3 **執行期 SSR**（21 個模板，每個請求即時算繪）
                       ⚠️ 2026-09-16 由「純靜態預渲染」改成 SSR，見決策 6
                       樣式照抄 mockup/，由 pnpm verify 把關
  admin/               後台：Vite ＋ Vue 3 的 SPA，base=/admin/
                       build 產物直接寫進 apps/web/public/admin/
                       ⚠️ 建置順序：先 admin 後 web
tools/api-smoke/       API 煙霧測試（read 唯讀／write 會改資料，見該目錄 README）
tools/admin-e2e/       後台端到端（用真的瀏覽器）。check 唯讀／publish-flow 會改資料
                       ⚠️ 它抓的是 typecheck／build／round-trip **都看不到**的那一類：
                          畫面開不開得起來、摺疊列讀不讀得懂、console 有沒有 404
tools/deploy-swa-ssr.sh  部署 SWA：前台 SSR function ＋ 後台 SPA（本機備援，正式走 CI）
                       ⚠️ 取代了 deploy-swa.sh（靜態版，2026-09-16 刪除）——
                          部署形態換了，api_location 由 api/ 改成 .output/server
tools/deploy-api.sh    部署獨立 Function App（functions/ → func-20skin-web-api-prod）
                       ⚠️ 尚未對 Azure 實跑驗證，見檔頭
tools/content-import/  mockup 內容 → 資料庫（dump／import／upload-images／golden-diff）
tools/content-export/  🔴 **前台已完全不使用它**（2026-09-16）。內容、SEO 產物與站內搜尋
                       都改成執行期打 API，`apps/web/content/*.json` 沒有任何消費者了。
                       它現在的用途只剩「離線稽核／黃金樣本比對」——
                       **不要因為看到它還在，就以為建置流程需要先跑它**
                       ⚠️ 與 API 共用 Visibility.cs 與 ExportFormats.cs
                       （<Compile Include>，不是抄一份）
tools/content-roundtrip/ 區塊 JSON schema 的回歸測試（決策 17）——正式資料整批往返比對
                       🔴 改了 apps/admin/src/units/schemas/ 就要跑
tools/ai-index-inspect/ AI 語料切塊的**唯讀**檢查（決策 28）。`--dry-run` 不碰 Gemini、不碰 Blob，
                       零成本；`--dump` 倒出線上索引，回答「AI 到底看到了什麼」
                       🔴 **它不建索引** —— 索引由 API 的 `AiIndexRefresh` Timer 建
                       ⚠️ 與 API 共用 AiChunker.cs 等七個檔（<Compile Include>，不是抄一份）
tools/content-audit/   九個內容單元那 21 個區塊 JSON 欄位的**唯讀**稽核（不含首頁版位設定）：
                       非法 JSON、雙重編碼、
                       schema 沒描述到的鍵（那些鍵不可以在改版時被吃掉）
tools/blob-reconcile/  孤兒檔對帳：Blob 容器 vs 資料庫引用（見該目錄 README）
                       🔴 **只能對正式資料庫跑** —— 儲存體只有一個、所有環境共用，
                          對本機庫跑會把正式的圖誤判成孤兒（實測 75%）。
                          預設只報告；孤兒超過 20% 時拒絕刪除
tools/sync-public.sh   master → public 分支（去除 reference/ output/），推 GitHub 前執行
.githooks/pre-push     安全網：擋下含非公開路徑或過大檔案的 ref 推向 Remote_GitHub
docs/                  工程端文件（真實來源）
  README.md            文件索引與快速數字
  00-site-audit.md     現況診斷
  01-sitemap.md        資訊架構
  02-backend-cms.md    後台規劃
  03-seo-geo.md        SEO / GEO 策略
  04-ai-faq.md         AI FAQ
  05-roadmap.md        導入時程（含內部風險備註）
  06-page-inventory.md 頁面清點與工程量估算
  07-deployment.md     部署架構與 CI/CD（Azure SWA ＋ Functions ＋ SQL）
  08-database.md       資料庫規劃（以功能單元劃分，35 張表）
  09-frontend.md       前端技術架構（apps/web 前台 ＋ apps/admin 後台）
  10-api.md            API 契約（端點、信封、錯誤碼、權限碼）
  11-backend-design.md 後端施工標準（分層、路由授權、EF＋Dapper、工作流狀態機）
  research/
    site-audit-raw.md  原始抓取數據與待補資料清單
  templates/           部署範本（GitHub Actions、staticwebapp.config.json）
output/                客戶交付物
  *.html               PDF 來源（樣式在此）
  *.pdf                交付的 PDF
mockup/                ★ 客戶選定 —— 設計方向 A：**21 個模板全數完成**（＝ docs/06 §1 的 21 個前台模板）
                       左右分欄、藝廊圖錄感，有暖金 --accent。頁面編號對應模板編號：
                       index=首頁　02 困擾細節　03 療程分類　04 療程細節　05 醫師個人
                       06 文章列表　07 文章內頁　08 據點細節　09 品牌理念　10 長版故事
                       11 醫師列表　12 療程總覽　13 困擾總覽　14 案例列表　15 案例內頁
                       16 FAQ　17 據點列表　18 聯絡我們　19 搜尋結果　20 404　21 法務頁
                       ⚠️ 另有 **22 允赫齒科**（2026-11-13，取代 14／15 的案例分享，決策 34）；14／15 留著不再使用
mockup2/               （落選）設計方向 B —— 只有首頁，月洞門開光、純藍白無暖色、亮底
mockup3/               （落選）設計方向 C —— 只有首頁，滿版置中壓字、玻璃卡、大圓角，輔色淡青瓷
reference/             設計樣板與院方提供的原始照片
scripts/
  build-pdf.sh         HTML → PDF
  build-mockup3-hero.py   mockup3 Hero 底圖（只裁切，不調色）
  local-db.sh          本機 docker SQL Server：建庫＋遷移、拋棄式庫、遷移回滾演練
                       🔴 drop 只收 Skin20_ 開頭 —— 同一台上的 `20Skin` 是別的專案
```

---

## 三份文件，各司其職

| 檔案 | 記錄什麼 |
|---|---|
| `CLAUDE.md` | **規範、關鍵數字、已定案決策** |
| [`STATUS.md`](STATUS.md) | **狀態** —— 做到哪裡了、什麼被擋住、上線前 checklist |
| [`docs/`](docs/README.md) | **規格與施工標準** |

三份不要互相抄。改了狀態就更新 `STATUS.md`，改了結論才動 `CLAUDE.md` 與 `docs/`。

---

## 兩份東西，不要搞混

| | `docs/` | `output/` |
|---|---|---|
| 對象 | 內部工程與規劃 | 客戶 |
| 格式 | Markdown | HTML → PDF |
| 內容 | 完整，含風險、原始數據、待辦 | 刻意精簡 |

**客戶版刻意省略的內容**（改動時不要加回去）：

| 省略項 | 原因 |
|---|---|
| 「緊急止血」階段 | 四個阻斷級問題不列入報價，建置時一併處理 |
| 風險與控管章節 | 內部參考，改放 [docs/05-roadmap.md](docs/05-roadmap.md) 末段 |
| 結語 | — |
| 301 執行三原則 | 客戶版只留對照表，執行細節屬內部作業 |
| **醫療廣告法遵（原 2-3 整節）** | 客戶版單純講網頁，不談法規。仍保留在 [docs/02-backend-cms.md](docs/02-backend-cms.md) §5 |

醫療廣告法遵移除後，客戶版連帶調整的措辭（勿改回）：審核工作流、版本歷程、審核者角色、案例揭露欄位、FAQ 費用類註記 —— 一律改為中性的「內容確認／審核」說法，不提法規、法遵、醫療法、衛福部。

`docs/` 是真實來源。改了數字或結論，兩邊都要同步。

---

## 常用指令

```bash
# 內容管線（⚠️ 順序：匯入 → 匯出 → 建置）
node tools/content-import/dump.mjs /tmp/frontend-data.json   # TS 資料模組 → JSON
node tools/content-import/import.mjs /tmp/frontend-data.json # → 資料庫（走真正的 API，需先啟動 func）
pnpm --filter web export:content                             # 資料庫 → apps/web/content/*.json
                                                             # 🔴 2026-09-16 起**建置完全不需要它**。
                                                             #   前台內容、SEO 產物（改走 API 的
                                                             #   /seo/*）與站內搜尋（改走 /search）
                                                             #   都是執行期取得，這批 JSON 沒有
                                                             #   任何消費者，只供離線稽核
node tools/content-import/upload-images.mjs                   # 圖片 → Blob（含對帳）
                                                             # ⚠️ 來源是 image-sources.json，不吃 dump
                                                             #    需要 az 身分有 Storage Blob Data Contributor

# 前後台建置（⚠️ 順序不可顛倒：先 admin 後 web）
pnpm --filter admin build && pnpm --filter web build

# 🔴 本機開發**一定要**指定 API 位址 —— 前台每一頁都要打它，不設定就是打正式站
#    （不設定＝打正式站 https://api.20skin.tw/api/v1）
#   apps/admin  → VITE_API_BASE_URL        （範本見 apps/admin/.env.example）
#   apps/web    → NUXT_PUBLIC_API_BASE_URL
# ⚠️ 換了位址，API 那頭的 CORS allow-list 也要放行你的來源 —— 少了它瀏覽器
#    只會給一個沒有任何資訊的 network error，看起來像斷線（docs/10 §2）。

# 驗收閘（改完前台一定要跑）
pnpm --filter web typecheck   # 🔴 型別檢查，不需要跑著的站台
                              #   2026-09-16 首次導入就抓到四個**已經在正式站上**的 bug，
                              #   全部是「Vue 讀不存在的東西不會報錯，只渲染成空白」。
                              #   ⚠️ 這類錯誤**建置一律會成功**，只靠建置等於沒有檢查。
pnpm --filter web verify:css  # 樣式照抄，不需要跑著的站台
pnpm --filter web verify:seo-head  # JSON-LD 的 </script> 跳脫與覆寫容錯（決策 18）

# 改了後台的區塊 JSON schema（apps/admin/src/units/schemas/）一定要跑（決策 17）——
# 它拿正式資料整批 parse →（不編輯）→ 送出，與原值深度相等比對。
# 🔴 抄錯 schema 不會有編譯錯誤，症狀是前台那一區靜默消失。
node --experimental-strip-types --import ./tools/content-roundtrip/register.mjs \
     tools/content-roundtrip/check.mjs

# 改了內文編輯器的換算（apps/admin/src/body-blocks-doc.ts、body-editor-extensions.ts）一定要跑（決策 32）——
# 正式資料的 bodyBlocks → 編輯器文件 → ProseMirror schema → 區塊，與原值深度相等比對（1083 篇）。
node --experimental-strip-types --import ./tools/content-roundtrip/register.mjs \
     tools/content-roundtrip/editor-check.mjs

# 九個內容單元那 21 個區塊 JSON 欄位的唯讀稽核（非法 JSON／雙重編碼／schema 沒描述的鍵）
node tools/content-audit/audit-json-fields.mjs

# 改了 AI 語料的切塊規則（functions/Common/AiChunker.cs）一定要跑（決策 28）——
# 零成本：只連唯讀 SQL、只切塊，不碰 Gemini、不碰 Blob。
# 🔴 切壞了不會有任何錯誤訊息，症狀是「AI 答非所問」或「站上明明有寫卻說不知道」。
# 🔴 改了切塊規則**一定要把 `AiChunker.Version` 加一** —— 索引只在內容重新發布時重切，
#    少了它，部署之後線上用的仍是舊的塊（2026-10-01 加上這個版本號）。
SKIN20_EXPORT_SQL='…' dotnet run --project tools/ai-index-inspect -- --dry-run --out /tmp/chunks.txt

# 🔴 verify:links 需要一個**跑著的站台**（而站台需要跑得動的 API）——
#    SSR 之下頁面是算繪當下才存在的，沒有 API 就沒有 HTML 可檢查。
#    ⚠️ 它同時拿 sitemap 當種子，所以會一併檢查「sitemap 收的網址打不打得開」。
cd functions && func start                                     # 1. API
cd apps/web && NUXT_PUBLIC_API_BASE_URL=http://localhost:7071/api/v1 npx nuxt dev   # 2. 站台
VERIFY_BASE_URL=http://localhost:3000 pnpm --filter web verify:links                # 3. 爬

# 後台端到端（改完後台畫面一定要跑，需要三個服務都起來，說明見 tools/admin-e2e/README.md）
node tools/admin-e2e/check.mjs         # 🟢 唯讀：畫面、表單、摺疊列、console
node tools/admin-e2e/publish-flow.mjs  # 🔴 會改資料：改一筆 → 發布 → 驗前台 → 還原
# 🔴 會改資料、只能對本機：每個文字欄位蓋記號 → 發布 → 爬前台 → 還原（改了後台欄位一定要跑，決策 33 ⑦）
node --experimental-strip-types --import ./tools/content-roundtrip/register.mjs tools/admin-e2e/field-effect.mjs

# 🔴 會改資料、只能對本機：已發布的內容只改 SEO → 狀態回草稿 → 發布 → 前台換了 → 還原（2026-11-13）
#    存 SEO 與存本文、改關聯同一條規則：已發布的回草稿，要再按發布才上線。
node tools/admin-e2e/seo-only.mjs --web http://localhost:3000

# API 煙霧測試（改完 API 或後台資料層一定要跑，說明見 tools/api-smoke/README.md）
node tools/api-smoke/read.mjs                  # 唯讀，可對任何環境跑
node tools/api-smoke/write.mjs                 # 🔴 會真的改資料，只能對用完即丟的資料庫跑

# 本機資料庫（docker 的 SQL Server；密碼讀 SKIN20_SA_PASSWORD 或容器自己的設定）
./scripts/local-db.sh up && ./scripts/local-db.sh create   # 起容器 → 建 20skin-website ＋ 套用遷移
./scripts/local-db.sh rehearse         # 拋棄式庫：逐支 Down 到 0 再進回來比對（改了遷移就跑）
./scripts/local-db.sh rehearse-data 3  # 開發庫副本帶真資料退最近 3 支再進回來

# 重新產出 PDF（改完 output/*.html 之後）
./scripts/build-pdf.sh

# 重新產出 mockup3 的 Hero 底圖（調色參數改了才需要跑）
python3 scripts/build-mockup3-hero.py
```

⚠️ **2026-08-27 客戶已選定方向 A（`mockup/`）** —— 見下方「已定案的決策」第 11 條。
下表保留作對照記錄，B／C 不再更新。

三份 mockup 的區隔（原本併陳比稿時的區隔，改 `mockup/` 之前仍可參考）：

⚠️ mockup（A）與 mockup3（C）都有輪播，但不是同一件事，不要因此把兩版拉近：
A 是**版面裡的裱框輪播**（左右分欄、有邊框），C 是**滿版底圖淡入淡出**、
文字固定不動。兩者共用 `app.js` 的 `[data-slider]`，只有樣式不同。

⚠️ **mockup3 Hero 輪播的第一張是素材庫的意象圖，不是院方實景**（2026-08-20，
客戶指定「去網路找一張可以代表新中式美學的圖」）。竹影白牆，Unsplash License，
來源與授權見 [reference/hero-bamboo-source.txt](reference/hero-bamboo-source.txt)。
換掉的原因是解析度：`banner1-L.jpg` 只有 1260×800，可用區裁出 840×460 之後
要放大 2.9 倍才填得滿 Hero。**正式上線前要請院方確認這張圖的去留。**
舊的實景仍留在 `mockup3/assets/img/hero-clinic.jpg`，配方在 build 腳本檔頭。

| | mockup（A） | mockup2（B） | mockup3（C） |
|---|---|---|---|
| 參考 | website-template.jpg | template2＋template3 | **template4** |
| Hero | 白底左右分欄、裱框輪播 | 亮底、正圓月洞門 | **滿版輪播、置中壓字在玻璃卡上** |
| Hero 底圖 | 院方實景 | 院方實景 | **兩張輪播：意象圖＋診所外觀** |
| 形狀 | 直角＋細框 | 2px 近方正＋開光異形 | **大圓角、膠囊、正圓頭像** |
| 輔色 | 暖金 `--accent` | 無（純藍白） | **淡青瓷 `--aqua`** |
| 小標 | — | 直排兩字中文 | **uppercase 英文 eyebrow** |
| Footer | 一般 | 滿版＋上緣大圓弧 | **內縮的圓角深藍卡片** |

三份共用 `app.js` 的動效系統（字型子集只剩落選的 B／C 還帶著，方向 A 見決策 35）（`.js-anim` 載入序列 ＋ `IntersectionObserver` 顯影）——
動效是客戶指定保留的部分（2026-08-19），改版時不要動它。

產出後**務必目視確認 PDF**：Chrome headless 若 CJK 字型 fallback 失敗會出現空白或豆腐字，這是唯一無法靠指令驗證的風險點。用 Read 工具帶 `pages` 參數看幾頁即可。

---

## 抓取現行網站的注意事項

**`curl` 會被擋。** 主機的 Mod_Security 對非瀏覽器 User-Agent 一律回 **HTTP 406**，連 `robots.txt` 都拿不到。

要抓線上網站請用 **WebFetch**（一般瀏覽器 UA，正常回 200）。

這個現象本身是重要發現 —— 它意味著 AI 爬蟲極可能也被擋，是整份規劃優先級最高的技術項。見 [docs/03-seo-geo.md](docs/03-seo-geo.md) §1。

**但 `curl` 帶瀏覽器 User-Agent 是可以抓的**（2026-08-18 實測 HTTP 200）。被擋的是預設 UA。
抓圖片再加 `-e https://www.20skin.tw/share.php` 當 Referer 更穩。

抓圖時的實測結論（做 mockup 用得到）：

| 位置 | 解析度 |
|---|---|
| `images/banner/banner*-s.jpg` | 320×220，**沒有大圖版本**（`-b`／`-l`／無後綴皆 404） |
| `images/index/in_*_1200p*.png` | 檔名騙人，**實際只有 250×250** |
| `admin/goods_pic/*.jpg`（文章內頁） | **1200–1800px**，但多半壓了中文標題字或是研討會隨手拍，要裁切才能用 |

⚠️ 裁圖**不要用 `sips --cropOffset`** —— 它是相對「中心」的偏移，超出範圍會靜默失效或補黑邊。
本機有 Python PIL，用 `Image.crop((l,u,r,lo))` 才可靠。

---

## 專案關鍵數字

改任何跟數量有關的敘述前，先看 [docs/06-page-inventory.md](docs/06-page-inventory.md)。

| 項目 | 數量 | 備註 |
|---|---|---|
| 前台模板 | 21 | 工程計價單位（報價用，不變）。⚠️ 2026-11-13 起實際在跑的是 **20** 個：案例列表＋案例內頁拿掉、允赫齒科頁加入（決策 34） |
| URL 實例 | **1845**（實數） | 文章內頁 1108 佔 60%；另有 92＋37＋31 等列表分頁與 393 個標籤頁。sitemap 收 **1163** 條（2026-09-16 實計：blog 1124／頁面 16／醫師 14／困擾 8／療程 1）。
⚠️ 收錄範圍 = `IncludeInSitemap` **且** 內容夠實在（`Indexability.cs`，與頁面的 `noindex` 同一個判斷）。療程只剩 1 條是對的 —— 28 項裡只有一項有內容。
🔴 **2026-11-13 起療程的收錄條件放寬**（Tim 定案：「可以 index 了」）：原本要摘要＋規格數據列都有，現在是規格／適應症／原理／流程／照護／禁忌症／儀器**任何一區有內容就收**（`Indexability.HasTreatmentContent`，前台 `hasFullContent` 同一條）。正式站 29 筆全數通過，sitemap 因此多 28 條。同日療程頁也改成「有填的區塊就顯示」，不再是摘要＋規格都有才顯示整頁、否則只剩一句「建置中」。
✅ 2026-09-16 起 1163 條**全部打得開**（`verify:links` 把關）。先前有 2 條是壞的（`/new-chinese-aesthetics/`、`/makeup-style/`，正確網址在 `/about/` 底下），根因是 `ComputeUrlPathAsync` 把非 System 的 Page 壓平成 `/{slug}/`，已改成保留父層前綴 ＋ 一支資料 migration。<br>⚠️ 值得記的是**為什麼拖到現在才發現**：靜態時代的 postbuild 過濾器會把打不開的網址當「沒有產出頁面」默默刪掉，**等於幫這個資料錯誤遮了一層** |
| 後台畫面 | **29** | 9 個內容模型 ＋ 首頁版位 ＋ 導覽選單。**不做操作日誌**、**不做媒體庫**（皆 2026-09-11 定案）、**不做審核佇列**（2026-09-17，決策 20）。32、31、30 都是舊數字 |
| 療程項目 | **28** | 2026-09-14 由 27 改為 28：Radiesse（再生針）與 Ellansé（洢蓮絲）原本被併成一筆，舊站是分開的兩項。適應症、許可證字號、產品圖已自舊站補齊（見 [tools/legacy-import/README.md](tools/legacy-import/README.md)）；**28 項全部的療程時間／術後照護／禁忌症仍待醫師撰寫**，舊站沒有這些資料。「12 項無站內內容」講的是外連 blog 的項數，不是要寫的量 |
| 文章 | **1100**（實數） | 主站 **709** ＋ blog 站 **391**，2026-09-14 逐篇抓取確認 |
| 團隊成員 | 14 | **13 位醫師 ＋ 1 位藝術總監**。安喬（許媖琄）兼執行長與「新中式美學」創始人，不是醫師 —— 寫「14 位醫師」是錯的。現行全擠在 `doctor.php` 單頁 |
| 301 規則 | **1000**（實數，2026-09-14 匯入） | 主站：文章內頁 780 ＋ 固定頁與療程頁 24 ＋ 臻美分享列表 196。原估「約 770」是**下限**，孤兒 `product*.php` 仍未盤點。跨網域的 blog 站不在範圍內 |

> ⚠️ 規劃書 v1.0 曾寫「250+ 篇文章」，該數字只來自「醫美新知」單一分類，**低估約 3 倍**。若在任何文件看到 250 這個數字，那是舊資料。

> 🔴 **blog 站是 391 篇，不是 101 篇**（2026-09-14 以 WP REST 的 `x-wp-total` 實數確認）。
> 101 來自 2026-07-29 讀 Yoast `post-sitemap.xml`，而 391 篇裡只有 19 篇是 07-29 之後才發佈的
> —— 也就是**當時就數錯了**，不是後來長出來的。若在任何文件看到 101，那是舊資料。
> 這與上面那次「250 篇」是同一類錯誤：**拿單一來源的清單當全體**。
>
> ⚠️ 連帶「URL 實例」已由估的約 950 改為**實數 1845**（2026-09-14 建置產物實際計數）。
> 增加的來源有三：文章 800 → 1108、列表分頁（每頁 12 篇，`/blog/` 就有 92 頁）、
> 標籤頁 10 → 393（blog 的 46 個分類壓成 4 個之後全轉成標籤）。

---

## 已定案的決策

由客戶確認，不要重新提案：

1. **全新改版重建**，不是修補現有 PHP 站
2. **`20skinblog.com` 整併進主站 `/blog/`**，保留原 slug。**本專案只負責抓回內文與圖片**（**391 篇**，見下方⚠️）；跨網域 301 不在範圍內，由院方自行處置（見 [docs/01-sitemap.md](docs/01-sitemap.md) 決策三）。
   ⚠️ **71 篇的 slug 被改寫**（WP 用底線，API 只收連字號）——「保留原 slug」靠站內 301 達成，不是放寬 API。理由見 [tools/legacy-import/README.md](tools/legacy-import/README.md)
3. 後台範圍 = **CMS ＋ 權限帳號 ＋ AI FAQ 管理**（不含數據報表模組）
4. **不含線上購物與線上預約** —— `20skinshop.com` 與 `booking.20skin.tw` 僅以外部導流連結存在，不納入 sitemap、不納入後台、不納入內容策略
5. **部署在 Azure**：**Static Web Apps（Standard）＋ 獨立 Azure Functions（Flex Consumption）＋ Blob ＋ Azure SQL**，GitHub Actions **兩條 workflow**。沒有 CDN／WAF 中間層。
   **資源已於 2026-09-11 建立**：訂閱 CSP、區域 `westus2`、資源群組 **`rg-20skin-web-prod`**。
   ⚠️ **SWA 方案由 Free 改為 Standard**（2026-09-11）—— 不是改變主意，是**訂閱裡的 Free 配額已被既有專案用滿**。連帶把單一環境儲存上限從 250 MB 拉到 500 MB。
   🔴 **不要把資源建進 `rg-20skin-prod`** —— 那是**線上預約系統**的正式環境（`booking.20skin.tw`），正是決策 4 排除在本專案外的系統。部署進去會弄壞診所營運中的預約。
   🔴 **儲存體帳戶的名字差一個字，踩到就是寫進預約系統**（2026-09-11 實際踩到）：
   本專案是 **`st20skinweb`**（`rg-20skin-web-prod`）；**`st20skinprod`** 是**預約系統的**（`rg-20skin-prod`）。
   `functions/local.settings.example.json` 原本寫的是後者，照著設定的人整台機器的上傳都會打進預約系統的儲存體。
   正式環境的 app setting 一直是對的，錯的只有本機範本 —— 這種錯**不會有任何錯誤訊息**，SAS 照簽、上傳照成功。
   交付範圍 **SWA ＋ Functions ＋ Blob ＋ 資料庫 schema**（資料庫執行個體由院方自建，見第 8 條）。
   **只有正式環境 —— 不設 staging，也不設 PR 預覽環境**（2026-08-10 定案）。前台與 API 都是 `main` 合併即上線。上線前的驗收對**尚未切 DNS 的正式環境**（`*.azurestaticapps.net`／`*.azurewebsites.net`）做；上線後沒有預演，靠 `main` 分支保護 ＋ CI 檢查 ＋ 部署後 smoke test 三道攔截。**不要在文件裡寫回 PR 預覽或 staging。**
   由平台限制逼出來的例外，**不要當成可以靠設定繞過**：1000 條 301 查 SQL 對照表（SWA 設定檔上限 20 KB）、上傳檔案放 Blob。見 [docs/07-deployment.md](docs/07-deployment.md)
   ⚠️ **`/api/fallback` 已不存在**（2026-09-16）—— 301 改由前台的 catch-all 路由查 API，見決策 6、7。
6. **前端框架 = Nuxt 3 執行期 SSR**，2026-09-16 由 Tim 定案，**翻掉原本的「純靜態 `nuxt generate`」**（2026-08-10 定案）。
   改的理由只有一個：**院方按下發布，下一個請求就要看得到**。靜態版最快也要等 CI 跑完一次全站建置（實測 3 分 11 秒），而那條路還需要一顆 GitHub PAT 與後台一顆按鈕。
   產物形狀：`.output/public`（只有靜態資產）＋ `.output/server`（Nuxt 的 SSR function，Node 22）。
   **前後台仍是兩個 pnpm workspace 套件**：`apps/web`（Nuxt SSR 前台）、`apps/admin`（Vite ＋ Vue 3 的 SPA）。後台 build 產物寫進 `apps/web/public/admin/`，**建置順序先 admin 後 web**。同一個 SWA、同一個網域、後台掛 `/admin/`。
   ⚠️ **原本「不用 SSR」的理由已失效，不要拿它回頭反對**：那個理由是「SWA 會把 `api_location` 指向 `.output/server`，與 `/api/fallback` 互斥」—— 現在 `/api/fallback` 整支刪掉了，301 改由前台的 catch-all 路由查 API（決策 7）。
   ⚠️ **Next.js 仍然不採用**：換框架要把 21 個模板從 Vue 重寫成 React，而 Nuxt 本來就有 SSR 模式。姊妹專案 VicRound 用 Next.js 是因為它是全新專案，不是因為 Nuxt 不行。
   🔴 **代價要一起記住**（實測，2026-09-15）：同一批網址，靜態 0.30–0.45 秒、SSR 0.61–0.74 秒，**大約兩倍**；而那還是資料仍內聯的版本，接上 API 之後每頁再加一次 `Nuxt → Function App → SQL` 的往返。
   見 [docs/07-deployment.md](docs/07-deployment.md) §1
7. **API 只有一處：`functions/`**（2026-09-16 起）。
   **`functions/` → 獨立 Azure Functions App（`api.20skin.tw`）**：**.NET 10 isolated ＋ EF Core（寫入）＋ Dapper（讀取）**。前台、後台與爬蟲要的一切都在這裡，**CORS 由院方自行設定**。Managed Identity 連 SQL／Blob，無密鑰。HTTP 上限 **230 秒**。**前後台共用這一個 App，不拆 `api-admin`／`api-public`**（2026-08-13，見第 10 條）。
   ⚠️ **舊敘述「API 分兩處」已作廢。** `api/`（SWA Managed Function，只有 `fallback` 一支）**2026-09-16 整支刪除** —— 它與 Nuxt 的 SSR function 互斥（兩者都要佔 SWA 的 `api_location`），而它負責的 1000 條 301 已改由前台的 `pages/[...slug].vue` 查 `GET /redirects/resolve`。
   ⚠️ 連帶的收穫：**路徑正規化從兩份變一份**。原本 `api/Fallback.cs` 與 `RedirectHandler.NormalizePath` 各有一份，兩邊分岔的症狀是「後台看得到規則，但線上不轉址」。
   ⚠️ SWA managed function 的 .NET 版本上限（`dotnet-isolated:9.0`）已不再是這個專案的限制 —— 那個位置現在跑的是 Nuxt（`node:22`）。
   🔴 **前台每一個請求都會打這個 App**，它不再只是後台的後端。它掛掉＝全站 503（前台以 5xx 表達，不會退化成 404 或空頁面，見決策 14）。
   PHP 不在 Azure Functions 支援清單內，不要提案沿用舊站語言。
8. **資料庫 schema 由 EF Core migrations 管理，是本專案的產出**（2026-08-10 定案）。院方只提供資料庫執行個體與身分／網路設定。舊敘述「資料庫由院方自建，沒有 migration workflow」**已作廢**。
   三個不可退讓的原則：**絕不在執行期呼叫 `Database.Migrate()`**（走 CI 的 `efbundle`）、**遷移必須向後相容**（先遷移後部署，中間有一段新 schema 配舊程式）、**遷移身分與執行期身分是兩個不同的 SQL 使用者**（前者要 DDL，後者只要 DML）。見 [docs/07-deployment.md](docs/07-deployment.md) §5、§6
9. **上傳檔案一律存 Azure Blob**，由**瀏覽器直傳**（後台向 API 取短效 SAS，不讓檔案流經 Function）。SAS 以 **Managed Identity** 簽發（user delegation key），不存放儲存體金鑰。
   🔴 **上傳發生在「按下表單的儲存」那一刻，不是選檔當下**（Tim 指定，2026-09-17，**不要改回去**）。
   選檔只在瀏覽器裡產生預覽（`apps/admin/src/image-value.ts` 的 `PendingImage` ＋ object URL）。
   ⚠️ 理由不是效能，是**孤兒檔**：選了圖又按取消、或表單其他欄位驗證沒過，舊行為已經把檔案
   commit 進 `media/` 正式路徑，而沒有任何內容指得到它 —— 前端也刪不掉（SAS 是 write-only，
   要刪就得再開一支刪除端點，等於給瀏覽器一個刪 blob 的入口）。連續換三次圖就是三個孤兒檔，
   而 `tools/blob-reconcile` 只能對正式資料庫跑。
   ⚠️ 連帶的施工規則：**驗證 → 上傳 → 送出**，順序不可對調；且「編輯中的圖片值」
   （`SeoDraft`／`SiteSettingsDraft`）與「送給 API 的圖片值」（`UploadedImage`）**型別分開**，
   漏掉上傳那一步要是編譯錯誤，不是執行期送出一個 `{"pending":true}`。
   🔴 **衍生尺寸由 Function 端產，依檔名慣例**（Tim 定案 2026-10-02）：原檔旁固定有
   `{stem}.w480.webp`／`.w800`／`.w1200`／`.w1600`，上傳 commit 時產，刪圖連帶刪（`DeleteImageAsync`）。
   前台不查有沒有，看到 `st20skinweb/media/` 的 jpg／png／webp 就組 `srcset`（`srcsetOf()`）——
   **所以衍生圖缺一張就是破圖**，任何繞過 commit 寫進 `media/` 的檔案都要跑 `tools/image-variants --apply`。
   ⚠️ `UploadedImage.Variants` 一律 NULL，不要因為看到欄位就開始寫它。
   ⚠️ 寬度清單兩份：API 的 `ImageVariants.Widths` 與前台的 `VARIANT_WIDTHS`，改一邊要改另一邊。
   🔴 **上傳完成的圖要投影回那個欄位自己的形狀**（2026-11-12 修）。區塊 JSON 裡的圖有三種形狀
   （`content-image`／`src-size`／`src-wh`，`structured-schema.ts`），而上傳 API 一律回 `{blobPath,url,width,height}`。
   `imageToJson()` 因此把形狀掛在 `PendingImage.shape` 上，`uploadPendingImages()` 上傳完照它轉回去。
   ⚠️ 在此之前後兩種形狀**新上傳的圖一律存錯**：後台預覽正常、存檔成功、前台那張 `<img>` 沒有 `src`
   （正式站品牌理念頁的院區照片踩到）。typecheck、build、兩支 round-trip 都看不到 —— 它們不經過上傳。
   🔴 **任何把 `PendingImage` 放進區塊 JSON 的地方都要過 `imageToJson()`**。第一次修只補到欄位表單，
   漏了內文編輯器的「插入圖片」（`BodyBlocksEditor.insertImage` 直接把 pending 塞進 attrs）——
   症狀是「儲存成功，然後圖就不見了」（存檔後編輯器重載內容，那張圖沒有 `src`）。同日補上。
   ⚠️ 插入的圖一律放在游標所在**那一整塊的後面**：直接 `insertContent` 在表格儲存格裡會把那一格的文字清掉（實測）。
   ⚠️ 本機驗上傳要用關掉同源檢查的瀏覽器（儲存體的 CORS 只放行三個正式來源）；而且**本機與正式共用儲存體**，
   測試只能「新增一張再還原」，不可以在本機換掉或移除既有的圖再發布 —— 那會刪到正式站正在用的檔案。
   ✅ **2026-09-16 起全架構沒有明文的 SQL 連線字串了。** 原本唯一那一個是 SWA 上給 `/api/fallback` 用的唯讀字串，那支 function 已刪除；Nuxt 的 SSR function **完全不碰 SQL**，它只打 API。見 [docs/07-deployment.md](docs/07-deployment.md) §3、§6
10. **前後台同一個 SWA、同一個網域**：`20skin.tw` 前台、**`20skin.tw/admin` 後台**（Nuxt `ssr: false` 的 SPA）。API 則在另一個網域 `api.20skin.tw`，見第 7 條。
   後台路徑 `/admin/` 為客戶指定（2026-08-10），**不要再提案改成非預設路徑** —— 早期文件曾寫 `/manage/`，那是舊版。
   **後台 IP 白名單不做**（院方決定，2026-08-13）—— 技術上做得到（獨立 Function App 支援入站 IP 限制），是院方選擇不採用，**不要重新提案**。**雙因素也不做**（院方決定，2026-09-11）。因此登入防護**只剩登入次數限制一項**，且帳密成為唯一憑證。
   **種子密碼 `Admin@123` 不視為上線阻斷項**（Tim 判定，2026-09-16，**不要再提案更換**）——舊敘述「種子密碼上線前必須更換」已作廢。剩下的防線是 reCAPTCHA v3 與登入次數限制。
   ⚠️ **後台帳號管理頁那塊「安全防線只剩登入次數限制」的常駐紅色警示已移除**（Tim 指定 2026-09-17，**不要再加回來**）——
   它等於每次開帳號管理都在重提「換掉種子密碼」，而那件事已經定案不做；事實本身記在這裡與 docs/02 §4、docs/10 §5，那才是它該待的地方。
   **「首登強制改密碼」也不做了**（Tim 指定 2026-09-17：「密碼設定好就好，管理者不用再另設」）——
   管理者填的那一組就是最終密碼，`AppRouter` 那道 403 閘與登入頁那一關一起移除（**只拿掉一邊會讓舊資料的帳號登得進來卻每支端點都 403**）。
   **密碼長度下限由 8 改為 6**，`AccountHandler.MinPasswordLength` 與 `apps/admin/src/validation.ts` 的 `MIN_PASSWORD_LENGTH` 要一起改。
   **次數限制只以帳號計數**（院方決定，2026-09-14 拿掉來源 IP 維度，**不要再提案加回去**）—— 好處是院內共用同一個對外 IP 時不會一人打錯把全院鎖在門外，代價是**「同一 IP 輪流試多個帳號」（密碼噴灑）擋不到**，那一種只剩 reCAPTCHA v3。
   ⚠️ `LoginThrottles` 的 `Dimension` 欄位與 `ThrottleDimension.IpAddress` **不要跟著拿掉** —— 公開表單（`/contact`、`/questions/miss`）的頻率限制沿用那個維度。連帶確定 API 不拆成兩個 Function App。見 [docs/02-backend-cms.md](docs/02-backend-cms.md) §4、[docs/07-deployment.md](docs/07-deployment.md) §2
11. **設計方向 = `mockup/`（方向 A）**，2026-08-27 客戶選定。白底左右分欄、版面裡的裱框輪播、直角＋細框、暖金 `--accent`，參考 `website-template.jpg`。
   **`mockup2/`（B）與 `mockup3/`（C）落選** —— 檔案保留在 repo 供日後對照，但**不再更新，也不要再提案**。之後所有視覺、切版、元件的討論一律以 `mockup/` 為準。
   動效系統（`.js-anim` 載入序列 ＋ `IntersectionObserver` 顯影）仍是客戶指定保留的部分（2026-08-19），不要動。
12. **單一語系（繁中），不做多語系**，2026-09-11 確認。沒有英文站、沒有語系切換、
   **不要先建架子**：不建 `{Entity}I18n` 側表、不加 `Lang` 欄位或 `(Lang, Slug)` 複合唯一鍵、
   API 不收 `?lang=`、前台不輸出 `hreflang`。日後真要做，是一次獨立改版，不是現在預留幾個欄位就能省下的事
   （對照 [08-database.md](docs/08-database.md) §0 決策二「不預留未定案的欄位」）。
   見 [10-api.md](docs/10-api.md) §2、[09-frontend.md](docs/09-frontend.md) §11。
13. **不做媒體庫**，2026-09-11 客戶指定。上傳不做成「所有檔案」的清單畫面，也沒有挑圖瀏覽器與獨立刪除入口 ——
   **上傳只發生在需要那張圖的欄位裡**，上傳完成就是那個欄位的值，跟著內容一起存、一起送審、一起刪。
   連帶三件事，**都不是疏漏、不要補回來**：
   ① `MediaAssets`／`MediaUsages` 兩張表不存在（**37 張表 → 35 張**），圖片改成擁有者表上的內嵌欄位
   （`CoverUrl`／`CoverBlobPath`／`CoverAlt`／`CoverWidth`／`CoverHeight`／`CoverVariants`，EF Core owned type）；
   ② **一個欄位獨佔一個 blob，不跨內容去重**，blob 名稱是隨機唯一值而非內容雜湊 ——
   沒有 `MediaUsages` 之後「還有誰在用這個檔案」無從查起，去重會讓「換圖就刪舊檔」變成可能刪掉別人正在用的檔案；
   ③ **只收圖片**（非圖片檔案在後台沒有欄位可以承接），且**換圖與移除是真的刪檔**，
   因此**版本還原救不回已刪除的圖片**。
   後台畫面 31 → 30（「資產／媒體庫」整個拿掉）。
   見 [08-database.md](docs/08-database.md) §0 決策四、[11-backend-design.md](docs/11-backend-design.md) §9、[02-backend-cms.md](docs/02-backend-cms.md) §4。


14. **前台內容一律來自資料庫**，2026-09-11 完成搬遷；**後台 2026-09-12 接上真 API**。
   🔴 **2026-09-16 起鏈路改成執行期取值**：
   `資料庫 →（Dapper 唯讀）→ API 公開端點 →（算繪當下取得）→ HTML`。
   舊敘述「建置期內聯、執行期不查詢不讀檔」**已作廢**。
   `apps/web/app/data/*.ts` 仍是**形狀轉接層**（欄位怎麼排、叫什麼名字是前台的契約），
   只是資料來源由內聯的 JSON 換成 API —— 那 2397 行的對映幾乎沒有改，
   因為端點刻意回傳與匯出相同的 `ContentRecord` 形狀（逐筆比對驗證過）。

   🔴 **SSR 取到的資料進 payload，hydration 時瀏覽器不再打 API**（2026-10-02，`useContentApi.ts` 的 `fetchEnvelope`）。
   在此之前 setup 在瀏覽器重跑會把 API 整輪再打一次，**那一輪失敗就把算繪好的頁換成 503 ＋ `noindex`**
   （CORS 少一個來源、API 逾時一次都會觸發，而 Googlebot 會執行 JS）。
   ⚠️ 已經包 `useAsyncData` 的呼叫要傳 `hydrate: false`，否則同一份資料在 payload 裡出現兩次；
   **新寫的頁面不要再包 `useAsyncData`**。⚠️ 代價是 HTML 變大（gzip 約 65–75 KB），
   所以**清單或卡片不要取內文**（`recordsByIds()` 已丟掉 `bodyBlocks`）。
   🔴 **頁面只用到一點，就不要載整包**——SSR 取過的一切都會跟著 HTML 送出去：
   查分類用 `loadCategoryTerms()`（不是 `loadUnit(UNIT.term)`，那包 393 筆標籤）、
   只要連結用 `unitIndex()`、只數數量用原始清單而不是 `getTreatments()` 這種會組整套物件的函式、
   醫師的文章清單只有 `findDoctor()` 會帶（`getDoctors()` 的 `articles` 一律是空陣列）。

   ⚠️ **同一個請求內只取一次。** 一頁常有三四個模組都要 `term`（療程要分類、
   文章要標籤、FAQ 要分類），去重掛在 `useNuxtApp()` 上 —— **掛在模組層級會變成
   跨請求共用**，那等於又回到「內容要等重啟才更新」。

   🔴 **「拿不到」與「查不到」一定要分開。**
   頁面的主體內容連不上 API → **503**；裝飾性資料（選單、熱門標籤、全站設定）→ 降級。
   ⚠️ 兩者都回 `null` 的話，內頁在 API 掛掉時會變成 **404** —— 那是對搜尋引擎說
   「這一頁永久不存在」。2026-09-15 實測過：把 API 停掉，`/clinics/siji/` 當場變 404。
   ⚠️ 回 200 配空畫面更糟：Google 可能把空殼收進索引。

   🔴 **「值不值得被索引」全專案只有一份判斷**（`functions/Common/Indexability.cs`）。
   它同時決定「頁面輸出不輸出 `noindex`」與「收不收進 sitemap」。
   ⚠️ 兩邊各判一次的下場已經發生過：2026-09-15 發現 sitemap 收了 29 個 `noindex` 網址。
   ⚠️ **把 sitemap 改成執行期並不會自動解決它** —— 那只消除了時間差，判斷仍在兩處。

   ⚠️ **不做快取**（Tim 定案 2026-09-16）。每一個請求都會打 API 與 SQL，包含爬蟲 ——
   Googlebot 爬 1161 條網址就是 1161 次完整往返。上線後看實際負載再決定要不要加。
   ⚠️ SWA 的 CDN **沒有清除 API**，所以快取一旦加上就不是「即時」了；真要加，
   正確的位置是應用程式層的資料快取＋發布時主動失效（VicRound 的做法），
   而在 SWA 的多執行個體下那需要共用儲存（Blob），不能用記憶體。
   ⚠️ 公開端點讀的是**已核准的版本快照**，不是 `ContentItems` 的即時欄位 ——
   兩種錯法都是災難（編輯已上線的頁面會 404／未審核的編輯直接上線）。

   🔴 **哪些欄位可以用即時值蓋掉快照，有明確規則**（`PublicContentHandler.ShapeAsync`）：
   **結構性的用即時值**（`urlPath`／`slug`／`sortOrder`／`includeInSitemap`／`updatedAt`）——
   網址必須與路由實際提供的一致，否則站內連結會指到不存在的頁；
   **內容性的用快照**（`title`／`summary`／`fields`）。
   這份清單與 `tools/content-export` 的覆寫一致，那是搬遷時用 golden-diff 驗過的行為。
   ⚠️ **2026-09-16 實際踩過**：SSR 改版時多蓋了一行 `snapshot["title"] = row.Title`，
   於是「在後台改標題、還沒送審」就直接上線。反證很乾淨 ——
   migration `RenameMakeupStylePageTitle`（09-14）只改了 `ContentItems.Title`，
   靜態版線上到 09-15 覆核時仍是舊標題（正確），SSR 版卻在沒有人重新發布的情況下換掉了。

   🔴 **站內搜尋比對的是 `ContentItems.SearchText`（純文字），不是快照**
   （`Common/SearchTextBuilder.cs`）。那是**衍生資料**，只在發布時由已核准快照重算。
   ⚠️ 直接對快照做 `LIKE` 在正式環境是 **23–24 秒**（Azure SQL Basic／5 DTU），
   而本機 SQL Server 只要 1.2 秒 —— **效能結論不要拿本機數字下**。
   ⚠️ 4000 字上限是「搜得到多少」換「搜多久」，放寬前先對正式環境量過。
   ⚠️ **版面留在前台**（`app/data/_presentation.ts`）：英文小標、圖示、
   JSON-LD 的固定描述這類設計稿決定的字串不進資料庫。判斷標準是「院方會想改它嗎？」
   ⚠️ **內容圖在 Blob，版面素材在建置產物**。路徑是決定性的
   （`media/{yyyy}/{MM}/{32hex}{ext}`），所以上傳與匯入可以分開跑、重跑安全。
   🔴 **雜湊的輸入是「用途｜原始檔名」，而原始檔名只存在 `tools/content-import/image-sources.json`。**
   內容搬進資料庫之後，`app/data/*.ts` 的圖片欄位已經是 Blob 網址 —— 拿它的檔名去算
   會得到一個全新的路徑，於是資料庫指向的檔案根本不存在（**前台全部破圖，而建置與匯入
   都不會有任何錯誤**）。`images.mjs` 因此一律以那份對照表為準，`src` 只是退路。
   ⚠️ 搬遷正確性靠 `tools/content-import/golden-diff.sh` 把關 ——
   它比對重建後的 107 頁與搬遷前的黃金樣本。
   ⚠️ **首頁版位讀的是「首頁那筆 Page 已核准的版本快照」，不是 `HomeSections` 即時表**
   （docs/08 §G-2、docs/11 §8）。那兩張表是**工作副本** —— 直接讀它等於「編輯者拖一拖版位、
   還沒送審，下一次建置就上線了」，核准這道關卡整個被繞過。連帶：匯入腳本寫完版位
   **必須重新發布首頁**，否則快照裡的版位是空的，前台首頁會是「七個版位都在、但每個都沒有內容」。
15. **機器人驗證＝reCAPTCHA v3**，2026-09-12 定案。套用於 `POST /contact`、
   `POST /questions/miss`、`POST /auth/login` 三支對公網開放的寫入端點。
   ⚠️ **介面與欄位命名不帶供應商名稱**（`IBotCheckService`、`botCheckToken`）——
   換成 Turnstile 時只有一個檔案要改，不要讓 `recaptcha` 這個字漏進 Handler 或 DTO。
   ⚠️ **v3 不會擋下任何人**，它只回 0.0–1.0 的分數 —— 門檻、`action` 比對、
   「連不上時怎麼辦」三件事缺一不可，規格見 [docs/10-api.md](docs/10-api.md) §5.1。
   ⚠️ **連不上 Google 時放行，不是擋下** —— 擋下的代價是「院方收不到病人詢問」
   與「後台整個登不進去」。放行只發生在傳輸層失敗；Google 說「不是人」時一律擋下。
   🔴 **三個地方的金鑰要一起設**（Function App 的 secret ＋ 兩個前端的 site key），
   只設一邊會讓所有送出都被擋，而錯誤訊息指不到原因。
16. **後台的權限判斷以 API 發下來的 `permissions[]` 為準**，2026-09-12 定案。
   `apps/admin/src/permissions.ts` **不再自己用角色推導**一份權限表 ——
   角色權限可以在後台畫面上改（`PUT /admin/role/{id}/permissions`），
   前端那份推導表在那一刻就過期了，而且不會有任何徵兆。
   權限碼一律用 docs/08 §A-2 的 **28 列**（`content.{unit}.edit` 這種），
   `{unit}.view`／`review.decide`／`user.*`／`setting.*` 全是舊命名。
   ⚠️ 31 是舊數字 —— `content.submit`／`review.approve`／`review.reject` 已於 2026-09-17 刪除（決策 20）。
   ⚠️ 這仍然只管「按鈕出不出現」，**不是安全邊界** —— 擋得住的授權在 API 的 `AppRouter`（預設拒絕）。
17. **內容欄位的「區塊 JSON」在後台一律是表單，不是讓人手打 JSON**（2026-09-17）。
   22 個欄位（療程 7／困擾 5／醫師 2／據點 2／案例 1／分類 1／文章內文／頁面內文／
   **首頁主視覺輪播**）
   由 `apps/admin/src/units/schemas/*.ts` 宣告形狀，`StructuredField`／`StructuredNode` 遞迴渲染。
   🔴 **那份宣告是第二份形狀定義，真實來源是前台的型別**（`apps/web/app/data/*.ts`）。
   抄錯不會有編譯錯誤 —— 症狀是前台那一區**靜默消失**（`parseBlocks` 回 fallback，HTTP 仍 200）。
   改任一邊都要跑 `node --experimental-strip-types --import ./tools/content-roundtrip/register.mjs tools/content-roundtrip/check.mjs`。
   🔴 **兩條寫入路徑，弄錯都是靜默的**：19 欄走 `JStr` 要送 **JSON 字串**（送物件會被寫成 NULL）；
   文章與頁面的 `bodyBlocks` 要送 **物件／陣列**。規則宣告在欄位的 `wire` 上，**不要在序列化那裡 if 單元名**。
   ⚠️ **schema 沒描述到的鍵一定要原樣保留** —— 560/1083 篇文章的段落帶著前台不讀的 `runs`，
   用 schema 重建物件就會永久消失。寫入一律 `{ ...原物件, [key]: v }`。
   ⚠️ ~~段落是純文字~~ —— **2026-11-18 起內文有行內格式**，見決策 36。
   做法是結構化的 `runs`、不是 HTML，所以仍然**不需要** HTML 淨化。
   ⚠️ `page.bodyBlocks` **依 slug 分派**（那六頁的 `SystemKey` 是 null）。其餘頁面**刻意沒有 schema**，
   走原始 JSON 模式 —— 硬套一份的結果是「表單看起來正常、填了、前台什麼都沒變」。
   🔴 **「表單／進階：直接編輯 JSON」的切換鈕 2026-09-18 移除**（Tim 指定：「只接顯示表單的
   部分就好，進階直接編輯 JSON 客戶不會用」）。**拿掉的是入口，不是原始模式本身** ——
   那個 textarea 仍會自己出現在兩種情況：沒有 schema（上一段那些頁面）、以及既有資料
   parse 不出來或最外層型別對不上。**不要跟著把 textarea 拿掉**：那兩種情況下它是唯一
   看得到也改得到那份資料的地方，少了它畫面會是一個空表單，一按儲存就把原值蓋掉。
   ⚠️ `validation.ts` 對原始模式的 JSON 語法檢查**要留著**，那兩種情況送出的仍然是字串。
   🔴 **SEO 區塊的「結構化資料覆寫（進階，JSON）」同理，2026-09-18 起預設不顯示**
   （Tim 指定：「JSON 客戶肯定不會輸入」）。它與上面那些「編了不生效」的控制項**不同** ——
   它是真的會生效的：填了就**整段取代**那一頁自動產生的 MedicalWebPage 與麵包屑
   （`usePageHead` 的覆寫分支）。所以拿掉的仍然只是入口：
   **這一筆已經有值時 textarea 照樣出現**（`EditPage.vue` 的 `showStructuredData`），
   否則既有的覆寫會變成看得到症狀、卻找不到也改不掉來源。
   🔴 那個判斷綁 `record`（伺服器版本）**不可以綁 `seoForm`** —— 綁表單的話，
   使用者把內容刪光的那一刻整格欄位就消失，人還在編輯中。清空後按儲存才收起來。
   ⚠️ 它**做不成表單**：JSON-LD 的欄位由 `@type` 決定，宣告不出一份 schema；
   而該有的結構化資料 21 個模板本來就各自自動產生了。零筆資料有值（2026-09-18 實查）。
   ✅ **文章、困擾、案例的內文 2026-11-11 起不再走區塊表單**，改成單一編輯器，見決策 32。
18. **後台不收「一整段程式碼」**（2026-09-17）。追蹤碼欄位只收 GA4／GTM 的**識別碼**
   （`G-XXXXXXXX`／`GTM-XXXXXXX`），由前台套官方 snippet 模板。
   🔴 收整段 `<script>` 等於**任何能改設定的人都可以在全站每一頁對每一位訪客執行任意 JavaScript**，
   而設定類不走審核也不留痕（docs/08 §I），後台又沒有 IP 白名單與雙因素（決策 10）。
   ⚠️ 代價：Meta Pixel 這類非 Google 的工具貼不進來。那要**另開一個設定鍵**並在該鍵上明確記錄
   「等同給予全站 JS 執行權」，**不是靠放寬追蹤碼這一欄**。
   ⚠️ 連帶：`usePageHead` 輸出 JSON-LD 一律走 `serializeJsonLd()`（把 `<` 換成 `\u003c`）——
   `JSON.stringify` 不跳脫 `<`，而「結構化資料覆寫」是院方編得動的欄位。由
   `pnpm --filter web verify:seo-head` 把關。
19. **九個內容模型的編輯畫面只有「草稿」與「已發布」兩個狀態**（Tim 定案 2026-09-17：
   「送審太複雜，只需要草稿跟發佈就好」）。右側工作流側欄整個移除：
   **發布／取消發布在標題列**、排程與刪除在**右欄**。
   ⚠️ **版面 2026-09-18 再調一次**（Tim 指定「表單右邊會有一整區空白」）：排程與危險區
   由頁尾搬回右欄（`.adm-editor-layout` ＋ `.adm-editor-side`，sticky，300px）——
   主欄壓在 960px 之後右邊本來就空著一整條。
   🔴 **搬回來的是版面，不是工作流**：右欄沒有送審、沒有審核、沒有版本歷程，
   `.adm-workflow` 那組樣式也沒有復活，**不要往裡面加東西**。
   🔴 刪除因此**不再「要捲到底才看得到」**。防護改成三件事一起在：與儲存（綠）、
   發布（藍）不同色、不同寬、隔一整段距離（右欄的 gap 比卡片之間更寬），
   加上送出前的 `window.confirm`。少任何一件都會變回「差一格就刪掉一整筆內容」。
   ⚠️ **標題列 2026-09-18 起釘在頂端**（Tim 指定：「不要跟著被滑走」）——
   `.adm-editor > .adm-page__head` 是 sticky，發布與儲存捲不走。
   🔴 那個 `>` 不可省：`.adm-page__head` 在首頁版位那一頁還被當成**卡片內**的標題列用，
   少了直接子選擇器，七張卡片的標題會各自變成 sticky。
   🔴 右欄的 sticky 頂端要讓開它，而標題列的高度會變（標題換行、視窗寬度）——
   由 `src/sticky-head.ts` 量出來寫進 `--adm-page-head-h`，**不要改回寫死的數字**。
   ⚠️ **拿掉的是這個畫面的入口，不是機制** —— `POST /admin/{unit}/{id}/submit`、
   `ContentReviews`、審核佇列畫面與**首頁版位的送審**都還在（理由同「版本歷程」那次：
   端點留著沒有害處，而既有卡在「審核中」的資料仍然要有辦法放行）。
   🔴 **`canEditBody` 的「狀態 2 鎖定本文」不可以跟著拿掉** —— API 對審核中的內容
   一律拒絕更新，前端放行只會換來一個看不懂的 409。
   🔴 **代價**：沒有 `{unit}.publish` 的角色（內容編輯）在畫面上已經無法把內容送上線，
   要由有發布權的人打開那一筆按「發布」。見 [docs/02-backend-cms.md](docs/02-backend-cms.md) §4。
   ⚠️ 連帶：兩顆儲存按鈕靠右、移到白底卡片外、改成綠色 —— 原本的品牌藍與區塊 JSON
   欄位的「表單／進階 JSON」切換鈕同色，分不出哪一顆是存檔。**發布維持藍色**。
   ⚠️ 那組切換鈕 2026-09-18 已移除（決策 17），但**儲存不要改回藍色**：現在的分工是
   「綠＝留在後台、藍＝對外」，而那兩顆就並排在標題列上。
   ⚠️ 標題列與下方卡片之間那條分隔線畫在 `::after` 上，線的下面還有一段留白算在標題列
   自己的 `padding-bottom` 裡（Tim 指出 2026-09-18「灰線跟白色表單區塊黏在一起」）。
   🔴 **不可以改回 `border-bottom`，也不可以改用 `margin-bottom`** —— 標題列是 sticky 的，
   margin 不跟著釘住，一捲動卡片就又貼回線的下面。連帶右欄的 sticky 頂端不再另外加 sp-4。

20. **送審與審核者整層不做**（Tim 指定 2026-09-17）：「審核者跟審核佇列都不用，簡單一點」。
   範圍是**畫面、端點、權限碼、角色四層一起拿掉**，不是只藏畫面：
   審核佇列畫面與儀表板的「待審核／我的退件」、`POST /admin/{unit}/{id}/submit`、
   `GET|POST /admin/review/*`（含 `ReviewHandler`、`ReviewReadService`）、
   `content.submit`／`review.approve`／`review.reject` 三個權限碼（**31 → 28**）、
   「審核者」角色（**5 → 4**），以及首頁版位那一套自己的送審／核准／退回。
   🔴 **「內容編輯」因此拿到九個 `content.{unit}.publish`**（Tim 選定）——
   握有 publish 的角色只有審核者，不移交的話**全院只剩超級管理員能讓任何內容上線**。
   ⚠️ 這等於**刻意放棄「發布權與編輯權分離」**，docs/02 §4、docs/10 §4 的舊敘述已作廢。
   醫療廣告法規相關敘述請以主管機關函釋及院方法務意見為準。
   ⚠️ **為什麼端點不能像「版本歷程」那樣只拿掉畫面**：送審會把內容推進 `Status = InReview`，
   而那個狀態下 API 一律拒絕更新 —— 沒有核准端點的話，內容會卡死在**編不了也上不了線**的狀態。
   既有卡在該狀態的資料仍救得回來（`PATCH .../publish` 不檢查來源狀態）。
   ⚠️ **權限碼的 Id 沒有往前補，19–21 留成空號。** `RolePermissions` 是後台畫面改得動的資料，
   renumber 會讓「原本指著 22（`seo.edit`）」的手動列**靜默變成** `page.legal.edit`。
   ⚠️ `ContentReviews` 表與 `ContentStatus.InReview` **保留**（沒有人再寫入），拆掉要一支 migration。
   ⚠️ 高風險字詞的編輯器提示**也於 2026-11-11 拿掉**（Tim 指定：「這種偵測不需要」）。
   `RiskTerms` 表與 `GET /admin/risk-term` 留著 —— AI 問答的輸出護欄（決策 28）仍讀它。

21. **清單的拖曳排序＝當頁內重新分配**（2026-09-17）。
   ⚠️ 適用的是**內容清單與導覽選單兩個畫面**——首頁版位編排的把手 2026-09-18 拿掉了（見決策 23）。送出的是「當頁那幾筆**原本佔住的
   那幾個排序值**」的重新分配，不是整個單元的順序，也不是陣列索引。因此與單元大小無關
   （分類與標籤 406 筆、案例都拖得動），篩選中也成立；代價是**不能跨頁搬移**。
   🔴 **前提是排序值不重複** —— migration `NormalizeSortOrder` 把每個型別重編成 0..n-1
   （值就是現在算出來的順序，**顯示順序不變**），`ContentHandler.CreateAsync` 也改成新增時
   取 `MAX(SortOrder)+1`；少了後者，正規化之後每一筆新內容都會插到整個單元的最前面。
   🔴 **明確指定的排序值若已被佔用，後端把後面的往後挪一格**（`ContentHandler.MakeRoomForSortOrderAsync`，2026-11-12）。
   編輯頁的「排序值」是可以自由輸入的數字，在此之前後端照單全收 —— 正式站查到「分類與標籤」4 筆撞號
   （四種類型共用一組號碼，院方想的是「療程分類裡的第 2 個」），撞號的那幾筆拖了等於沒拖、沒有任何訊息。
   連同 migration `RenumberSortOrder` 再正規化一次（顯示順序不變）。新增、更新、版本還原三條路都過這一道；
   挪動不動 `UpdatedAt`（sitemap 的 lastmod 讀它）。
   ⚠️ `adminApi.content.sort()` 的 `sortOrder` 由呼叫端決定 —— 退回用陣列索引的話，
   在第 3 頁拖一次就會把那 20 筆整批洗到最前面，而畫面上看起來完全正常。
   🔴 **文章不給拖**（`listSortable: false`，Tim 定案）：前台 `/blog/`、分類頁、標籤頁一律
   `sort=latest`（發布日期新到舊），`SortOrder` 只影響「某位醫師的文章」那一區 ——
   給把手等於給一個前台看不到效果的假功能。**不要因為「其他單元都有」就加回去。**
   ⚠️ 連帶：**後台的文章清單依顯示日期新到舊排**（Tim 指定 2026-11-18，`ContentReadService.ListAsync`），與前台同一條；
   其餘單元仍是 `SortOrder`。挑選器（首頁「最新文章」）走同一支端點，也跟著是新的在前。
22. **後台清單與編輯頁的往返行為**（2026-09-17）：編輯頁的「回到清單」回到**進入時**的
   頁碼與篩選（`src/list-state.ts` 模組層記憶 ＋ 返回連結帶 `?restore=1`）。
   🔴 **還原要在 setup 這一層、任何 watcher 註冊之前做完**，不可以放進 `onMounted` ——
   那支 `immediate: true` 的記憶 watcher 會在 setup 當下先用新實例的預設值蓋掉記憶。
   ⚠️ 不放網址列是刻意的：這份記憶只服務「編輯頁 → 按返回」那一段來回，不跨越重新整理。
   （原本的理由「重新整理就是登出」已因決策 25 失效，但結論不變 ——
   重整之後這份記憶是空的，畫面回到預設清單，那是預期行為。）

25. **後台重新整理不再登出**（Tim 定案 2026-09-18）：**refresh token 放 `sessionStorage`**，
   開頁時先用它換回一組憑證與身分（`main.ts` 的 `restoreSession()`），換完才掛載 app。
   **access token 仍然只放記憶體**，那一顆寫進任何瀏覽器儲存都不行。
   🔴 **是 `sessionStorage` 不是 `localStorage`** —— 分頁關掉就沒了，
   換到的是「重整不登出」而不是「這台機器永久登入」。
   🔴 **還原必須在 `mount` 之前 await 完**：路由守衛只看 `isAuthenticated()`，
   換發還沒回來就掛載＝每次重整先閃一下登入頁。
   🔴 **`/auth/logout` 要把 refresh token 送進 body**（原本送的是 `{}`，等於空操作）——
   憑證會被持久化之後，「登出沒有真的撤銷」才開始有後果。連帶：登出要**先同步清掉
   `sessionStorage` 那一份**，再打撤銷端點（記憶體那份得留著，那支端點要 Bearer）。
   ⚠️ 代價：一次 XSS 可以拿走 refresh token（30 天），而後台沒有 IP 白名單也沒有雙因素
   （決策 10）。接得住的只剩後端的輪替 —— 舊 token 一被重用就撤銷該使用者全部憑證。
   ⚠️ 換發端點回的是完整的 `TokenResponse`（含 `permissions[]`），所以還原**不需要**另一支
   `/auth/me`；但**權限一定要跟著更新**，只還原 token 會讓剛被改掉角色權限的人繼續看到舊畫面。
   ⚠️ 已知邊角：**複製分頁會連 `sessionStorage` 一起複製**，兩邊各自換發會觸發「重用即全撤」。
   ⚠️ docs/09 §8、`src/api/http.ts`、`src/auth.ts` 舊敘述「重新整理分頁就會登出，這是設計行為」
   **已作廢**，不要照著它把 token 改回純記憶體。

23. **首頁主視覺輪播（hero banner）改由後台維護**（Tim 指定 2026-09-17）。
   形狀是 `{image, caption}[]`，存在 `HomeSections.Settings`；後台用九個內容模型同一套
   `StructuredField` 渲染（schema 在 `apps/admin/src/units/schemas/home.ts`，決策 17 同一條規則）。
   ⚠️ 在此之前那一區是一段「要換圖請洽工程」的警告 —— 因為舊表單假設它是
   `{headline, ctaLabel, images[]}` 這種**物件**，而正式資料是陣列。
   🔴 **最外層必須是陣列**：壓成物件就是前台 `(settings ?? []).map()` 丟
   `.map is not a function`、**整個首頁 500**（2026-09-17 正式站踩過）。
   🔴 **主標題、英文小標、「立即預約」按鈕仍然寫死在前台**（決策 14：版面留前台）——
   舊表單那幾個欄位**前台從來沒有讀過**，已移除，**不要補回去**。
   🔴 **`specialties`（八大專科入口）的挑選器整個拿掉**（Tim 指定）：它存進 `HomeSectionItems`，
   而前台讀的是 `settings` 那八列（正式資料 items 是 0 筆）—— 挑了、存了、發布了，
   首頁完全沒有變化。`HOME_SECTION_META` 的 `targetUnit` 因此由 `'concern'` 改成 `null`。
   ⚠️ **`settings` 仍然原樣往返**（`rawSettings`）：少了那條，一次存檔就把那八個入口
   連同圖示清成 null。那八列帶著 `slug` 與 `urlPath`，要跟困擾頁的網址對得上，
   所以也不宣告 schema —— 要開放的正解是做成困擾內容的挑選器並改前台去讀 items，
   那是獨立的一件事。
   ✅ **2026-10-01 已做，但做成「自動列出全部困擾」而不是挑選器** —— 那八列正好是
   全部 8 個困擾、順序也相同，等於決策 30 的同一個形狀（第二份名單與順序），不是策展。
   前台改讀 items、API 的 `AutoSections` 加上 `specialties → Concern`，圖示由
   `_presentation.ts` 的 `concernIconFor()` 依 slug 對照（與困擾總覽頁同一份）。
   ⚠️ 舊的 `settings` 八列**留著不刪**（理由同決策 29：切回來時還在），仍原樣往返。
   🔴 **每張卡片的「版位標題／副標」兩格輸入也拿掉**（Tim 指定）：`putSections` 從來
   沒有送過它們，而前台那兩行字來自 `app/data/_presentation.ts`（決策 14）——
   打了字、按了儲存、什麼都不會發生。版位叫什麼看卡片標題那一行即可。
   ⚠️ **換圖不會刪舊檔**：版位設定沒有走內容模型那條「發布時清掉上一版獨有的 blob」的路，
   孤兒檔靠 `tools/blob-reconcile` 離線對帳。寧可多留檔案，也不要刪到已發布快照還指著的圖。
   ⚠️ **2026-09-18 起它自己佔右欄**（Tim 指定：右邊那一整片空白拿來放主視覺）——
   主欄是其餘六個版位，右欄 400px 放輪播（`.adm-editor-side--hero`）。
   ⚠️ 那六個裡真的還有挑選器的只剩兩個（精選療程、最新文章）——
   八大專科入口、醫師與據點改成自動列出全部（決策 30；八大專科入口 2026-10-01）。
   🔴 **品牌理念摘要的挑選器 2026-10-01 拿掉**（Tim 指定）：前台那一區的文案、圖、連結
   全部寫死在 `index.vue`，**從來沒有讀過挑的那一頁**（同決策 24 的 Logo、NAP）。
   它仍可拖曳與開關（前台有讀）；自存的 items 照樣往返、不刪。**不要把挑選器加回來** ——
   要讓院方改得到那一區，是改前台去讀那一頁，那是獨立的一件事。
   🔴 右欄**不 sticky**：它是這一頁最高的卡片，sticky 會把下半截釘在畫面外。
   🔴 **輪播圖的圖片節點帶 `deletesOldFile: false`**：版位設定的圖換掉**不會**被刪
   （沒有走內容模型那條「發布時清掉上一版獨有 blob」的路），少了這個旗標，
   `ImageField` 會顯示一句與事實相反的警告。畫面上**不寫刪不刪**，只留建議尺寸
   （Tim 指定：「不用寫，只要有建議尺寸就好」）。

   🔴 **這一頁 2026-09-18 再拿掉兩個「編了不生效」的東西**（Tim 指定，與決策 21、
   與「版位標題／副標」那次同一條理由）：
   ① **拖曳把手** —— 前台**根本不讀版位順序**：`apps/web/app/pages/index.vue` 的七個
   `<section>` 是寫死的先後，`sortOrder` 只有後台自己看得到；
   ② **「在首頁顯示這個版位」核取方塊** —— 關掉**只會讓那一區變空**，區塊本身照樣渲染
   （那個 `<section>` 沒有 `v-if`），前台會留下一塊只有標題與英文小標的空白區，比關掉更糟。
   ⚠️ **兩個欄位的值都還照讀照送**（`isEnabled`／`sortOrder` 原值回去），只是畫面上沒有入口能改。
   正式與本機的七個版位目前**都是 enabled**（2026-09-18 實查），所以沒有「關掉了卻開不回來」的資料。
   ⚠️ 要讓它們真的生效，是**改前台**（照 `sortOrder` 排、`isEnabled=false` 就整個 `<section>` 不渲染），
   不是把後台的控制項加回來。
   ✅ **2026-10-01 前台改好了，兩個控制項因此回到後台**：`index.vue` 依 `SECTION_ORDER`
   渲染主視覺以下六區，關掉的那一區整個 `<section>` 不出現；底色交錯（`section--alt`）
   改成依實際位置計算。🔴 **主視覺不參與**：固定在最上面、永遠渲染（全頁唯一的 `<h1>`
   在裡面），後台它沒有把手也沒有開關。🔴 後台排序值**從 1 編起、主視覺固定 0** ——
   同樣從 0 編會跟主視覺撞號，`putSections` 先排序再取陣列位置，撞號時順序看排序穩定性。
   ⚠️ 兩者都隨首頁快照走，**要按發布才生效**（與醫師、據點那種即時值不同）。

27. **後台文案不放工程原理，也不放內部風險備註**（Tim 指定 2026-09-18：
   「後台還有沒有像這種太過技術的欄位跟說明呢」，接續決策 17 那一次的判準）。
   三條規則：
   ① **程式與資料庫的名字不出現在畫面上** —— `IsSystemLocked`、`NOT NULL`、
   `CaseImages`／`DoctorSchedules`、`canCreateTerm()`、`term.edit`、`409 CONFLICT_STATE`、
   `Blob`、首頁版位的 `sectionKey` 全部換成人話；
   ② **「為什麼要這樣設計」不寫在後台** —— `staticwebapp.config.json` 的 20 KB 上限、
   catch-all 路由、Application Insights、`X-Robots-Tag` 這些屬於 CLAUDE.md 與 docs/，
   後台只留「你在這個表單裡會踩到什麼」（例：不可用萬用字元、帶 `#` 的網址建不了規則）；
   ③ **內部風險備註不常駐在客戶畫面上** —— 「設定類不留痕」「沒有雙因素」這類事實
   記在文件裡，同帳號管理那塊紅色警示的處理（決策 10）。
   ⚠️ **英文術語不是一律禁止**：`Slug`／`Canonical`／`Meta Description` 改成
   「網址代稱（Slug）」這種中文在前、原字在括號裡的寫法 —— 院方要對外查資料、
   要跟工程端講同一件事時，那個字仍然得認得。GA4／GTM 這種產品名照留。
   🔴 **這一次真正要記住的不是措辭，是三處「文案沒跟上決策」**：
   角色頁寫「五個角色」（決策 20 已剩四個）、首頁版位寫「這裡只能開關與調整順序」
   （決策 23 兩個入口都拿掉了）、sitemap 設定寫「建置期算出來」（決策 6 起是執行期）。
   **文案是決策的第四個副本**（前三個是程式、CLAUDE.md、docs/），改決策時最容易漏掉它。
   🔴 最嚴重的那一個甚至不只是文案：角色頁的規則檢查寫死「內容編輯不該有發布權」，
   於是**對正確的設定顯示紅色警告並要人移除** —— 照做就是全院只剩超級管理員能發布
   （決策 20 刻意把發布權移交給內容編輯）。已改成反過來檢查「內容編輯少了哪幾種發布權」。

24. **全站設定不做 Logo 上傳**（Tim 指定 2026-09-17：「直接使用網站的 logo 就好」）。
   站徽是版面素材（決策 14 的判準），前台三處（`SiteHeader.vue`、`SiteFooter.vue`、
   首頁 JSON-LD 的 `Organization.logo`）一律指向建置產物的 `/assets/logo.jpg`。
   🔴 **那個欄位在此之前是「傳了也沒有用」** —— 檔案真的進 Blob、`site.logoImage` 真的被寫入，
   而前台一個像素都不會變。設定畫面改成顯示目前這張標誌加一句說明。
   ⚠️ 設定鍵 `site.logoImage` **留在資料庫**（拿掉要一支 migration，而它沒有害處），
   `PUT /admin/setting` 只更新呼叫端明確送上來的鍵 ——
   **不要因為看到它還在，就把上傳欄位加回去**。要換標誌是換那張圖檔並重新部署。
   ⚠️ **同一個形狀的第二例：全站設定的「院所資訊（NAP）」2026-10-01 拿掉**。
   它寫設定鍵 `nap.json`，而前台的頁尾、據點頁、首頁、聯絡我們**一律讀據點內容**
   （`navigation.ts` 的 `getClinicNap()`）—— 改了不生效，畫面上的「與據點頁一致」檢查
   比對的是一份沒有人讀的資料（導覽選單頁還把它標成「頁尾顯示」）。當時只留一句
   「請到據點修改」，**2026-11-12 連那張卡片也整區拿掉**（Tim 指定）。鍵 `nap.json` 留在資料庫，理由同 `site.logoImage`。
   連帶：前台比對 NAP 改用 **slug**（原本比名稱，名稱一改電話地址就整組變空）。

26. **後台的挑選器選項「打開才載」，而且只載第一頁**（2026-09-18）。
   `RelationPicker` 原本在 `onMounted` 就把**整個目標單元**抓回來
   （`taxonomy.unitOptions()` 會翻頁抓完），而使用者十次有九次不會動那個欄位。
   🔴 **首頁版位編排實測 35 次請求，其中 24 次是文章**（1100 筆 ÷ 100 ＝ 12 頁，載兩次：
   一次配標題、一次給挑選器），改完剩 **3 次**。
   🔴 **版位項目的標題 API 早就一起回來了**（`HomeSectionItemDto.ContentTitle`）——
   舊寫法丟掉它，再拿 id 去把整個單元抓回來配標題。**不要再建那種標題快取。**
   ⚠️ 超過一頁（文章 1100、標籤 406）時挑選器改出現**關鍵字搜尋框**
   （`taxonomy.unitOptionsPage`，單次 100 筆）—— 塞 1100 個 `<option>` 的下拉本來就不是能用的介面。
   ⚠️ 打字要 debounce（300ms）：每個字元打一次 API，在 Azure SQL Basic 上就是一串互相追著跑的請求。
   ⚠️ 選項載不回來要**說出來**（原本連 try 都沒有）—— 空的下拉會被讀成「沒有東西可選」。

28. **站內 AI 問答＝Gemini ＋ Blob 單檔向量索引 ＋ Function 記憶體比對**（Tim 定案 2026-09-18）。
   端點 `POST /ai/ask`（公開，reCAPTCHA action `ai_ask` ＋ 頻率限制 bucket `ai-ask`，20 次／10 分）。
   **舊敘述「AI 本身實作方式與時程未定、不要先在契約裡留端點」（docs/04 §4、docs/10 §5）已作廢。**
   🔴 **整套 0 支 migration。** 「索引到哪了」的狀態存在 Blob 的 manifest（`system-state/ai-index/`），
   不是資料庫欄位 —— docs/08 §0 決策二「不預留未定案的欄位」因此不必動，
   `QuestionInbox`／`QuestionSource.AiFaqMiss`／五個 `aifaq.*` 設定鍵／`LoginThrottles` 全部沿用既有的。
   🔴 **不建 AI 對話紀錄表**（docs/08 §I）。代價是無法逐則抽查品質，替代是 App Insights 的結構化事件。
   ⚠️ **語料涵蓋全站九類內容**，不是原本的三類。主站舊文（`sourceSite=1`，692 篇社群行銷貼文）
   **納入檢索但降權 0.75、且不得出現在來源清單** —— 那批是「無恢復期」「立即有感」的廣告語氣，
   讓 AI 拿它當衛教依據附連結出去是醫療廣告面的曝險（請以主管機關函釋及院方法務意見為準）。
   要改回不收是一個 app setting（`AiIndex__IncludeMainSiteArticles`），不必改程式。
   🔴 **命中判定只看「可引用」的塊** —— 否則會出現「答得頭頭是道卻一個來源都列不出來」。
   🔴 **命中與排序看 `MatchScore`＝語意分數＋標題關鍵字加分（0.05）**，不是原始餘弦分數（2026-10-02）。
   只打產品名「青萃光」時，正確的 `/blog/dermav/` 排第一卻只有 0.649，差 0.001 沒過門檻 0.65 ——
   三個字的專有名詞幾乎沒有語意可比。問句與標題共用 ≥3 字、不全是虛詞、出現在 ≤30 筆標題裡的片段就加分
   （`AiIndexFormat.LexicalMatches`）。⚠️ **不可以只靠出現筆數分辨專有名詞**：「矽谷電波」16 筆、「是什麼」13 筆。
   改了加分規則要重跑 `ai-index-inspect --query` 的驗收題組（輸出會標「＋關鍵字」）。
   🔴 **AI 語料的收錄範圍＝`Indexability.IsAiEligible`，不是 `IsIndexable`**（Tim 定案 2026-10-02：
   「以目前有什麼資料就要進 AI，否則上線之後也要等來等去」）。後者是「寫完了沒、給不給搜尋引擎收」，
   會把 27 個還沒寫完的療程整批擋掉 —— 青萃光療程明明有三段適應症與許可證字號，AI 卻只剩文章可用。
   AI 這一份只排除 `seo.noIndex` 與只有骨架的法務頁，其餘「有文字就收」。
   ⚠️ 決策 14「值不值得被索引全專案只有一份判斷」講的是**搜尋引擎**（noindex 與 sitemap），AI 是另一個問題；
   兩份並排放在 `Indexability.cs`，**不要因為那條規則把 AI 改回呼叫 `IsIndexable`**。
   🔴 **模型永遠拿不到任何網址**：prompt 裡是 `[S1]`、`[S2]`，模型回一行 `SOURCES: S1,S3`，
   由伺服器對映回 `urlPath`，所以它不可能捏造連結。
   ⚠️ **前台面板不顯示來源**（Tim 指定 2026-10-02）—— API 仍回 `sources`，只是 `SiteConsult.vue` 不渲染。
   🔴 **「答不出來」是 200 配 `answered:false`**，不是 4xx。只有模型／索引真的不能用才回 `AI_UNAVAILABLE` 503，
   而且**絕不可退回用模型的一般知識回答醫療問題**（與 `IBotCheckService`「連不上就放行」相反）。
   ⚠️ 護欄是機率性的，所以輸出後再過一次**確定性**的掃描：沿用後台既有的 `RiskTerms`
   🔴 **命中護欄時先帶著命中的字重寫一次**，仍命中才判未命中（2026-10-29「新中式美學」查不到）。
   原因是【照院方原文回答】叫模型照抄，而片段原文自己就帶禁用字（FAQ「回到自己 10 年前最好的狀態」）——
   不重寫的話，正解含一個「最好」的問題就永遠答不出來。**護欄本身不放寬**，唯一的例外是
   `AiHandler.AllowedPhrases`（目前只有「最好的狀態」，Tim 定案 2026-10-29：講的是使用者自己，不是療效比較）——
   只放寬 AI 這一道，**`RiskTerms` 表不動**；加詞要整個說法，不可只放單一禁用字。
   🔴 **回答照院方原文，只刪不改**（Tim 指定 2026-10-29：「盡量按照院方原話回覆，不需要過多修改」）——
   提示的【照院方原文回答】：整句照抄、只能刪掉無關的句子，不得濃縮、合併、換同義詞；
   唯一可加的字是療程名稱。**不要為了「讀起來順」放寬這一條。**
   🔴 **AI「查不到」有三條路，畫面上一模一樣**：分數不足／模型拒答／輸出護欄。除錯先查
   App Insights `traces | where message startswith "AI 問答未命中"`（原因在［］裡、帶問題原文），
   再決定修哪一層。⚠️ 10/06 只看了 `--query` 的分數修好「饅化」，同一天已經出現的護欄攔截
   就這樣漏掉，拖到 10/21 匯入 304 題 FAQ 後變成穩定重現 —— **`--query` 看不到生成之後的事**。
   （只取「療效保證」與「最高級」兩類，第三、四類含「免費」「推薦」會誤殺）＋ 金額樣式，命中就改用未命中文案。
   ⚠️ 介面命名不帶供應商名（`IAiEmbeddingService`／`IAiChatService`），`gemini` 這個字不得漏進 Handler 或 DTO。
   ⚠️ **切塊器不可以用 `SearchTextBuilder.Build()` 代替**（那是給搜尋用的：整份 fields 壓一行、截 4000 字，結構全丟）。
   🔴 **嵌入時一塊一個 request 項目** —— 多段塞進同一個 content 的多個 part 會回**單一聚合向量**且不報錯，
   症狀是「索引建完、API 全部 200、檢索結果卻像亂數」。
   ⚠️ 前台面板的行為寫在 `SiteConsult.vue`，**`public/assets/app.js` 一個 byte 都不能動**（verify:css 斷言 1）——
   靠「不再輸出 `data-consult-toggle`」讓 app.js §6 自然 no-op。
   🔴 面板的 `c-chat__msg--user`／`--pending` **只存在 base.css、不在任何 mockup HTML 裡**，
   靜態 class 會被 verify:css 斷言 4 擋下，一律用 `:class` 綁定。
   ⚠️ **後台不新增畫面**（29 不變），只在全站設定的 AI 那一區加一行唯讀狀態（權限沿用 `settings.edit`）。
   🔴 **「轉 LINE 諮詢」依院區分流**（Tim 定案 2026-10-01）：名單來自**據點單元的「LINE 連結」**
   （`getClinicLineContacts()`），不在全站設定另存一份（決策 29／30 同一條理由）。
   ⚠️ 全站設定那一格「轉接真人：LINE 連結」（`aifaq.handoffLineUrl`，覆寫用）**2026-10-02 拿掉**
   （Tim：「這個似乎沒用」）—— 留空時看不出任何作用，填了反而蓋掉院區名單、變成第二份。
   後台只留一句「請到據點修改」，前台不再讀它；鍵留在資料庫（同決策 24 的 `site.logoImage`、`nap.json`），
   **不要把輸入框加回來**。
   ⚠️ 舊站每個院區其實有兩個帳號（門診／自費美容），據點只有一欄，目前填的是門診那組；
   另一組記在 `tools/legacy-import/contact.json`。
   🔴 **頻率限制的 app setting 用底線**：`RateLimit__PublicQuota__ai_ask__*`（Linux 的 Function App 設不進帶連字號的名稱，
   2026-10-02 前正式站因此一直是全域的 10 次／60 分）。程式也收連字號版，只為了本機相容。
   ⚠️ `aifaq.enabled` 關掉時端點回 503 `AI_UNAVAILABLE`（2026-10-02 起；在此之前關掉只藏面板，端點照樣回答、照樣花錢）。
   ⚠️ 上線前置：Gemini 專案要**切到付費**（免費層 RPM 一撞就是 429，體感等於功能壞掉）、
   Function App 的 MI 要有 `system-state` 容器的 `Storage Blob Data Contributor`、
   **`AiIndexRefreshCron` 少設會讓整個 Function App 索引不到任何 function**。

29. **選單跟著內容單元走，不存第二份**（Tim 指定 2026-09-18：「後台的維護要依據前台的單元」）。
   在此之前選單的 **48 個節點全部是手打的名稱與路徑**（`LinkKind=2`），等於每個療程分類、
   困擾、據點在資料庫裡都有兩份。🔴 **正式站已經分岔過**：同一個 `skincare` 分類，
   「分類與標籤」叫「膚質改善」、選單叫「醫美保養」；兩邊的排序也各是一份，所以 header
   的子選單順序與療程總覽頁不一樣 —— 那正是「排序也不對」的來源，不是排序壞掉。
   兩個機制（`MenuItems.AutoChildren` ＋ 空的 `Label`）：
   ① **名稱留空＝顯示被指到那筆內容的標題**，填了就是覆寫（頁尾「關於 20SKIN」指向標題為
      「品牌理念」的那一頁）。`LinkKind=2／3` 不可留空 —— 沒有可以跟的對象。
   ② **子選單可設「自動列出全部○○」**（困擾／療程分類／文章分類／據點四種），
      設了之後名稱、網址、順序都跟著單元，後台那一段不再逐項維護。
   🔴 **名稱取「已發布快照」的標題，不是 `ContentItems.Title`** —— 後者是工作副本，
   用它等於「在後台改了名稱、還沒發布，全站每一頁的選單當場就換掉」（決策 14 的同一條）。
   **排序相反，用即時值**，與內容清單的拖曳排序一致（拖完立刻生效）。
   ⚠️ **自動帶入的來源條件與其他公開讀取一致**：可見性 ＋ `UrlPath IS NOT NULL`。
   ⚠️ **切成自動之後自存的子項目列不刪**（migration 也不刪）：CI 是先遷移後部署，
   中間那一段是新 schema 配舊程式，刪了會讓前台子選單短暫消失；而且切回「自己維護」時還在。
   ⚠️ **已知的可見變化**：頁尾「肌膚困擾」原本是院方挑的 4 項，自動之後是全部 8 項。
   ⚠️ 自動帶入**只能掛在頂層**（選單只有兩層，第二層展開會長出第三層）。
   ⚠️ **`MenuItems.Url` 與 `ContentItems.UrlPath` 的定序不同**（後者是 `Latin1_General_100_BIN2`，
   網址做位元組比對）—— 兩者比對一定要明寫 `COLLATE`，少了它 SQL Server 直接拒絕執行（Msg 468）。
   見 [docs/08-database.md](docs/08-database.md) §G-3、[docs/02-backend-cms.md](docs/02-backend-cms.md) §3

30. **首頁的「醫師團隊」與「據點資訊」自動列出全部，不再逐筆挑選**（Tim 指定 2026-09-18）。
   ⚠️ **2026-10-01「八大專科入口」也併入**（全部困擾，見決策 23）。
   問題與決策 29 的選單同一個形狀，只是分岔的東西不同：那兩個版位**挑的本來就是整個單元**
   （正式資料醫師 14/14、據點 2/2），所以它們不是策展，是同一批內容的**第二份順序** ——
   在「內容 → 醫師」拖一次排序，首頁不會跟，而且**兩邊都沒有任何徵兆**。
   現在名單與順序都由該單元決定（`PublicContentHandler.AutoSections`，條件與其他公開讀取
   一致：可見性 ＋ `UrlPath IS NOT NULL`，順序用 `ContentItems.SortOrder`）。
   🔴 **順序用即時值，所以內容清單拖完立刻生效，不必回首頁按發布** —— 與選單的自動子項目一致
   （決策 29），也與決策 14「結構性欄位用即時值」同一條。
   ⚠️ **同一個形狀的第三例：品牌理念頁（`/about/`）的「執行理念的人」2026-11-12 併入**。
   那四張卡原本是 `bodyBlocks.teamPreview` 裡手打的姓名／職稱／照片／連結，醫師清單拖排序它不會跟
   （正式站實際分岔：「安喬」vs「安喬老師」、三位的連結只到 `/team/`）。現在取醫師單元排序的前四位
   （`getAboutPage()`），人數那一句也改成實際數；後台 about 的 schema 不再宣告 `teamPreview`，
   舊值靠決策 17「沒描述到的鍵原樣保留」留著。
   ⚠️ **同頁的「兩個院區」同一天也併入**：改讀據點單元（名稱、摘要、地址＋門診時段、第一張照片、網址），
   地址與時段走 `getClinicNap()`（NAP 全站一個來源）。後台 about 的 schema 同樣不再宣告 `clinics`。
   代價：那一區的說明文字不再是品牌頁自己的一句話，而是**據點的摘要**（據點列表卡片也用同一句）。
   🔴 **精選療程（4/28）與最新文章（4/1100）維持手挑**（品牌理念摘要的挑選器 2026-10-01 已拿掉，見決策 23）——
   那兩個是真的策展，順序自己一份是對的。**不要因為「其他版位都自動了」就一起改掉。**
   ⚠️ 自動之後那兩個版位**自存的 `HomeSectionItems` 不刪**（migration 也不必寫，整條 0 支）：
   切回手挑時還在，理由同決策 29。後台那兩張卡片因此沒有挑選器，只剩一句「要增減或
   調整順序請到○○清單」。
   🔴 **連帶修掉「標題用工作副本」** —— `GET /home` 的項目標題與 `relations[].toTitle`
   原本取 `ContentItems.Title`，等於「在後台改了標題、還沒發布，首頁卡片與關聯卡片
   當場就換掉」（決策 14 明列的災難，選單 2026-09-18 才修過一次）。三處現在同一條規則：
   **標題取已發布快照、網址取即時值**。
   ⚠️ 前台據點卡片改用 **slug** 比對 `getClinics()`（原本比對標題）——
   標題是院方改得動的欄位，一改就比不到，而症狀是那張卡的電話、地址、看診時段
   **整組變空**，沒有任何錯誤訊息。
   見 [docs/02-backend-cms.md](docs/02-backend-cms.md) §3、[docs/08-database.md](docs/08-database.md) §G-2、[docs/10-api.md](docs/10-api.md) §2

31. **後台的必填驗證：紅字在那一格下面，而且畫面要跳過去**（Tim 指定 2026-09-18）。
   兩件事一起才算數 —— 只有紅字＝使用者找不到，只有捲動＝到了也不知道錯在哪。
   `apps/admin/src/scroll-to-error.ts` 負責「帶過去」，紅字仍由各欄位自己的
   `.adm-field__error` 渲染（`role="alert"`，讀屏軟體靠它）。
   🔴 **錨點是欄位外框上的 `data-error-key`，值＝錯誤鍵本身**（含 `bodyBlocks[3].image`
   這種路徑）。新增欄位時忘了加**不會壞掉，也不會有任何訊息**，只是那一格退回「捲不過去」。
   🔴 **摺疊起來的區塊必須先自己展開**（`StructuredField.vue` 的 watch）——
   摺疊列是 `v-if` 不是 `v-show`（長文章唯一的效能措施），收起來的那一列裡面的紅字
   **根本沒有渲染**，症狀是「頂端說有欄位沒填，整頁卻一個紅字都找不到」。
   ⚠️ 捲動要讓開**兩層 sticky**（頂列 ＋ 編輯頁標題列），高度一律現場量，理由同決策 19
   的 `--adm-page-head-h`：寫死的數字會讓欄位剛好停在標題列底下，看起來像「跳過去了
   但什麼都沒有」。`focus()` 也因此一定要帶 `preventScroll`。
   ⚠️ **頂端那句總結不要拿掉**：它說的是「總共幾個欄位要修」，而欄位旁邊的紅字一次
   只看得到一個。
   ⚠️ 由 `node tools/admin-e2e/check.mjs` 把關（typecheck 與 build 都看不到捲動與展開）。

---

33. **後台只列「改了前台會變」的東西：系統頁不進頁面清單、摘要每個單元都能改**（Tim 指定 2026-11-12，
   起因是「頁面 → 診所據點」被當成「內容 → 據點」，在一個什麼都改不到的畫面上找照片與電話）。
   ① **頁面清單只列自由頁**（`GET /admin/page?pageKind=1`，`ListPage.vue` 固定帶）。11 個系統頁
      （各單元的列表頁、聯絡我們、搜尋、404、首頁）內文、導言、SEO 全是空的，前台那幾頁的標題與描述寫死在樣板裡。
      🔴 **只是不列出來，資料一筆都沒刪** —— `/clinics/` 這類網址收進 sitemap、選單連結指得到，靠的就是那幾筆。
      ⚠️ 不帶 `pageKind` ＝不篩：首頁版位（`findHomePage`）與選單的頁面挑選器仍然要拿得到系統頁。
   ② **頁面表單拿掉六個前台不讀的欄位**：型別、系統鍵值、封面圖、列表排序規則、每頁筆數、精選項目。
      資料庫欄位與舊值留著（不宣告＝存檔不送，API 不動它）。**不要因為欄位還在就把輸入框加回來。**
   ③ **「摘要」（頂層 `summary`）七個單元都接上了**：據點、醫師、療程、困擾、案例、文章，頁面叫「導言」。
      在此之前只有文章能改，而前台到處在讀它（據點卡片的說明、醫師頁導言、療程卡片簡述…）。
      🔴 頁面原本那格「導言」寫的是 `Pages.Lead`，**前台從來沒有讀過**，長版故事頁讀的是 `summary`。
   ④ **分類的一句介紹前台改讀後台的「介紹文案」**（`termLede()`：`intro.lede` 優先、沒填退回摘要）。
      原本三處只讀摘要，而後台分類能改的只有介紹文案 —— 正式站「雷射光療」改過卻沒有生效。
   ⑤ **頁面沒有「新增」按鈕**：前台沒有任意自由頁的樣板（六頁各有自己的路由與版型），
      新增一筆只會得到一個打開是 404 的網址。API 的建立端點留著，**不要把按鈕加回來**。
   ⑥ **系統選單再收兩項**：「FAQ／語料匯出」不出現在選單（純預覽，網址 `/admin/export` 仍打得開，給工程端用）；
      「sitemap 設定」只有超級管理員看得到（整包技術參數＋robots.txt，改錯會擋掉爬蟲）。
      301 轉址管理照舊（本來就只有超級管理員有權限）。功能與資料都沒動。
   ⑦ **`tools/admin-e2e/field-effect.mjs` 把關這一整條**（2026-11-12 加）：把九個單元每個文字欄位蓋上唯一記號 →
      儲存 → 發布 → 爬前台，回報哪些記號沒出現，最後還原。🔴 **會改資料，只能對本機資料庫跑**（腳本自己會擋）。
      **新增或改動後台欄位之後要跑** —— typecheck、build、round-trip、check.mjs 都看不到「存得進去、前台不讀」。
      第一次跑查到並修掉的：品牌理念頁與三種分類頁沒有套用後台的 SEO 設定；FAQ 題目與文章標籤的 SEO 區塊無處生效（後台不再顯示）；
      「AI 摘要」只有困擾與文章的頁面會輸出（其餘單元不再顯示，已有值的照樣顯示）；醫師的「看診時段」表前台不讀（拿掉，
      時段說明改在據點「駐診醫師」的備註欄，那一欄原本沒開）；據點的「可提供療程」挑了不顯示（前台接上，依療程分類分組）；
      沒填摘要的內容存檔後由 NULL 變成空字串。
      ⚠️ 刻意不顯示的欄位列在腳本的 `EXPECTED_HIDDEN`，**加一條之前先確認真的有別的地方在讀它**。
      ⚠️ 本機 `nuxt dev` 下 `/team/` 可能回 500：那是 `import.meta.dev` 的檢查（寫死的四個專長詞在本機資料裡找不到），正式站不會丟。
   ⑧ **頁面也不給刪**（同日）：六頁各有自己的前台路由，刪了那個網址只剩空殼，而頁面不能新增、補不回來。
      長版故事頁標頭的「最後更新 …」改由前台帶這一筆的實際更新日（以「最後更新」開頭的那一項），不再是手打的日期。
   ⑨ **第二輪巡檢（同日，前台用瀏覽器逐模板開頁＋全站設定與選單實測）查到並修掉的**：
      文章 JSON-LD 的 `image` 把 Blob 絕對網址接在網域後面（`https://20skin.twhttps://…`，每一篇都是）；
      7 篇沒有封面的文章輸出 `<img src="">`；臻美分享的「依年份篩選」是三顆 `href="#"` 的假按鈕（拿掉）；
      文章分享列三顆沒有作用（接上複製連結／Facebook／LINE）；醫師頁「著作與演講」是 `href="#"` 的假連結（改成純文字），
      出處那一行不能換行、把手機版面撐出左右捲軸（改的是 `mockup/assets/pages/05-doctor-detail.css`，再 `sync:assets`）；
      全站設定的**站名**與**預設分享縮圖**前台都不讀（標題後綴寫死、沒有自己縮圖的頁面完全不輸出 `og:image`）——
      現在由 `app.vue` 放進 `useState('site-head')`，`usePageHead` 同步讀；公開設定端點多一個 `defaultOgImageUrl`；
      文章側欄「熱門療程」與案例頁的療程連結是寫死／手打的網址，療程換分類後指向舊網址（靠 301 撐著）——
      改讀療程單元的實際網址，後台案例的「療程頁連結」那一格拿掉。
      ⚠️ 分頁的「上一頁／下一頁」在第一頁、最後一頁沒有 `href` 是刻意的停用狀態，不是壞連結。
   ⚠️ FAQ 沒有摘要欄位是對的：前台不讀 FAQ 的摘要。

34. **「案例分享」由「允赫齒科」取代**（Tim 定案 2026-11-13）。允赫齒科是集團在二林的牙科診所（舊站 `contact.php#dental`）。
   網址 `/dental/`、設計稿 `mockup/22-dental.html`（沿用方向 A 的語彙，沒有新元件）、前台 `apps/web/app/pages/dental.vue`。
   ① **它是一張固定頁，不是「據點」的第三筆**（Tim 選定）。所以它的電話、地址、時段存在那一頁自己身上，
      **不經 `getClinicNap()`**，頁尾、據點列表、首頁據點版位都不會出現它。**不要把它搬進據點單元。**
   ② **沿用頁面 1106**（原本的系統頁 `cases-index`）：migration `CasesBecomeDental` 把它改成自由頁 `dental`。
      主選單那一項以 `ContentItemId` 指著它（決策 29），網址、名稱與 sitemap 因此自動跟著換，沒有另外搬。
      ⚠️ 系統頁因此是 10 個、自由頁 7 個；Id 仍落在系統頁的號段裡。
   ③ **案例全部下架（`Status = 4`），資料一筆都不刪**；`/cases/` 與每一則案例的網址 301 到 `/dental/`（逐筆建，規則沒有萬用字元）。
      前台 `pages/cases/` 與 `data/cases.ts` 刪除。mockup 的 14／15 兩頁留著不動。
   ④ **後台的「案例」入口拿掉**（`units/index.ts` 的 `NAV_UNIT_KEYS`：選單、儀表板、選單編輯的下拉）。
      單元定義、API 端點、資料表都還在，`/admin/case` 仍打得開。**不要因為看到它還在就把入口加回來。**
   🔴 **⑤ 允赫齒科的後台表單長得跟「據點」一樣**（Tim 指定：「更新模式要跟據點的一樣，免得客戶又要學另一套」）。
      地址、電話、LINE 連結、摘要、交通與停車、結構化營業時間、照片 —— 欄位名稱、分組、輸入元件都對齊 `units/clinic.ts`；
      多出來的只有據點沒有的幾格（掛號方式、Facebook、主治項目、門診提醒、頁首照片）。
      做法是 `UnitDefinition.fieldsBySlug`（特定 slug 換一組欄位）＋ `UnitField.storedIn`（值存在 `bodyBlocks` 的同名鍵裡）。
      🔴 **讀欄位清單一律走 `content-fields.ts` 的 `fieldsFor()`**，不要直接讀 `def.fields` ——
      直接讀的話那一筆退回一般頁面的表單，存檔會把內文蓋掉。
      ⚠️ `bodyBlocks` 裡三個鍵的名稱與形狀因此刻意與據點相同：`businessHours`／`transportInfo`／`photos`。
      **不要為了「頁面的內文都用整包 schema」把它改回一份 `pageDentalSchema`**（第一版就是那樣做的，當天被退回）。
   ⑥ **沒有「立即預約」**：允赫齒科不在線上預約系統裡（現場掛號），主要動作是撥電話，其次是 LINE。
   ⑦ **地圖與兩個據點頁同一種做法**（Tim 選定）：以地址查詢的 Google 地圖 iframe，捲到附近才掛上。沒有座標欄位。
   ⑧ **照片沒上傳時顯示建置產物裡的四張舊站院內照**（`pages.ts` 的 `DENTAL_DEFAULT_*`，750×450，是硬上限、不要放大）；
      後台傳了就換掉 —— 頁首與院內環境各自判斷。
   🔴 **初始內容由 migration `SeedDentalPageContent` 寫入**（工作副本＋已發布快照＋`SearchText`，只在內文是空的時候寫）。
      原本是部署後跑匯入腳本走 API —— **對正式環境登不進去**：`POST /auth/login` 有 reCAPTCHA v3，腳本拿不到 token
      （`BOT_CHECK_FAILED`）。那支腳本已刪除。**任何「部署後對正式環境跑一支要登入的腳本」的計畫都會撞到同一件事**；
      要寫正式資料只有兩條路：後台畫面，或 migration。
   ⚠️ 正式站實際打的 API 是 **`https://func-20skin-web-api-prod.azurewebsites.net/api/v1`**（GitHub 變數 `API_BASE_URL`），
      不是 `api.20skin.tw` —— 那個主機名稱 DNS 還沒切、解析不到（2026-11-13 實查）。
      🔴 **2026-11-30 正式網域上線，標準網址是 `https://www.20skin.tw`（不是根網域）**：DNS 在 GoDaddy，根網域掛不上 SWA（不能設 CNAME／ALIAS），
      所以 `www` CNAME 到 SWA、`20skin.tw` 301 到 www（保留路徑）。canonical／sitemap／robots 一律 www（`shared/site.ts` 的 `SITE_ORIGIN`、migration `RobotsSitemapWww`）。
      **不要改回根網域** —— canonical 指向一個會再轉址的網址，整份 sitemap 就都是轉址網址。
   ⚠️ CI 是先遷移後部署：遷移跑完、新前台還沒上去的那幾分鐘，選單那一項已指向 `/dental/`，舊前台會回 404。
   ⚠️ **待院方確認**：主治項目的四個分組名稱與頁首那句介紹是設計時加的（舊站只有一串十項）；
      門診時段照舊站那張被塗改過的時段圖（一晚、三午、五晚、六早）。週二早上原本也列了，院方 2026-11-17 更正沒有（migration `DentalNoTuesdayMorning`）。
   ⚠️ 舊站 2026-11-13 起多了一道 JS 挑戰：`curl` 除了瀏覽器 UA 還要帶 cookie `humans_21909=1`，否則回 409。

35. **前台不再自帶字型，標題與內文都是系統黑體**（Tim 定案 2026-11-13）。Windows 是微軟正黑體、macOS／iOS 是蘋方。
   起因：自帶的 Noto Serif TC 是子集（只收設計稿與樣板裡出現過的字），資料庫來的標題用到子集以外的字
   就落回系統字型，同一行裡粗細不一（療程卡片「麗芙」「素妍針」的「芙」「妍」）。
   做法是 `mockup/assets/base.css` 的 `--font-serif: var(--font-base)` ＋ 拿掉三段 `@font-face`；
   `mockup/assets/fonts/` 與 `scripts/build-mockup-fonts.sh` 一併刪除。後台吃同一份 base.css，標題也跟著變黑體。
   ⚠️ `--font-serif` 這個名字留著只是因為各頁樣式都引用它，**它現在就是黑體**；base.css 與 admin.css 裡還有不少寫「宋體」的舊註解。
   ⚠️ 連帶：每頁首屏少載兩支各約 270 KB 的字型（STATUS.md 記的那個 LCP 單項）。
   **不要因為設計稿原本是宋體標題就把字型加回來** —— 要加就得先解決「資料庫的字不在子集裡」。

36. **內文有行內格式：粗體、斜體、連結、文字顏色（自由調色盤）**（Tim 定案 2026-11-18，起因是院方要像舊站 WordPress 那樣
   改字色、加粗、放文章連結）。**翻掉決策 17／32 的「內文純文字」**。範圍是內文編輯器那幾欄（文章、困擾、案例、療程原理）。
   ① **存法是結構化的 `runs`，不是 HTML**：`{ text, href?, bold?, italic?, color? }[]`，掛在段落／前言／提示框的 `runs`、
      清單的 `itemRuns`、表格的 `headerRuns`／`rowRuns`，**只在有格式時才出現**。`text`／`items`／`rows` 永遠是完整純文字，
      所以站內搜尋、AI 語料、摘要都不用改。**0 支 migration、API 不用改**（`bodyBlocks` 原樣存 JSON）。
      🔴 **不要改成存 HTML、前台也不要改用 `v-html`** —— 那就得另外寫一套 HTML 淨化（API 一行淨化都沒有）。
      前台走 `h()`（`components/InlineText.ts`），連結與顏色都過白名單（`utils/inlineRuns.ts`）。
   ② **舊站匯入的 runs 直接生效**：560 篇文章原本就存著連結與粗體（`tools/legacy-import/README.md`），上線即顯示。
      它們不保證規整（392 段前後多空白、1676 處相鄰同格式），載入編輯器時先對齊（`alignRuns`）；
      **沒動過的段落原樣送回原本的 runs**。`editor-check.mjs` 多了第二道：假裝每段都改過，格式一個都不能掉（5725 段）。
   ③ **連結白名單**：`http(s)://`、`/…`、`#…`、`mailto:`、`tel:`，其他（`javascript:`）當純文字 —— **後台與前台各一道，兩邊規則要一致**。
      前台另外把 `www.20skin.tw/xxx.php` 改成站內路徑（交給 301 對照表），拿掉 `wp-admin` 與已失效網域（`DEAD_HOSTS`：`goo.gl`、
      `20skinmicroshaping.blogspot.com`）的連結。站外連結開新分頁（`noopener noreferrer`）。
   ④ **顏色是自由調色盤**（Tim 選定，不是固定色票）：網站色一排＋常見 32 色＋自訂。存小寫 `#rrggbb`，貼上的 `rgb()` 會換算。
      ⚠️ 代價是院方可以選到白底上看不清的顏色（淺黃、白），這是選擇自由調色盤時就知道的。
   ⑤ **標題不收行內格式**（`Heading` 的 `marks: ''`），游標在標題時格式按鈕是灰的 —— 標題的樣式由前台統一決定。
   ⑥ 連帶修掉：`SearchTextBuilder.Flatten` 原本把 `runs` 一起攤進搜尋文字，等於整段重複兩次、再加網址與色碼，
      吃掉 4000 字上限的一半；現在跳過四個 runs 鍵（下次發布時重算）。
   ⑧ **連結顯示出來之後，`verify:links` 抓到 7 條打不開的舊連結**，同日修掉：
      6 條補 301（migration `LegacyBodyLinkRedirects`，目標頁不存在就不建）——
      其中 3 篇（`targetcool`、`baby-laser-lazy-bag`、`acne-scar-laser-treatment`）舊 blog 還在、匯入時也抓了，
      **新站卻沒有**（連同 5 篇外泌體相關文章，正式站與本機都不存在，原因沒有記錄），轉到同主題頁；
      `/service_info01-1.php` 經 Wayback 確認是 2019 年版的 PicoSure 頁。剩下 1 條是網址欄填成標題文字的 `/Mail【…】`，前台拿掉連結。
      ⚠️ 舊連結的追蹤參數（`utm_*`、`fbclid`）在前台去掉 —— 301 對照表以完整 path＋query 比對，多帶參數就對不上。
   ⑦ 樣式：`mockup/assets/pages/07-article-detail.css` 加了 `.article-content strong／a`（base.css 把 `a` 設成 inherit、無底線，
      不加的話內文連結讀不出是連結）。顏色走 inline style。

37. **療程的許可證字號是獨立欄位 `Treatments.LicenseNo`**（Tim 指定 2026-11-27：「衛署醫器輸字號後台沒地方改」——
   字號原本是「儀器／原廠資訊」兩欄表格裡的一列，院方得先填一個「項目」才填得了字號）。
   後台在「基本資料」一格純文字；前台比照舊站 product0X.php，**分類頁每張卡片的名稱下方、療程頁產品圖下方**各一行，只寫字號本身。
   ① migration `TreatmentLicenseNo` 把工作副本 deviceInfo 裡「醫療器材許可字號」那一列搬進新欄位（其餘列原樣保留，只剩那一列的變 NULL）。
      **已發布快照不動** —— 🔴 所以前台 `licenseOf()` 在 `licenseNo` 空著時退回快照 deviceInfo 的那一列，**不要拿掉這條退路**；
      有 `licenseNo` 時表格裡殘留的那一列也一併不顯示。
   ② **字號只在那兩處，「儀器與原廠資訊」表格不列**（Tim 指定同日）；也**不算療程內容**（`Indexability.HasTreatmentContent`、前台 `hasFullContent`）——
      一個字號不是療程說明。正式站 29 筆每一筆都另有適應症等內容（2026-11-27 實查），沒有任何一筆因此掉出 sitemap。
      ⚠️ 只有字號的療程頁會是「建置中」配頁首一行字號，那是對的。
   ③ AiChunker 多一塊字號，舊快照切出來的塊不變，所以 `Version` 沒有加一。
   ④ `tools/legacy-import/import-treatments.mjs` 改寫 `licenseNo`，**已有值就不動**（院方更正過的字號不可被舊站的值蓋回去，例：Xeomin）。

38. **預約網址跟著據點走，兩個院區各一個**（Tim 定案 2026-12-01）。四季診所＝pinmed（`dashboard.pinmed.co/…/home`），
   二林四季＝`booking.20skin.tw/login`。存在 `Clinics.BookingUrl`（後台「據點 → 預約連結」），migration `ClinicBookingUrl`
   連同已發布快照一起寫入。**翻掉 2026-11-13「全站只有一個預約網址」**（`utils/booking.ts` 的舊 `bookingUrl()`）。
   ① **有院區脈絡的按鈕連那個院區**：院區頁、據點列表的「預約此院區」、據點列表底部（一院一顆）。
      🔴 **沒填就不顯示，不退回另一個院區或任何寫死的網址** —— 那會把病人送進錯的預約系統。
   ② **醫師頁依駐診院區**（`bookingTarget()`）：只駐一院 → 直接連那一院；兩院都有 → `/clinics/`。
   ③ **其餘「立即預約」一律連站內 `/clinics/`**（`BOOKING_HUB`）：頁首、各頁底部 CTA、聯絡我們。是站內連結，
      **不帶 `ext`／`target="_blank"`**（`ext` 會加 ↗）。AI 面板的「預約門診」例外仍開新分頁，換頁會清掉對話。
   ④ **全站設定的「線上預約網址」拿掉**，鍵 `aifaq.handoffBookingUrl` 留在資料庫（同 `site.logoImage`、`aifaq.handoffLineUrl`），
      **不要把輸入框加回來**。`EXTERNAL.booking` 也已刪除。
   ⚠️ 主選單種子的「線上預約」那一筆（`booking.20skin.tw/MainMs/Login`）在正式站早已不存在（2026-12-01 實查），沒有動它。

## 待客戶或主機商提供

這些拿到之前，相關結論都是估算：

- **`reference/banner1-L.jpg` 的原始檔** —— 它是唯一拍到「新中式美學」刻字牆的照片，
  但只有 1260×800；同一批的 banner2／3 都是 7900px，原檔幾乎確定存在。
  拿到之前 `mockup2/` 的 Hero 月洞門直徑必須壓在 **440px** 以內（2026-08-19 實測：
  避開天花板彩色燈箱與紅色裝飾後，唯一乾淨的區域是 x 250–1260 / y 250–800，
  **高度 550 是硬上限**，最大乾淨正方形 550×550；440px 顯示等於 Retina 1.6 倍取樣，
  已經是銳利度換份量的極限）。
  拿到原檔後圓可以直接放大，Hero 的結構不用改
- 完整 `product*.php` 檔案清單 → 找出孤兒頁面，補完 301
- Search Console 近 12 個月 URL 曝光匯出
- Access log
- 現行 `/admin/` 後台功能清單
- Mod_Security 規則設定檔
- **Azure SQL：兩組資料庫使用者**（Function App 的 Managed Identity ＝ DML；GitHub Actions 服務主體 ＝ DDL，供遷移用）、建置期唯讀連線字串、**防火牆放行（含授權 CI 動態開關 runner IP）**。
  ⚠️ 原本還要「一組給 `/api/fallback` 的唯讀連線字串」—— **2026-09-16 起不需要了**，那支 function 已刪除。見 [docs/07-deployment.md](docs/07-deployment.md) §6
- **`api.20skin.tw` 的 CORS 設定**（院方自行設定，2026-08-10 確認）。
  ✅ **Storage 帳戶的 CORS 已於 2026-09-16 設定完成**（`st20skinweb`，放行三個來源的 `PUT`／`OPTIONS`）——
  兩套各自獨立，不要以為設了一邊另一邊就會通。
  🔴 **換網域時要記得同步加**：少了它後台圖片上傳會整個壞掉，而症狀是一個沒有任何資訊的 network error。

清單見 [docs/research/site-audit-raw.md](docs/research/site-audit-raw.md) 末段。

---

## 寫作慣例

- 繁體中文，台灣用語
- 數字要有來源。估算與實數分開標示：寫「約 800 篇」時 `docs/research/` 要查得到怎麼算的；寫實數要註明量測日期與方法
- 估算與實數分開標示。實數寫「實數」，估算給範圍
- 醫療廣告法規相關敘述一律附註「請以主管機關函釋及院方法務意見為準」

32. **文章、肌膚困擾、案例的內文＝單一編輯器**（Tim 指定 2026-11-11：「內文不要像現在這樣用分段的方式，
   要用一個編輯器就好，像一般部落格編輯那樣」「肌膚困擾跟案例的內文也是一樣要改」）。
   TipTap 2.27（`apps/admin/src/components/BodyBlocksEditor.vue`），工具列：段落／H2／H3／前言／提示框兩種、
   兩種清單、插入圖片、表格。
   🔴 **資料庫存的仍是原本的區塊陣列**（`ArticleBodyBlock`），編輯器只是另一種看法 ——
   換算在 `body-blocks-doc.ts`，前台、`AiChunker` 的文章路徑、站內搜尋都沒有動。
   由 `tools/content-roundtrip/editor-check.mjs` 用正式資料驗（1083 篇全數往返一致）。
   ✅ ~~仍是純文字~~ —— **2026-11-18 起有粗體、斜體、連結、文字顏色**，見決策 36。
   ⚠️ 舊敘述「段落文字被改過就丟掉 `runs`」**已作廢**：現在 runs 就是格式本身，改過字的段落換成編輯器裡的格式；
   **文字與格式都沒動的段落仍然一個鍵都不動**（原本的 runs 原樣送回）。
   ⚠️ **載入時不寫回表單**：只有使用者真的動過才換算，沒動過的文章按儲存（例如只改 SEO）送出的是原值。
   🔴 **困擾與案例各多一欄 `BodyBlocks`**（migration `ConcernCaseBodyBlocks`，只加欄位、可回滾），
   前台改用同一支 `components/BodyBlocks.vue` 渲染，並多載一支 `07-article-detail.css`
   （`usePageHead` 的 `pageCss` 因此可以是陣列；verify:css 依列出的每一支放行 class）。
   ⚠️ **代價**：困擾頁的成因表格、類型卡片、就醫提醒框，案例頁的時間軸，這些 mockup 版型在
   改用新內文之後就不再出現 —— 內文是文章的樣式。這是 Tim 選的方向（另一案是保留版型、只簡化輸入）。
   ⚠️ **舊欄位保留不刪、後台不再送**（困擾的 `Symptoms`／`Causes`／`SelfCheckGuide`／`WhenToSeeDoctor`、
   案例 `Narrative` 裡的 `sections`／`timeline`／`testimonial`）：**`bodyBlocks` 是空陣列時前台與 AiChunker
   退回舊版型**，兩邊的判斷要一致。案例的 `Narrative` 仍負責 `facts` 與 `doctorQuote`。
   ⚠️ **沒有資料 migration**：內文還是空的時候，後台打開那一筆會先把舊欄位換算進編輯器
   （`units/schemas/legacy-body.ts`），**存檔＋發布之後**才換成新版型。正式資料只有 acne 與一筆案例需要。
   ⚠️ `AiChunker.Version` 因此 4 → 5。
   ✅ **療程的「原理」2026-11-12 併入**（Tim 選定方案 A）：多一欄 `Treatments.MechanismBlocks`
   （migration `TreatmentMechanismBlocks`，只加欄位），後台同一個編輯器，前台 `#mechanism` 那一區改用 `BodyBlocks.vue`。
   舊欄位 `Mechanism`（標題／段落／搭配圖）保留不刪、後台不再送；**新欄位是空陣列時前台與 AiChunker 退回舊的左右分欄**。
   內文不是以大標開頭時前台補一個「作用原理」；JSON-LD 的 `howPerformed` 跟著新內文。`AiChunker.Version` 5 → 6。
   ⚠️ 療程頁其餘區塊（適應症／流程／照護／禁忌症）仍是設計稿的卡片版型，沒有跟著換。正式資料只有 picosure-pro 有原理。
   🔴 **編輯器每打一個字就重設整份文件**（同日修，`BodyBlocksEditor.vue`）：表單是 reactive 的，props 讀回來的是
   發出去那個陣列的 proxy，`v === lastEmitted` 永遠 false → `setContent` → 游標被丟到文件結尾。
   症狀是「在段落中間打字，只有第一個字在原位，其餘接到文章最後面」。比對一律 `toRaw`；由 check.mjs 的連續打字那一條把關。
   🔴 **「已發布快照還在用哪些圖」原本掃不到內文裡的圖**（同日修，`CollectBlobPathsFromJson`）：快照的區塊欄位是
   **JSON 字串**，掃描只走巢狀物件 —— 存一份草稿把內文的圖拿掉，線上還在用的檔案當場被刪。現在字串裡是 JSON 就再解開一層，
   療程的舊欄位 `Mechanism` 也納入工作副本的引用清單。
   ⚠️ 這個洞是在本機測「原理 → 還原」時踩到的：**刪掉了正式儲存體上 picosure-pro 原理的搭配圖**
   （`2026/09/4a631bacc18fad7a498c93be94c8cdb5.jpg`，本機與正式共用儲存體）。原檔是 `mockup/assets/img/stock-clinical-hands.jpg`。
   🔴 教訓：**本機任何「把帶圖的欄位清空或換掉再存檔／發布」的測試，刪的都是正式站的檔案** —— 決策 9 那句警告不只適用上傳。
   🔴 **同一天又發生兩次**（痘痘頁的插圖；首頁八大專科的舊圖示 —— 後者是修好快照掃描之後，本機跑 publish-flow 的首頁版位測試刪的：
   掃得到的圖變多，「上一版獨有」的集合也跟著變大）。所以加了一道硬防護：**本機開發環境一律不刪實體檔案**
   （`ContentHandler.BlobCleanupDisabled`，`func start` 的 `AZURE_FUNCTIONS_ENVIRONMENT=Development`），只記一行 log。
   ⚠️ 正式環境的 Function App **不可以設 `AZURE_FUNCTIONS_ENVIRONMENT=Development`** —— 那會讓換圖永遠不清舊檔。
   ⚠️ 連帶：決策 23「首頁版位換圖不會刪舊檔」**已不成立** —— 快照掃描修好之後，首頁重新發布時上一版獨有的輪播圖會被清掉
   （那時它確實已經沒有人引用）。後台那張圖的欄位說明已加上「換圖或移除之後，按下發布舊的圖片檔就會刪除」（Tim 指定加上，同日）。

