# mockup 圖片來源與授權

分兩類，**檔名前綴就是分類，不要混用**：

| 前綴 | 意義 | 可以怎麼用 |
|---|---|---|
| `photo-*` | **院方自有照片**，由 `reference/banner*-L.jpg`（7900px 原檔）裁切 | 可標示為四季診所／二林四季皮膚科的實景 |
| `stock-*` | **授權素材圖**，非院方場地與人員 | 只能當意象圖。**不得**標示為院方院區、醫師、患者或療程實績 |
| 其餘（`banner*` / `index-p*` / `product-*` / `doctor-*` / `spec-*`） | 自現行線上網站抓取 | 見 CLAUDE.md 的解析度限制 |

---

## 一、院方自有照片（自 7900px 原檔裁切）

| 檔案 | 尺寸 | 內容 | 原檔 |
|---|---|---|---|
| `photo-glass-facade.jpg` | 1488×1800 | 玻璃立面與 20SKIN 蝕刻標誌（直式） | `reference/banner3-L.jpg` |
| `photo-glass-facade-wide.jpg` | 1800×1200 | 同上，橫式 3:2（品牌理念頁 Hero 用） | `reference/banner3-L.jpg` |
| `photo-facade-detail.jpg` | 1800×1167 | 白磚立面、大理石柱與招牌 | `reference/banner3-L.jpg` |
| `photo-street-green.jpg` | 1800×1119 | 診所周邊行道樹與街景 | `reference/banner3-L.jpg` |
| `photo-brand-detail.jpg` | 1800×1038 | 品牌氣球與大理石牆細節 | `reference/banner2-L.jpg` |

裁切原則：只取原檔的**對焦清晰區域**。`banner2-L` 的對焦落在氣球上，牆面銘牌是散景，
因此沒有從它裁出「品牌牆」大圖 —— 那張要清楚的版本仍須請院方提供。

重新產生：見本檔末的裁切座標。

---

## 二、授權素材圖（Unsplash License）

**Unsplash License：可免費商用、可修改、不強制標註來源**（<https://unsplash.com/license>）。
以下皆為免費授權圖，**不含 Unsplash+ 付費內容**。

| 檔案 | 攝影 | 來源 | 用途定位 |
|---|---|---|---|
| `stock-bamboo-wall.jpg` | pei_jinshu | <https://unsplash.com/photos/jo3h5rfqokw> | 竹影白牆，新中式主意象（mockup3 已用過，見 `reference/hero-bamboo-source.txt`） |
| `stock-garden-window.jpg` | Sang Kwak | <https://unsplash.com/photos/tYk1ZuxGjt0> | 開窗框景，對應「以框取景／留白」 |
| `stock-bamboo-corridor.jpg` | Zion C | <https://unsplash.com/photos/-XXvbeNXTRA> | 木格柵長廊與竹 |
| `stock-zen-garden.jpg` | Yosuke Ota | <https://unsplash.com/photos/uC5UlYnAbZ4> | 枯山水庭園 |
| `stock-camellia.jpg` | 𝕡𝕒𝕨𝕤 𝕒𝕟𝕕 𝕡𝕣𝕚𝕟𝕥𝕤 | <https://unsplash.com/photos/uI1UDF9SATI> | 白山茶，季節與細節意象 |
| `stock-stones.jpg` | Camilo Contreras | <https://unsplash.com/photos/zXRi9SSh7w8> | 黑白疊石，水墨感抽象圖 |
| `stock-reception.jpg` | 何青蓝 | <https://unsplash.com/photos/ECBg5FQkBXI> | 白色弧形接待空間（**非本院**） |
| `stock-corridor.jpg` | — | <https://unsplash.com/photos/jH05wxjmAWE> | 明亮診間走廊（**非本院**） |
| `stock-facial-calm.jpg` | Masum Rahimi | <https://unsplash.com/photos/MGKzomg0Dts> | 閉眼臉部特寫，療程情境 |
| `stock-skincare-smile.jpg` | Look Studio | <https://unsplash.com/photos/TQSPgNqeCo8> | 白底保養情境 |
| `stock-clinical-hands.jpg` | karelys Ruiz | <https://unsplash.com/photos/PqyzuzFiQfY> | 戴手套的療程操作 |
| `stock-injection.jpg` | Sum Sum | <https://unsplash.com/photos/NshDDYxfGUg> | 注射類療程情境（黑手套、側臉） |

### ⚠️ 使用限制（不可違反）

1. **不得標示為院方場地或人員。** 圖說與 alt 一律寫成情境／意象描述，不寫「四季診所○○室」。
2. **不得作為案例前後對比、療效佐證或患者照片。** 案例頁的術前術後一律留佔位框。
3. **不得與醫師姓名、職稱並列**，避免被誤讀為該醫師本人或其執行的療程。
4. 正式上線前請院方確認每一張的去留；若沿用，建議在頁尾標註攝影者姓名（授權沒有強制，是業界慣例）。

---

### 院方提供的團隊照片（2026-11-13）

醫師列表頁「一次門診會遇到誰」三張卡片用，取代原本的三張素材庫圖。原檔由院方提供，不在 repo 裡。

| 檔案 | 原檔 | 用在 | 處理 |
|---|---|---|---|
| `photo-team-consult.jpg` | `諮詢.jpg`（5099×3399） | 01 諮詢人員 | 裁 `(400, 0, 4932, 3399)` |
| `photo-team-doctors.jpg` | `醫師.jpg`（6481×4321） | 02 主治醫師 | 上緣鏡射 300px 背景後裁 4:3（水平中心 x=3313）。⚠️ 直接裁 4:3 會切到最左、最右兩位，所以**最上面那一條是補出來的背景**，不是原圖 |
| `photo-team-aesthetic.jpg` | `美學.jpg`（7952×5304） | 03 美學團隊 | 裁 `(600, 0, 7672, 5304)` |

