using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Skin20.Api.Models.Entities;

namespace Skin20.Api.Common;

/// <summary>
/// 把一份**已核准的版本快照**切成 AI 問答檢索用的片段（CLAUDE.md 決策 28）。
///
/// <para>
/// 🔴 <b>不要用 <see cref="SearchTextBuilder.Build"/> 代替這一支。</b> 那一支是給站內搜尋用的：
/// 整份 <c>fields</c> 壓成一行、截 4000 字，<b>結構全丟</b>。檢索要的剛好相反 ——
/// 「這一段在講什麼」（段落標題）與「這一段屬於哪一頁」（麵包屑）決定了命中率。
/// 但葉節點的處理沿用 <see cref="SearchTextBuilder.Collapse"/>，不另寫一份。
/// </para>
///
/// <para>
/// ⚠️ <b>這個檔案的相依僅限 <c>Models.Entities</c>（取 <c>ContentType</c>）</b>，
/// 比照 <see cref="Indexability"/> —— <c>tools/ai-index-inspect</c> 以
/// <c>&lt;Compile Include&gt;</c> 連結同一份原始碼，加別的相依會讓那邊編不過。
/// </para>
///
/// <para>
/// ⚠️ <b>切壞了不會有任何錯誤訊息</b>，症狀是「AI 答非所問」或「明明站上有寫卻說不知道」。
/// 所以 <c>tools/ai-index-inspect --dry-run</c> 是零成本的、必跑的驗收 ——
/// 它不碰 Gemini、不碰 Blob，只把切出來的片段倒成人看得懂的文字檔。
/// </para>
/// </summary>
public static class AiChunker
{
    /// <summary>一塊的目標長度下限。低於這個長度會試著與相鄰段落合併。</summary>
    private const int MinChunkChars = 350;

    /// <summary>一塊的目標長度上限。</summary>
    private const int TargetChunkChars = 700;

    /// <summary>硬上限。超過就以句號為界切開，相鄰塊重疊一句。</summary>
    private const int HardChunkChars = 900;

    /// <summary>
    /// 切塊規則的版本。<b>改了任何會讓同一份快照切出不同塊的規則，就要加一</b>。
    ///
    /// <para>
    /// 🔴 索引只在「內容重新發布」時重切（manifest 比對的是 <c>PublishedVersionId</c>）——
    /// 少了這個號碼，改了切塊、部署了、測試全過，線上用的卻永遠是舊的塊，而且不會有任何徵兆。
    /// 版本不同的內容會被當成「有變動」，逐輪重切（舊塊留到新塊嵌好才換掉，不清空索引）。
    /// </para>
    /// <para>1：初版（2026-09-18）。2：據點的營業時間與地址獨立成塊（2026-10-01）。
    /// 3：療程專屬 FAQ 標上療程名稱、醫師空白欄位不輸出（2026-10-01）。
    /// 4：收錄範圍改用 <c>Indexability.IsAiEligible</c>，內容未寫完的療程也進語料（2026-10-02）。
    /// 5：困擾與案例改讀 <c>bodyBlocks</c>（單一編輯器，2026-11-11），空的才退回舊的固定區。
    /// 6：療程的原理改讀 <c>mechanismBlocks</c>（單一編輯器，2026-11-12），空的才退回舊的 <c>mechanism</c>。</para>
    /// </summary>
    public const int Version = 6;

    /// <summary>
    /// 主站舊文的權重（<c>fields.sourceSite == 1</c>，692 篇社群行銷貼文）。
    ///
    /// <para>
    /// 🔴 它們<b>同時</b>被降權與標成不可引用（<see cref="AiChunk.Citable"/> = false）——
    /// 那批文字是「無恢復期」「立即有感」「維持長達 24 月」這種廣告語氣，
    /// 讓 AI 把它們當衛教依據附連結出去，是醫療廣告面的曝險（相關敘述請以主管機關函釋
    /// 及院方法務意見為準）。Tim 2026-09-18 定案：納入檢索、降權、不可引用。
    /// </para>
    /// </summary>
    private const double LegacyMainSiteWeight = 0.75;

