<script setup lang="ts">
// 模板 1 —— 首頁（mockup/index.html）
//
// 七個版位對應 docs/02-backend-cms.md §3 的 HomeSections 種子 key
// （hero / specialties / featured-treatments / latest-articles / doctors / clinics / brand-story）。
// 重複區塊的資料抽在 ~/data/home.ts，形狀對齊 docs/08-database.md 的欄位命名。
//
// header／footer／浮動諮詢鈕已經在 layouts/default.vue，這裡只放 <main id="main"> 的內容。
import { HOURS_WEEKDAY_LABELS, getHomeData } from '~/data/home'
import { UNIT, loadUnit } from '~/data/_content'
import { getSiteSettings } from '~/data/site-settings'
import { ORIGIN } from '~/composables/usePageHead'

// 這三個數字**推導、不要手寫**。2026-09-15 修：原本寫死「27項療程」，
// 而療程早在 09-14 就變成 28（Radiesse 與 Ellansé 本來被併成一筆）——
// 寫死的數字沒有任何東西會在它過期時出聲，這一頁是全站唯一對外宣告
// 「我們有多大」的地方，講錯比沒講更糟。
//
// ⚠️ 安喬（許媖琄）是藝術總監、不是醫師，所以醫師數要用 isPhysician 濾過。
// 「14 位醫師」是 CLAUDE.md 關鍵數字明確列為錯誤的敘述（13 位醫師＋1 位藝術總監），
// mockup 原文就寫錯了，結構化資料不要跟著錯。
// 🔴 療程與醫師在這一頁**只用來數數量**，所以拿原始清單，不要 `getTreatments()`／`getDoctors()`
//    （2026-10-02）—— 那兩支會把整套物件組起來（療程連帶全部 FAQ 與關聯文章），
//    而組的過程中取到的東西全部進 hydration payload。`getHomeData()` 本來就載這兩個單元，
//    同一個請求內不會多打 API。
const [treatments, DOCTORS, SITE_SETTINGS, home] = await Promise.all([
  loadUnit(UNIT.treatment), loadUnit(UNIT.doctor), getSiteSettings(), getHomeData(),
])
const { heroSlides: HERO_SLIDES, specialties: SPECIALTIES, featuredTreatments: FEATURED_TREATMENTS,
  latestArticles: LATEST_ARTICLES, featuredDoctors: FEATURED_DOCTORS, homeClinics: HOME_CLINICS,
  sectionOrder: SECTION_ORDER } = home

// 🔴 **主視覺以下六個版位的先後與顯示與否，跟著後台的版位設定走**（2026-10-01）。
//    在此之前這裡是寫死的六個 `<section>`：後台的順序前台不讀、關掉也只會讓那一區
//    變空（標題與英文小標照樣在）—— 所以 2026-09-18 先把後台那兩個入口拿掉了
//    （決策 23）。現在前台照 `sortOrder` 排、`isEnabled=false` 整個 `<section>` 不渲染。
// ⚠️ 主視覺**不參與**：它固定在最上面、永遠渲染 —— 全頁唯一的 `<h1>` 在裡面。
// ⚠️ 底色交錯（`section--alt`）改成依「實際排在第幾個」算，不再寫死在各區上 ——
//    否則換了順序或關掉一區，就會出現兩塊同色的區塊黏在一起。
//    mockup 的節奏是主視覺之後第一塊有底色，這裡照它：第 0、2、4 個是 alt。
const isAlt = (key: string) => SECTION_ORDER.indexOf(key) % 2 === 0
const physicianCount = DOCTORS.filter((d) => Boolean(d.fields.isPhysician)).length
const nonPhysicianCount = DOCTORS.length - physicianCount

// SEO title 取首頁主標語（hero <h1> 的純文字），不是自己編的字句。
usePageHead({
  title: '要自然‧找四季',
  // ⚠️ 欄位名是 `siteDescription`。寫成 `description` 不會報錯，只會讓首頁
  //    **完全沒有 <meta name="description">**（2026-09-16 由 typecheck 抓到，
  //    並在正式站確認該標籤真的不存在）。
  description: SITE_SETTINGS.siteDescription,
  pageCss: '/assets/pages/01-home.css',
  path: '/',
  jsonLd: {
    '@context': 'https://schema.org',
    '@type': 'MedicalOrganization',
    name: '20SKIN 美醫集團',
    // ⚠️ `url` 與 `logo` 是 Google 認 Organization 這個實體的依據，缺了它
    //    知識面板組不起來。2026-09-15 補 —— 在此之前這個節點只有 name
    //    與 description 兩個欄位，是全站最重要卻最空的一筆結構化資料。
    url: ORIGIN,
    logo: `${ORIGIN}/assets/logo.jpg`,
    description:
      `20SKIN美醫集團設四季診所與二林四季皮膚科，由${physicianCount}位醫師與${nonPhysicianCount}位藝術總監組成團隊，`
      + `提供${treatments.length}項醫美與皮膚科療程，以新中式美學為理念服務全台。`,
    // 兩個院區掛在品牌底下，讓「20SKIN」與兩個實體地點連得起來。
    // ⚠️ 這裡只給識別用的最小欄位 —— 完整的營業時間、地圖、科別在各自的
    //    據點頁上（MedicalClinic），同一份資料不要在首頁再抄一次。
    department: HOME_CLINICS.map((clinic) => ({
      '@type': 'MedicalClinic',
      name: clinic.name,
      url: ORIGIN + clinic.urlPath,
      address: clinic.address,
      telephone: clinic.phone,
    })),
  },
})
</script>