品牌理念頁頁首（同日）：`photo-about-hero.jpg` ← 院方提供的 `20skin-20153.jpg`（5384×3589），框是 3:2、原圖也是 3:2，沒有裁切，只縮到 1800×1200。取代 `photo-glass-facade-wide.jpg`（舊檔留著）。

品牌理念頁引言區（2026-11-13）：`photo-calligraphy.jpg` ← 院方提供的 `1.jpg`（846×928，執筆寫書法），框是 4:5，裁 `(70, 0, 812, 928)` ＝ 742×928，**沒有放大**（原圖就這麼小，Retina 下略軟，拿到大圖再換）。取代 `stock-bamboo-wall.jpg`（舊檔留著）。長版故事頁「新中式美學」的主視覺也用同一張，那一張是內容、由後台上傳。

長版故事頁「留白：知道哪裡不要動」（2026-11-13）：`photo-calligraphy-desk.jpg` ← 院方提供的 `AMG_2925.JPG`（2976×4464，直幅），框是 16:10，裁 `(0, 620, 2976, 2480)` 後縮到 1800×1125。只取代這一處的 `stock-bamboo-corridor.jpg`（FAQ、困擾總覽、案例頁仍在用那張）。

長版故事頁「在門診裡怎麼執行」（2026-11-13）：`photo-consult-doctor.jpg` ← 院方提供的 `clyde-22448.jpg`（5335×3557），框是 16:10，裁 `(0, 120, 5335, 3454)` 後縮到 1800×1125。取代這一處的 `stock-corridor.jpg`（舊檔留著）。⚠️ 白袍上繡著醫師姓名，畫面中認得出是哪一位。

品牌理念頁「我們如何看待『自然』」（2026-11-13）：`photo-calligraphy-frame.jpg` ← Tim 提供的 `8a0b2338404a4ee296906af56a78a842.w480.webp`（480×320，木桌上的裱框書法「自然」），框是 4:3，裁 `(0, 0, 427, 320)`，**沒有放大**、JPEG q92。⚠️ 來源是 480px 的衍生尺寸，框在桌機約 500px 寬，Retina 下明顯偏軟；原尺寸檔在 `st20skinweb/media/` 找不到（2026-11-13 列過整個容器），拿到大圖再換。只取代這一處的 `stock-zen-garden.jpg`（404 頁仍在用那張）。

一律 LANCZOS 縮到 1800×1350（卡片的框是 4:3）、JPEG q82 progressive。

---

## 三、裁切座標（重新產生用）

```python
from PIL import Image
b2 = Image.open('reference/banner2-L.jpg')   # 7911x5277
b3 = Image.open('reference/banner3-L.jpg')   # 7877x5254
b3.crop((900, 1200, 2900, 3620))  # photo-glass-facade
b3.crop((700, 800, 3700, 2800))   # photo-glass-facade-wide
b3.crop((1500, 0, 5200, 2400))    # photo-facade-detail
b3.crop((4500, 0, 7877, 2100))    # photo-street-green
b2.crop((2400, 3200, 6000, 5277)) # photo-brand-detail
# 一律 LANCZOS 縮到長邊 1800、JPEG q82 progressive
```

⚠️ 裁圖不要用 `sips --cropOffset`（相對中心偏移，超界會靜默失效），用 PIL 的 `crop((l,u,r,lo))`。

---

## 允赫齒科頁（22-dental.html，2026-11-13）

四張都來自舊站 `https://www.20skin.tw/images/contact/`，**原樣複製、沒有裁切也沒有放大**，一律 750×450（5:3）。

| 檔名 | 舊站檔名 | 用在 |
|---|---|---|
| `photo-dental-treatment.jpg` | `dental-space-p03.jpg` | 頁首（醫師治療中） |
| `photo-dental-reception.jpg` | `dental-space-p.jpg` | 院內環境：櫃檯與候診區 |
| `photo-dental-room.jpg` | `dental-space-p02.jpg` | 院內環境：診間與設備 |
| `photo-dental-room-single.jpg` | `dental-space-p04.jpg` | 院內環境：獨立診間 |

⚠️ 750px 是硬上限：頁首的框約 540px 寬（1.4 倍取樣）、院內環境三欄各約 370px（2 倍）。拿到院方原檔之前不要放大任何一張。
⚠️ 頁首那張認得出醫師本人（戴口罩、制服上有繡字）。
⚠️ 舊站要帶 cookie `humans_21909=1` 才抓得到（2026-11-13 起多了一道 JS 挑戰，只帶瀏覽器 UA 會回 409）。
路線圖不是圖檔：照舊站 `dental-map.png`（606×448）重畫成頁面內的 SVG。

常見問題頁頁首（2026-11-24）：`faq-hero-qa.jpg` ← Tim 提供的 `20skin-qa-bubbles.png`（1920×1080，Q&A 對話框插圖），框是 4:3，置中裁 `(240, 0, 1680, 1080)`（主體在 x 440–1486，不會切到），JPEG q88。FAQ 首頁與分類頁共用。只取代這一處的 `stock-bamboo-corridor.jpg`（困擾總覽、案例頁仍在用那張）。

肌膚困擾總覽頁首（2026-11-24）：`concerns-hero-mirror.jpg` ← Tim 提供的 `smiling-young-woman-looking-mirror-home-bathroom.jpg`（7360×4912），框是 3:2，上下各裁 2px 後縮成 1800×1200，JPEG q85。⚠️ 授權來源未記錄（檔名是素材庫慣例），上線前請確認。取代這一處的 `stock-bamboo-corridor.jpg`（案例頁仍在用那張）。