    /// <summary>
    /// FAQ 的 AI 摘要版答案加成。docs/04 §2 就是為了「給機器抽取」而寫的那一欄
    /// （60–100 字、語意自足、第一句直接回答），它天生就是最好的檢索目標。
    /// </summary>
    private const double FaqAiAnswerWeight = 1.15;

    /// <summary>
    /// 據點「營業時間與地址」那一塊的加成，與 FAQ 的 AI 摘要版同級。
    ///
    /// <para>
    /// 🔴 <b>少了它，「台中的診所幾點營業？」檢索不到據點頁</b>（2026-10-01 實測）：
    /// 營業時間是全站唯一的來源，卻輸給「需要提前多久預約？」這種短 FAQ（0.708 × 1.15 = 0.814）。
    /// 獨立成塊、寫進院區所在地之後原始分數 0.698 → 0.748，仍要同級加成才排得上去。
    /// 它跟 AI 摘要版一樣是結構化的事實，不是行銷文字，給同一個加成站得住。
    /// </para>
    /// <para>⚠️ 加成不同的段落不會被 <see cref="Merge"/> 併掉 —— 這一塊因此一定獨立。</para>
    /// </summary>
    private const double ClinicFactWeight = FaqAiAnswerWeight;

    /// <summary>主站舊文的 <c>sourceSite</c> 值（2 是 blog 站，docs/06 §4）。</summary>
    private const int SourceSiteMain = 1;

    /// <summary>文章標籤。⚠️ 與 <c>SearchHandler</c> 排除標籤是同一條理由：內容單薄，混進來只會稀釋。</summary>
    private const int TermTypeTag = 4;

    /// <summary>
    /// 進索引的一塊。
    /// <para>⚠️ <see cref="Breadcrumb"/> 只進**嵌入的輸入**，不併進 <see cref="Text"/> ——
    /// 併進去模型會把它當內文念出來。</para>
    /// </summary>
    public sealed record AiChunk(
        int ContentItemId,
        int PublishedVersionId,
        byte ContentType,
        string Url,
        string Title,
        string Heading,
        double Weight,
        bool Citable,
        string Text)
    {
        public string Breadcrumb =>
            string.IsNullOrEmpty(Heading)
                ? $"【{ContentTypeLabels.Of(ContentType)}】{Title}"
                : $"【{ContentTypeLabels.Of(ContentType)}】{Title} — {Heading}";

        /// <summary>送去嵌入的完整文字：麵包屑一行 ＋ 內容。</summary>
        public string EmbeddingInput => $"{Breadcrumb}\n{Text}";
    }

    /// <summary>
    /// 要切的一筆內容。<paramref name="Url"/> 由呼叫端解析好
    /// （FAQ 沒有獨立網址，要指到所屬分類頁 —— 見 <c>AiIndexBuilder</c>）。
    /// <paramref name="OwnerTitle"/>：療程專屬 FAQ 的所屬療程名稱（只有 FAQ 用得到，
    /// 此時 <paramref name="Url"/> 也應該是那一頁療程）。
    /// </summary>
    public sealed record AiChunkSource(
        int ContentItemId, int PublishedVersionId, byte ContentType, string? Url, string SnapshotJson,
        string? OwnerTitle = null);