<template>
  <!-- =====================================================================
       1. 主視覺 Hero
       ===================================================================== -->
  <section class="home-hero">
    <div class="container home-hero__layout">
      <div class="home-hero__copy">
        <span class="u-eyebrow">WELCOME TO 20SKIN</span>
        <h1 class="home-hero__title">要自然<span class="home-hero__title-dot">‧</span><br>找四季</h1>
        <p class="home-hero__lede">先看整體，保留你的樣子。</p>
        <p class="home-hero__desc">四季從皮膚科專業出發，先了解你的膚況、在意的地方和日常需求。新中式美學講究比例與留白；放在一張臉上，就是看五官與表情的整體協調，也珍惜原有的特色。需不需要做、適合怎麼做，由醫師面診後和你一起討論。</p>
        <!-- 外連的「立即預約」header 一直都在，首屏改成先帶人看門診與理念（2026-12-01）。 -->
        <div class="home-hero__cta">
          <a class="btn btn--primary" href="/clinics/">查看門診與預約</a>
          <a class="btn btn--ghost" href="/about/">認識四季的理念</a>
        </div>
      </div>

      <div class="home-hero__media">
        <div class="c-ring c-ring--hero" aria-hidden="true"></div>

        <div class="c-slider" data-slider data-slider-interval="5500"
             role="group" aria-roledescription="輪播" aria-label="院區環境">
          <div class="home-hero__frame">
            <div class="c-slider__viewport">
              <div
                v-for="(slide, index) in HERO_SLIDES"
                :key="slide.imagePath"
                class="c-slider__slide"
                :class="{ 'is-active': index === 0 }"
                :data-slide-caption="slide.caption"
                role="group" aria-roledescription="投影片" :aria-label="`${index + 1} / ${HERO_SLIDES.length}`"
              >
                <img
                  :src="slide.imagePath" :srcset="srcsetOf(slide.imagePath)" :sizes="IMAGE_SIZES.half" :alt="slide.alt"
                  :width="slide.imageWidth" :height="slide.imageHeight"
                  :fetchpriority="index === 0 ? 'high' : undefined"
                  :loading="index === 0 ? undefined : 'lazy'"
                >
              </div>
              <div class="home-hero__glow" aria-hidden="true"></div>
            </div>
          </div>

          <div class="c-slider__foot">
            <div class="c-slider__dots" role="tablist" aria-label="選擇投影片">
              <button
                v-for="(slide, index) in HERO_SLIDES"
                :key="slide.imagePath"
                class="c-slider__dot" type="button" role="tab"
                :aria-selected="index === 0 ? 'true' : 'false'"
                :aria-label="`第 ${index + 1} 張：${slide.caption}`"
              ></button>
            </div>
            <!-- ⚠️ 版位可能沒有任何一張圖（院方還沒設定），`HERO_SLIDES[0]` 會是 undefined。 -->
            <p class="home-hero__caption" data-slider-caption>{{ HERO_SLIDES[0]?.caption }}</p>
          </div>
        </div>
      </div>
    </div>
  </section>

  <!-- 主視覺以下六個版位：順序與顯示跟著後台的版位設定（見 <script> 的 SECTION_ORDER）。
       ⚠️ 每一區各自 `v-if`，不是 v-else-if 鏈 —— 中間夾著註解會讓鏈斷掉。 -->
  <template v-for="key in SECTION_ORDER" :key="key">
    <!-- =====================================================================
         2. 八大專科入口（肌膚困擾）
         ===================================================================== -->
    <section v-if="key === 'specialties'" class="section" :class="{ 'section--alt': isAlt(key) }" id="specialties">
      <div class="container">
        <div class="c-sechead">
          <div class="c-sechead__text">
            <span class="u-eyebrow">SKIN CONCERNS</span>
            <h2>看皮膚　找四季</h2>
            <p>從肌膚問題出發，找到對應的專業科別與醫師，而不是先看療程再猜測適合與否。</p>
          </div>
        </div>

        <div class="grid grid--icons">
          <a
            v-for="item in SPECIALTIES" :key="item.slug"
            class="home-specialty" :href="item.urlPath"
          >
            <img v-if="item.imagePath" class="home-specialty__icon" :src="item.imagePath" :alt="`${item.title}icon`" :width="item.iconWidth" :height="item.iconHeight">
            <span class="home-specialty__label">{{ item.title }}</span>
          </a>
        </div>
      </div>
    </section>

    <!-- =====================================================================
         3. 精選療程
         ===================================================================== -->
    <section v-if="key === 'featured-treatments'" class="section" :class="{ 'section--alt': isAlt(key) }" id="treatments">
      <div class="container">
        <div class="c-sechead">
          <div class="c-sechead__text">
            <span class="u-eyebrow">FEATURED TREATMENTS</span>
            <h2>精選療程</h2>
            <p>依科別分類的療程項目，皆由醫師依個人膚況評估後規劃。</p>
          </div>
          <!-- mockup 原文連的是 03-treatment-category.html（光療美顏分類頁），因為 demo 只做了
               那一頁。「查看全部療程」在語意上應指向總覽頁，連到單一分類是示意稿的落差。 -->
          <a class="c-sechead__more" href="/treatments/">查看全部療程 →</a>
        </div>

        <div class="grid grid--4">
          <article v-for="item in FEATURED_TREATMENTS" :key="item.slug" class="c-card c-card--treatment">
            <div class="c-card__media">
              <img :src="item.imagePath" :srcset="srcsetOf(item.imagePath)" :sizes="IMAGE_SIZES.grid4" :alt="item.alt" :width="item.imageWidth" :height="item.imageHeight">
            </div>
            <div class="c-card__body">
              <span class="c-tag c-card__tag">{{ item.categoryLabel }}</span>
              <h3 class="c-card__title"><a :href="item.urlPath">{{ item.title }}</a></h3>
            </div>
          </article>
        </div>
      </div>
    </section>

    <!-- =====================================================================
         4. 最新文章
         ===================================================================== -->
    <section v-if="key === 'latest-articles'" class="section" :class="{ 'section--alt': isAlt(key) }" id="articles">
      <div class="container">
        <div class="c-sechead">
          <div class="c-sechead__text">
            <span class="u-eyebrow">LATEST ARTICLES</span>
            <h2>最新文章</h2>
            <p>醫美新知、皮膚新知與媒體報導，由院內醫師與編輯部共同審核。</p>
          </div>
          <a class="c-sechead__more" href="/blog/">查看全部文章 →</a>
        </div>

        <div class="grid grid--4">
          <article v-for="item in LATEST_ARTICLES" :key="item.title" class="c-card c-card--article">
            <div class="c-card__media">
              <img :src="item.imagePath" :srcset="srcsetOf(item.imagePath)" :sizes="IMAGE_SIZES.grid4" :alt="item.alt" :width="item.imageWidth" :height="item.imageHeight">
            </div>
            <div class="c-card__body">
              <span class="c-tag c-card__tag">{{ item.categoryLabel }}</span>
              <h3 class="c-card__title"><a :href="item.urlPath">{{ item.title }}</a></h3>
              <p class="c-card__excerpt">{{ item.summary }}</p>
              <div class="c-card__meta">
                <span>{{ item.authorLabel }}</span>
                <span>{{ item.displayDate }}</span>
                <span v-if="item.readingMinutes">{{ item.readingMinutes }} 分鐘閱讀</span>
              </div>
            </div>
          </article>
        </div>
      </div>
    </section>

    <!-- =====================================================================
         5. 醫師團隊
         ===================================================================== -->
    <section v-if="key === 'doctors'" class="section" :class="{ 'section--alt': isAlt(key) }" id="doctors">
      <div class="container">
        <div class="c-sechead">
          <div class="c-sechead__text">
            <span class="u-eyebrow">OUR DOCTORS</span>
            <h2>醫師團隊</h2>
            <p>是否施作與療程規劃由醫師面診評估；藝術總監提供美學觀點。</p>
          </div>
          <a class="c-sechead__more" href="/team/">查看全部 {{ FEATURED_DOCTORS.length }} 位團隊成員 →</a>
        </div>
      </div>

      <div class="container">
        <div class="home-doctors__grid">
          <article v-for="doctor in FEATURED_DOCTORS" :key="doctor.name" class="c-card c-card--doctor">
            <div class="c-card__media">
              <img :src="doctor.photoPath" :srcset="srcsetOf(doctor.photoPath)" :sizes="IMAGE_SIZES.grid4" :alt="`${doctor.name} ${roleText(doctor.jobTitle)}`" :width="doctor.photoWidth" :height="doctor.photoHeight" loading="lazy">
            </div>
            <div class="c-card__body">
              <h3 class="c-card__title"><a :href="doctor.urlPath">{{ doctor.name }}</a></h3>
              <div class="c-card__meta">
                <span v-for="line in roleLines(doctor.jobTitle)" :key="line">{{ line }}</span>
              </div>
            </div>
          </article>
        </div>
      </div>
    </section>

    <!-- =====================================================================
         6. 據點資訊
         ===================================================================== -->
    <section v-if="key === 'clinics'" class="section" :class="{ 'section--alt': isAlt(key) }" id="clinics">
      <div class="container">
        <div class="c-sechead">
          <div class="c-sechead__text">
            <span class="u-eyebrow">OUR CLINICS</span>
            <h2>據點資訊</h2>
            <p>兩個院區，各自的門診時段與聯絡方式如下。</p>
          </div>
        </div>

        <div class="grid grid--2">
          <div v-for="clinic in HOME_CLINICS" :key="clinic.name" class="home-clinic">
            <div class="home-clinic__head">
              <h3 class="home-clinic__name c-heading-bar">{{ clinic.name }}</h3>
            </div>
            <address class="home-clinic__nap">
              電話：{{ clinic.phone }}<br>
              地址：{{ clinic.address }}
            </address>
            <table class="c-hours">
              <caption class="visually-hidden">{{ clinic.name }}門診時間表</caption>
              <thead>
                <tr>
                  <th scope="col" class="c-hours__corner">門診時間</th>
                  <th v-for="day in HOURS_WEEKDAY_LABELS" :key="day" scope="col">{{ day }}</th>
                </tr>
              </thead>
              <tbody>
                <!-- ⚠️ 欄位名與據點頁同一組（label／days）—— 首頁原本用的是另一組名字，
                     而那組從來沒有被填過，表格因此只有表頭。 -->
                <tr v-for="row in clinic.hoursRows" :key="row.label">
                  <th scope="row">{{ row.label }}</th>
                  <td v-for="(open, dayIndex) in row.days" :key="dayIndex" :class="{ 'c-hours__cell--off': !open }">
                    <span v-if="open" class="c-hours__mark" aria-hidden="true"></span><span class="visually-hidden">{{ open ? '看診' : '休診' }}</span>
                  </td>
                </tr>
              </tbody>
            </table>
            <p class="c-hours__foot">{{ clinic.hoursFootnote }}</p>
            <div class="home-clinic__actions">
              <a class="btn btn--ghost btn--sm" :href="clinic.urlPath">查看診所介紹</a>
            </div>
          </div>
        </div>
      </div>
    </section>

    <!-- =====================================================================
         7. 品牌理念摘要
         ===================================================================== -->
    <section v-if="key === 'brand-story'" class="section" :class="{ 'section--alt': isAlt(key) }" id="philosophy">
      <div class="container home-philosophy__layout">
        <div class="home-philosophy__media">
          <div class="c-ring c-ring--gold home-philosophy__ring" aria-hidden="true"></div>
          <div class="home-philosophy__frame">
            <div class="home-philosophy__frame-inner">
              <img src="/assets/img/banner2.jpg" alt="診所大理石品牌牆與接待空間，展現新中式美學的簡約質感" width="320" height="220">
            </div>
          </div>
        </div>

        <div class="home-philosophy__copy">
          <h2 class="home-philosophy__kicker">四季怎麼看自然</h2>
          <p class="home-philosophy__quote">以古為師，將東方的美學藝術，與「醫美微整形」創新結合。</p>

          <div class="home-philosophy__points">
            <div class="home-philosophy__point">
              <h3 class="c-heading-bar">先看整體</h3>
              <p>先看五官比例、表情與膚況的整體協調，而不是只盯著單一部位。</p>
            </div>
            <div class="home-philosophy__point">
              <h3 class="c-heading-bar">懂得留白</h3>
              <p>能不做的就不做，該分次的就分次，保留你原有的表情與特色。</p>
            </div>
            <div class="home-philosophy__point">
              <h3 class="c-heading-bar">醫師評估</h3>
              <p>需不需要做、適合怎麼做，由醫師面診評估後和你一起討論。</p>
            </div>
          </div>

          <a class="c-sechead__more" href="/about/">了解品牌故事 →</a>
        </div>
      </div>
    </section>
  </template>
</template>