    /// <summary>
    /// 切塊。回空陣列代表這一筆不進索引（沒有網址、內容不值得索引、或切不出文字）。
    /// </summary>
    public static IReadOnlyList<AiChunk> Build(AiChunkSource source)
    {
        if (string.IsNullOrWhiteSpace(source.Url)) return [];

        JsonNode? root;
        try { root = JsonNode.Parse(source.SnapshotJson); }
        catch (JsonException) { return []; }
        if (root is not JsonObject snapshot) return [];

        // 🔴 用 IsAiEligible，**不是** IsIndexable —— 後者是「寫完了沒、給不給搜尋引擎收」，
        //    會把 27 個還沒寫完、但已經有適應症與許可證字號的療程整批擋在 AI 外面（2026-10-02）。
        //    判斷仍放在 Indexability.cs，與搜尋引擎那一份並排，不在這裡另寫。
        if (!Indexability.IsAiEligible(source.ContentType, snapshot)) return [];

        var type = (ContentType)source.ContentType;
        var fields = snapshot["fields"] as JsonObject;

        // 搜尋頁與 404 自己不該進語料（同 SearchHandler 的理由）。
        if (type == ContentType.Page && SystemKeyOf(fields) is "search" or "not-found") return [];
        if (type == ContentType.Term && IntOf(fields, "termType") == TermTypeTag) return [];

        var title = snapshot["title"]?.GetValue<string>() ?? "";
        var sections = SectionsOf(type, snapshot, fields).ToList();

        // 🔴 療程專屬 FAQ 的標題換成療程名稱（問題本身仍是 Heading）——
        //    模型看到的是「（常見問題）鉑金版蜂巢皮秒雷射 — 懷孕可以做嗎？」，
        //    少了它，「本療程」「建議 3–5 次」就會被當成所有療程通用。
        if (type == ContentType.Faq && !string.IsNullOrWhiteSpace(source.OwnerTitle))
            title = source.OwnerTitle;
        if (sections.Count == 0) return [];

        var isLegacyMainSite = type == ContentType.Article && IntOf(fields, "sourceSite") == SourceSiteMain;
        var weight = isLegacyMainSite ? LegacyMainSiteWeight : 1.0;
        var citable = !isLegacyMainSite;

        var chunks = new List<AiChunk>();
        foreach (var section in Merge(sections))
        {
            foreach (var text in Pack(section.Text))
            {
                chunks.Add(new AiChunk(
                    source.ContentItemId, source.PublishedVersionId, source.ContentType,
                    source.Url!, title, section.Heading,
                    section.Boost * weight, citable, text));
            }
        }

        return chunks;
    }

    // ════════════════════════════════════════════════════════════════════
    // 各單元的段落切法
    // ════════════════════════════════════════════════════════════════════

    private sealed record Section(string Heading, string Text, double Boost = 1.0);

    private static IEnumerable<Section> SectionsOf(ContentType type, JsonObject snapshot, JsonObject? fields)
    {
        var summary = Collapse(snapshot["summary"]?.GetValue<string>() ?? "");
        if (summary.Length > 0) yield return new Section("", summary);

        if (fields is null) yield break;

        IEnumerable<Section> body = type switch
        {
            ContentType.Treatment => TreatmentSections(fields),
            ContentType.Concern => ConcernSections(fields),
            ContentType.Doctor => DoctorSections(fields),
            ContentType.Clinic => ClinicSections(snapshot["title"]?.GetValue<string>() ?? "", fields),
            ContentType.Case => CaseSections(fields),
            ContentType.Faq => FaqSections(snapshot, fields),
            ContentType.Term => [new Section("", Collapse(Flatten(fields["intro"])))],
            ContentType.Article or ContentType.Page => BodyBlockSections(fields["bodyBlocks"], fields["lead"]),
            _ => [],
        };

        foreach (var section in body)
        {
            if (section.Text.Length > 0) yield return section;
        }
    }

    /// <summary>
    /// 文章與頁面的內文。
    /// <para>
    /// 文章的 <c>bodyBlocks</c> 是區塊陣列（<c>paragraph</c>／<c>heading</c>／<c>list</c>／
    /// <c>figure</c>／<c>note</c>／<c>table</c>），**每個 heading 開一個新段** ——
    /// 實測 1083 篇共 20,600 個區塊、1,598 個 H2，而 docs/03 §4 ② 要求的「H2 用完整問句」
    /// 讓那些標題天生就是好的檢索錨點。
    /// </para>
    /// <para>
    /// ⚠️ 頁面的 <c>bodyBlocks</c> 形狀是**每一頁自己一套**（品牌理念是 pillars／timeline／
    /// teamPreview，新中式美學是 meta／toc／faqs／sister），不是區塊陣列。
    /// 那種情況退回「每個最上層鍵一段」，用鍵名當不了標題就不給標題。
    /// </para>
    /// </summary>
    private static IEnumerable<Section> BodyBlockSections(JsonNode? bodyBlocks, JsonNode? lead)
    {
        var leadText = Collapse(Flatten(lead));
        if (leadText.Length > 0) yield return new Section("", leadText);

        var parsed = ParseMaybeJsonString(bodyBlocks);

        if (parsed is JsonArray blocks)
        {
            var heading = "";
            var buffer = new StringBuilder();

            foreach (var block in blocks)
            {
                if (block is not JsonObject b) continue;
                var kind = b["type"]?.GetValue<string>() ?? "";

                if (kind == "heading")
                {
                    if (buffer.Length > 0)
                    {
                        yield return new Section(heading, Collapse(buffer.ToString()));
                        buffer.Clear();
                    }
                    heading = Collapse(b["text"]?.GetValue<string>() ?? "");
                    continue;
                }

                var text = BlockText(b, kind);
                if (text.Length > 0) buffer.Append(text).Append('\n');
            }

            if (buffer.Length > 0) yield return new Section(heading, Collapse(buffer.ToString()));
            yield break;
        }

        if (parsed is JsonObject obj)
        {
            foreach (var (key, value) in obj)
            {
                var text = Collapse(Flatten(value));
                if (text.Length > 0) yield return new Section("", text);
            }
        }
    }

    private static string BlockText(JsonObject block, string kind) => kind switch
    {
        // ⚠️ 圖片只取說明文字，不取網址（`figure.image.src` 進了語料就是一串沒有意義的雜訊）。
        "figure" => Collapse(block["caption"]?.GetValue<string>() ?? ""),
        "list" => Collapse(Flatten(block["items"])),
        "table" => Collapse($"{Flatten(block["headers"])} {Flatten(block["rows"])}"),
        _ => Collapse(block["text"]?.GetValue<string>() ?? ""),
    };

    private static IEnumerable<Section> TreatmentSections(JsonObject f)
    {
        yield return new Section("", Collapse(Text(f, "subtitle")));

        yield return HeadedSection(f["indications"], "適應症", node =>
            Join(Items(node, "items").Select(i => $"{Text(i, "title")}：{Text(i, "desc")}")));

        // 2026-11-12 起原理由單一編輯器維護（mechanismBlocks，與文章同一套區塊）。
        // ⚠️ 判斷「有沒有」要與前台 `treatments.ts` 一致：陣列非空才算，否則退回舊的 mechanism。
        // ⚠️ 沒有小標的開頭段落補上「療程原理」—— 這一塊混在療程的其他區段裡，
        //    沒有標題的話檢索到了也看不出它在講原理。
        if (HasBlocks(f["mechanismBlocks"]))
        {
            foreach (var section in BodyBlockSections(f["mechanismBlocks"], null))
                yield return section.Heading.Length > 0 ? section : section with { Heading = "療程原理" };
        }
        else
        {
            yield return HeadedSection(f["mechanism"], "療程原理", node => Join(Strings(node, "paragraphs")));
        }

        var duration = Text(f, "durationText");
        var sessions = Text(f, "sessionsText");
        if (duration.Length > 0 || sessions.Length > 0)
            yield return new Section("療程時間與建議次數", Collapse($"療程時間：{duration}。建議次數：{sessions}。"));

        yield return HeadedSection(f["aftercare"], "術後照護", node =>
            Join(Items(node).Select(i => $"{Text(i, "when")}：{Text(i, "desc")}")));

        yield return HeadedSection(f["contraindications"], "禁忌症與注意事項", node =>
            Join([.. Strings(node, "items"), Text(ParseMaybeJsonString(node) as JsonObject, "note")]));

        yield return HeadedSection(f["facts"], "療程事實一覽", LabelValue);
        yield return HeadedSection(f["deviceInfo"], "儀器資訊", LabelValue);

        // 許可證字號 2026-11-27 由 deviceInfo 的一列獨立出來。舊快照沒有這個鍵（字號還在上一行的
        // deviceInfo 裡），切出來的塊與先前相同，所以 Version 不必加一；重新發布的那一筆本來就會重切。
        var licenseNo = Text(f, "licenseNo");
        if (licenseNo.Length > 0)
            yield return new Section("儀器資訊", Collapse($"醫療器材許可字號：{licenseNo}"));

        yield return HeadedSection(f["steps"], "療程流程", node =>
            Join(Items(node).Select(i => $"{Text(i, "title")}：{Text(i, "desc")}")));
    }

    private static IEnumerable<Section> ConcernSections(JsonObject f)
    {
        // 2026-11-11 起困擾的內文由單一編輯器維護（bodyBlocks，與文章同一套區塊）。
        // ⚠️ 判斷「有沒有」要與前台 `concerns.ts` 一致：陣列非空才算，否則退回舊的四區 ——
        //    兩邊不一致的話，AI 讀到的是前台已經不顯示的那一份。
        if (HasBlocks(f["bodyBlocks"]))
        {
            foreach (var section in BodyBlockSections(f["bodyBlocks"], null)) yield return section;
            yield break;
        }

        yield return HeadedSection(f["symptoms"], "常見症狀", node => Join(Strings(node, "paragraphs")));

        yield return HeadedSection(f["causes"], "成因", node =>
            Join([Text(ParseMaybeJsonString(node) as JsonObject, "intro"),
                  .. Items(node, "facts").Select(i => $"{Text(i, "label")}：{Text(i, "text")}")]));

        yield return HeadedSection(f["selfCheckGuide"], "自我檢視", node =>
            Join([Text(ParseMaybeJsonString(node) as JsonObject, "intro"),
                  .. Items(node, "types").Select(i => $"{Text(i, "title")}：{Collapse(Flatten(i?["points"]))}")]));

        yield return HeadedSection(f["whenToSeeDoctor"], "什麼時候該就醫", node => Join(Strings(node, "items")));
    }

    private static IEnumerable<Section> DoctorSections(JsonObject f)
    {
        // ⚠️ 14 位團隊成員裡有一位不是醫師（藝術總監，`isPhysician`）——
        //    語料裡一律稱醫師的話，AI 就會把她講成醫師（CLAUDE.md 關鍵數字）。
        var isPhysician = f["isPhysician"]?.GetValueKind() == JsonValueKind.True;
        var role = isPhysician ? "醫師" : "團隊成員";
        var jobTitle = Collapse(Text(f, "jobTitle").Replace("\n", "、"));
        var specialty = Text(f, "specialty");

        // 空的欄位不輸出（原本是「專長：。」—— 對模型是雜訊，還像是在暗示「專長是空白」）。
        var parts = new List<string> { $"身分：{role}" };
        if (jobTitle.Length > 0) parts.Add($"職稱：{jobTitle}");
        if (specialty.Length > 0) parts.Add($"專長：{specialty}");
        yield return new Section("職稱與專長", Collapse(string.Join("。", parts) + "。"));

        yield return HeadedSection(f["bio"], "簡介", node => Join(Strings(node, "paragraphs")));
        yield return HeadedSection(f["publications"], "著作與發表", node =>
            Join(Items(node).Select(i => $"{Text(i, "title")} {Text(i, "meta")}")));

        var credentials = Join(Items(f["credentials"]).Select(i => Text(i, "text")));
        if (credentials.Length > 0) yield return new Section("經歷與資格", credentials);
    }

    private static IEnumerable<Section> ClinicSections(string title, JsonObject f)
    {
        // 🔴 營業時間**必須合成人看得懂的中文**。原始資料是
        //    `[{dayOfWeek:1, startTime:"09:00:00", endTime:"13:00:00"}, …]` 十列 ——
        //    直接攤平就是一串數字，「幾點營業」這種最常見的問題永遠檢索不到。
        // 🔴 而且要**跟地址同一塊、開頭寫院區所在地**：使用者問的是「台中的」「二林的」，
        //    不是院所名稱。原本這兩段被併進簡介與交通裡，訊號被稀釋到排不進前六。
        var address = Text(f, "address");
        var area = AreaOf(address);
        var hours = BusinessHours(f["businessHours"], out var closed);

        var facts = new StringBuilder();
        if (hours.Length > 0)
        {
            facts.Append(area.Length > 0 ? $"{title}（{area}）門診營業時間：" : $"{title}門診營業時間：");
            facts.Append(hours).Append('。');
            if (closed.Length > 0) facts.Append($"{closed}休診。");
            facts.Append('\n');
        }
        var phone = Text(f, "phone");
        if (address.Length > 0) facts.Append($"地址：{address}。");
        if (phone.Length > 0) facts.Append($"電話：{phone}。");
        yield return new Section("營業時間與地址", Collapse(facts.ToString()), ClinicFactWeight);

        yield return HeadedSection(f["transportInfo"], "交通方式", node =>
            Join(Items(node).Select(i => $"{Text(i, "title")}：{Collapse(Flatten(i?["points"]))}")));

        yield return new Section("關於這個據點", Collapse(Flatten(f["intro"])));
    }

    /// <summary>「台中市南屯區公益路…」→「台中市南屯區」；認不出來回空字串。</summary>
    private static string AreaOf(string address) =>
        Regex.Match(address, "^[^市縣]{1,3}[市縣](?:[^區鎮鄉市]{1,3}[區鎮鄉市])?").Value;

    /// <summary>⚠️ <c>dayOfWeek</c> <b>0 是星期日</b>（docs/08 §C-7）。差一格整排錯開。</summary>
    private static string BusinessHours(JsonNode? node, out string closed)
    {
        closed = "";
        string[] names = ["週日", "週一", "週二", "週三", "週四", "週五", "週六"];
        var byDay = new SortedDictionary<int, List<string>>();

        foreach (var item in Items(node))
        {
            if (item is null) continue;
            var day = item["dayOfWeek"]?.GetValue<int>() ?? -1;
            if (day is < 0 or > 6) continue;

            var start = Text(item, "startTime");
            var end = Text(item, "endTime");
            if (start.Length == 0 || end.Length == 0) continue;

            // "09:00:00" → "09:00"
            var span = $"{start[..Math.Min(5, start.Length)]}–{end[..Math.Min(5, end.Length)]}";
            if (!byDay.TryGetValue(day, out var list)) byDay[day] = list = [];
            list.Add(span);
        }

        if (byDay.Count == 0) return "";

        // 週一排前面、週日排最後，與前台的 HOURS_WEEKDAY_LABELS 一致。
        var ordered = byDay.Keys.OrderBy(d => (d + 6) % 7);

        // 沒有任何時段的那幾天寫成「週日休診」—— 否則「週日有看診嗎？」只能靠模型從缺席推論。
        closed = string.Join("、", Enumerable.Range(0, 7)
            .Where(d => !byDay.ContainsKey(d)).OrderBy(d => (d + 6) % 7).Select(d => names[d]));

        return Collapse(string.Join("；", ordered.Select(d => $"{names[d]} {string.Join("、", byDay[d])}")));
    }

    private static IEnumerable<Section> CaseSections(JsonObject f)
    {
        var narrative = ParseMaybeJsonString(f["narrative"]) as JsonObject;

        if (narrative?["facts"] is JsonObject facts)
        {
            var labels = new Dictionary<string, string>
            {
                ["condition"] = "狀況", ["mainConcern"] = "主要困擾", ["treatmentName"] = "療程",
                ["sessions"] = "次數", ["period"] = "療程期間", ["doctorName"] = "醫師", ["recovery"] = "恢復期",
            };
            var parts = labels
                .Where(kv => Text(facts, kv.Key).Length > 0)
                .Select(kv => $"{kv.Value}：{Text(facts, kv.Key)}");
            yield return new Section("個案基本資料", Collapse(string.Join("。", parts)));
        }

        // 2026-11-11 起敘述段落／時間軸／回饋改由 bodyBlocks 維護；有就只讀它（理由同困擾）。
        if (HasBlocks(f["bodyBlocks"]))
        {
            foreach (var section in BodyBlockSections(f["bodyBlocks"], null)) yield return section;
        }
        else
        {
            foreach (var section in Items(narrative?["sections"]))
            {
                yield return new Section(
                    Text(section, "heading"),
                    Collapse(Flatten(section?["paragraphs"])));
            }

            var timeline = Join(Items(narrative?["timeline"])
                .Select(i => $"{Text(i, "when")} {Text(i, "title")}：{Text(i, "text")}"));
            if (timeline.Length > 0) yield return new Section("療程時間軸", timeline);
        }

        var variance = Text(f, "individualVarianceStatement");
        if (variance.Length > 0) yield return new Section("個別差異說明", variance);
    }

    /// <summary>
    /// FAQ：問題是 <c>ContentItems.Title</c>，答案有兩版（docs/04 §2）。
    /// <para>AI 摘要版單獨成一塊並加成 —— 它是唯一「為了給機器抽取」而寫的欄位。</para>
    /// </summary>
    private static IEnumerable<Section> FaqSections(JsonObject snapshot, JsonObject f)
    {
        var question = Collapse(snapshot["title"]?.GetValue<string>() ?? "");
        var ai = Text(f, "aiAnswer");
        var web = Text(f, "webAnswer");

        if (ai.Length > 0) yield return new Section(question, ai, FaqAiAnswerWeight);
        if (web.Length > 0 && web != ai) yield return new Section(question, web);
    }

    private static Section HeadedSection(JsonNode? node, string fallbackHeading, Func<JsonNode?, string> body)
    {
        var parsed = ParseMaybeJsonString(node);
        var heading = parsed is JsonObject obj ? Collapse(Text(obj, "heading")) : "";
        return new Section(heading.Length > 0 ? heading : fallbackHeading, Collapse(body(node)));
    }

    private static string LabelValue(JsonNode? node) =>
        Join(Items(node).Select(i => $"{Text(i, "label")}：{Text(i, "value")}"));

    // ════════════════════════════════════════════════════════════════════
    // 打包：把段落切成 350–700 字元、硬上限 900 的塊
    // ════════════════════════════════════════════════════════════════════

    /// <summary>
    /// 把相鄰的小段併起來，直到接近 <see cref="MinChunkChars"/>。
    ///
    /// <para>
    /// 🔴 <b>不合併的話，三分之一的塊會短於 100 字</b>（2026-09-18 實測 4,883 塊裡有 1,723 塊）——
    /// 一個 heading 配一句話就自成一塊，而那種塊在檢索時只會是雜訊：
    /// 它既搶了 top-K 的名額，本身又沒有足以回答問題的資訊。
    /// </para>
    /// <para>
    /// ⚠️ <b>加成不同的段落不可以併</b>（FAQ 的 AI 摘要版是唯一「為機器而寫」的欄位，
    /// 併進網頁版答案就等於把那個加成稀釋掉）。
    /// </para>
    /// <para>
    /// ⚠️ 併進來的段落，它的標題要**寫進內文**（<c>標題：內容</c>）——
    /// 中繼資料只留得下第一個標題，丟掉其餘的等於丟掉「這段在講什麼」。
    /// </para>
    /// </summary>
    private static IEnumerable<Section> Merge(List<Section> sections)
    {
        var buffer = new List<Section>();
        var length = 0;

        foreach (var section in sections)
        {
            if (buffer.Count > 0 && (buffer[0].Boost != section.Boost || length >= MinChunkChars))
            {
                yield return Flush(buffer);
                buffer.Clear();
                length = 0;
            }

            buffer.Add(section);
            length += section.Text.Length;
        }

        if (buffer.Count > 0) yield return Flush(buffer);

        static Section Flush(List<Section> group)
        {
            if (group.Count == 1) return group[0];

            var text = string.Join("\n", group.Select((s, i) =>
                i > 0 && s.Heading.Length > 0 ? $"{s.Heading}：{s.Text}" : s.Text));

            return new Section(group[0].Heading, text, group[0].Boost);
        }
    }

    /// <summary>
    /// ⚠️ 超長段落以句號為界切開，**相鄰塊重疊一句** ——
    /// 按固定字元數切會把中文句子劈半，那一半在檢索與生成兩邊都沒有用。
    /// </summary>
    private static IEnumerable<string> Pack(string text)
    {
        if (text.Length == 0) yield break;
        if (text.Length <= HardChunkChars) { yield return text; yield break; }

        var sentences = SplitSentences(text);
        var buffer = new StringBuilder();
        string? previous = null;

        foreach (var sentence in sentences)
        {
            if (buffer.Length > 0 && buffer.Length + sentence.Length > TargetChunkChars)
            {
                yield return buffer.ToString();
                buffer.Clear();

                // 重疊一句，但**不可以讓下一塊一開始就超過硬上限** ——
                // 2026-09-18 實測：少了這個判斷，一句長句配一句重疊會切出 1157 字的塊。
                if (previous is not null && previous.Length + sentence.Length <= HardChunkChars)
                    buffer.Append(previous);
            }
            buffer.Append(sentence);
            previous = sentence;
        }

        if (buffer.Length > 0) yield return buffer.ToString();
    }

    private static List<string> SplitSentences(string text)
    {
        var result = new List<string>();
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] is not ('。' or '！' or '？' or '\n' or ';' or '；')) continue;
            result.Add(text[start..(i + 1)]);
            start = i + 1;
        }
        if (start < text.Length) result.Add(text[start..]);

        // 一句就超過硬上限（沒有標點的長段）才退回硬切。
        var safe = new List<string>(result.Count);
        foreach (var sentence in result)
        {
            for (var i = 0; i < sentence.Length; i += HardChunkChars)
                safe.Add(sentence[i..Math.Min(i + HardChunkChars, sentence.Length)]);
        }
        return safe;
    }

    // ════════════════════════════════════════════════════════════════════
    // 小工具
    // ════════════════════════════════════════════════════════════════════

    /// <summary>區塊欄位在快照裡是<b>一個 JSON 字串</b>（API 存的是 <c>GetRawText()</c>），要再 parse 一次。</summary>
    private static bool HasBlocks(JsonNode? value) => ParseMaybeJsonString(value) is JsonArray { Count: > 0 };

    private static JsonNode? ParseMaybeJsonString(JsonNode? value)
    {
        if (value is null || value.GetValueKind() == JsonValueKind.Null) return null;
        if (value.GetValueKind() != JsonValueKind.String) return value;

        var raw = value.GetValue<string>();
        if (raw.Length == 0 || (raw[0] != '[' && raw[0] != '{')) return value;

        try { return JsonNode.Parse(raw); }
        catch (JsonException) { return value; }
    }

    private static IEnumerable<JsonObject?> Items(JsonNode? node, string? key = null)
    {
        var parsed = ParseMaybeJsonString(node);
        var target = key is null ? parsed : (parsed as JsonObject)?[key];
        if (target is not JsonArray array) return [];
        return array.Select(x => x as JsonObject);
    }

    private static IEnumerable<string> Strings(JsonNode? node, string key)
    {
        var parsed = ParseMaybeJsonString(node);
        if ((parsed as JsonObject)?[key] is not JsonArray array) return [];
        return array.Select(x => x?.GetValueKind() == JsonValueKind.String ? x.GetValue<string>() : "");
    }

    private static string Text(JsonObject? obj, string key)
    {
        if (obj?[key] is not JsonNode node) return "";
        return node.GetValueKind() == JsonValueKind.String ? Collapse(node.GetValue<string>()) : "";
    }

    /// <summary>
    /// 以句號串起來。⚠️ 原本就以句號結尾的要先去掉，否則會串出「…執行。。痘疤…」這種疊字
    /// ——嵌入模型與生成模型都會照單全收。
    /// </summary>
    private static string Join(IEnumerable<string> parts) =>
        Collapse(string.Join("。", parts
            .Where(p => !string.IsNullOrWhiteSpace(p) && p != "：")
            .Select(p => p.TrimEnd('。', '．', '.', ' '))
            .Where(p => p.Length > 0)));

    private static int? IntOf(JsonObject? fields, string key) =>
        fields?[key] is JsonValue v && v.TryGetValue<int>(out var i) ? i : null;

    private static string? SystemKeyOf(JsonObject? fields) =>
        fields?["systemKey"]?.GetValueKind() == JsonValueKind.String
            ? fields["systemKey"]!.GetValue<string>()
            : null;

    private static string Flatten(JsonNode? node) => SearchTextBuilder.Flatten(node);

    private static string Collapse(string text) => SearchTextBuilder.Collapse(text);
}
