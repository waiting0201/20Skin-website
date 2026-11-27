using System.Text.Json;
using System.Text.Json.Nodes;
using Skin20.Api.Models.Entities;

namespace Skin20.Api.Common;

/// <summary>
/// 「這一筆內容夠不夠實在，值得讓搜尋引擎收錄嗎」。
///
/// <para>
/// 🔴 <b>這段判斷全專案只能有一份。</b> 它同時決定兩件事：
/// 頁面要不要輸出 <c>noindex</c>，以及要不要收進 sitemap。
/// 兩邊各判一次的下場已經發生過 —— 2026-09-15 發現 sitemap 收了 <b>29 個 noindex 的網址</b>
/// （27 個「內容建置中」的療程頁 ＋ 兩個無條文的法務頁），
/// Search Console 會把這個組合直接報成錯誤，也白吃 1108 篇文章的爬取預算。
/// </para>
///
/// <para>
/// ⚠️ 當時的成因是「sitemap 在建置期依資料庫欄位產生、noindex 在算繪時依內容判斷」。
/// <b>把 sitemap 改成執行期並不會自動解決它</b> —— 那只消除了時間差，
/// 判斷仍然在兩個地方。真正的解法是這個檔案：判一次，兩邊都用。
/// </para>
///
/// <para>
/// ⚠️ 這是<b>內容的判斷</b>，不是版面的判斷 —— 「這一頁有沒有實質內容」跟它長什麼樣子無關，
/// 所以它屬於 API，而不是前台。前台只負責讀 <c>indexable</c> 這個欄位。
/// </para>
///
/// <para>
/// ⚠️ 這**不是** <c>IncludeInSitemap</c> 的替代品。那一欄是編輯的明確意願
/// （「這一頁我不想被收錄」），這裡是「內容還沒寫完所以不該被收錄」。
/// 兩個都要成立才收進 sitemap。
/// </para>
///
/// <para>
/// ⚠️ 但 SEO 區塊的 <c>noIndex</c> **是**在這裡判的（2026-09-17 加）——
/// 它要同時作用在「頁面的 robots meta」與「sitemap 收不收」兩件事上，
/// 而這個函式正是那兩件事唯一的共同入口。
/// </para>
/// </summary>
public static class Indexability
{
    /// <summary>
    /// 依內容型別判斷。<paramref name="snapshot"/> 是已核准版本的快照。
    /// </summary>
    public static bool IsIndexable(byte contentType, JsonObject snapshot)
    {
        // 🔴 **編輯的明確意願優先於內容判斷。** SEO 區塊的 noIndex 勾起來就是不收錄，
        //    不管內容寫得多完整。
        //    ⚠️ 這一段放在這裡（而不是只放在前台）是刻意的：這個函式同時決定
        //    「頁面輸出不輸出 noindex」與「收不收進 sitemap」。只改前台的話，
        //    sitemap 照樣會把那一頁送出去 —— 正是 2026-09-15 那個坑
        //    （sitemap 收了 29 個 noindex 網址）的形狀。
        //    ⚠️ 2026-09-17 之前 `SeoMeta.NoIndex` 這一欄**全專案沒有任何人讀**：
        //    後台勾得起來、存得進去，但前台與 sitemap 都當它不存在。
        if (IsNoIndexed(snapshot)) return false;

        var fields = snapshot["fields"] as JsonObject;

        return (ContentType)contentType switch
        {
            // 療程：**任何一區有內容就收**（Tim 定案 2026-11-13：「可以 index 了」）。
            // 原本要頂層摘要 ＋ 規格數據列都有才算數，29 筆裡只有 1 筆通過；
            // 同日前台改成「有填的區塊就顯示」之後，那 28 頁已經是有適應症、儀器資訊的實頁。
            // ⚠️ 與前台 `data/treatments.ts` 的 `hasFullContent` 同一條（它決定要不要輸出
            //    MedicalProcedure）：下面這八個欄位任何一個有東西。改一邊要改另一邊。
            // ⚠️ 只有名稱與分類的空殼仍然不收 —— 那一頁前台顯示的是「內容建置中」。
            ContentType.Treatment => HasTreatmentContent(fields),

            // 頁面：內文區塊裡有 `sections` 這個鍵、但它是空的 → 只有骨架。
            // ⚠️ 對應的是法務三頁（服務條款、隱私權、醫療免責聲明）——
            //    條文未提供時前台就只渲染骨架，那種薄內容頁不該吃索引預算。
            // ⚠️ 沒有 `sections` 這個鍵的頁面（品牌理念、長版故事）不受影響。
            ContentType.Page => !HasEmptySections(fields?["bodyBlocks"]),

            _ => true,
        };
    }

    /// <summary>
    /// 「這一筆要不要進站內 AI 問答的語料」（CLAUDE.md 決策 28）。
    ///
    /// <para>
    /// 🔴 <b>刻意比 <see cref="IsIndexable"/> 寬，不要改成呼叫它。</b> 那一支問的是
    /// 「內容寫完了沒，值不值得讓搜尋引擎收錄」—— 療程要有簡述與事實一覽才算數，
    /// 28 項裡只有 1 項通過。AI 問的是「站上有沒有這份資料」：青萃光療程沒有簡述，
    /// 卻有三段適應症與許可證字號，而 2026-10-02 問「青萃光」時 AI 因此只剩文章可用
    /// （Tim 定案：「以目前有什麼資料就要進 AI，否則上線之後也要等來等去」）。
    /// </para>
    /// <para>
    /// ⚠️ 「有沒有文字」不必在這裡判 —— 切不出文字的內容 <c>AiChunker</c> 自然回 0 塊。
    /// 這裡只留兩條<b>不是內容多寡</b>的排除：
    /// 編輯明確勾了 <c>noIndex</c>（意願優先，同 <see cref="IsIndexable"/>），
    /// 以及只有骨架的法務頁（它的區塊裡有標題字串，切得出塊，但那些字不是條文）。
    /// </para>
    /// </summary>
    public static bool IsAiEligible(byte contentType, JsonObject snapshot)
    {
        if (IsNoIndexed(snapshot)) return false;

        return (ContentType)contentType != ContentType.Page
            || !HasEmptySections((snapshot["fields"] as JsonObject)?["bodyBlocks"]);
    }

    private static bool IsNoIndexed(JsonObject snapshot) =>
        snapshot["seo"] is JsonObject seo
        && seo["noIndex"] is JsonNode noIndex
        && noIndex.GetValueKind() == JsonValueKind.True;

    /// <summary>區塊欄位在快照裡是**一個 JSON 字串**（API 存的是 GetRawText()），不是物件。</summary>
    private static JsonNode? ParseBlocks(JsonNode? value)
    {
        if (value is null || value.GetValueKind() == JsonValueKind.Null) return null;
        if (value.GetValueKind() != JsonValueKind.String) return value;

        try { return JsonNode.Parse(value.GetValue<string>()); }
        catch (JsonException) { return null; }
    }

    private static bool HasItems(JsonNode? value)
    {
        var parsed = ParseBlocks(value);
        return parsed is JsonArray array && array.Count > 0;
    }

    /// <summary>療程頁的內容區塊有沒有任何一區有東西（圖庫與關聯不算，它們不是這一頁自己的說明）。</summary>
    private static bool HasTreatmentContent(JsonObject? fields)
    {
        if (fields is null) return false;
        return HasItems(fields["facts"])
            || HasItems(fields["steps"])
            || HasItems(fields["aftercare"])
            || HasItems(fields["deviceInfo"])
            // 許可證字號 2026-11-27 由 deviceInfo 的一列獨立出來；只有字號的療程（正式站 26 筆）
            // 原本靠 deviceInfo 那一列過關，少了這一行，重新發布之後就整批掉出 sitemap。
            || HasText(fields["licenseNo"])
            || HasItems(fields["mechanismBlocks"])
            || HasItemsIn(fields["indications"], "items")
            || HasItemsIn(fields["contraindications"], "items")
            || HasItemsIn(fields["mechanism"], "paragraphs");
    }

    private static bool HasText(JsonNode? value) =>
        value is JsonValue v && v.TryGetValue<string>(out var text) && !string.IsNullOrWhiteSpace(text);

    private static bool HasItemsIn(JsonNode? value, string key) =>
        ParseBlocks(value) is JsonObject obj && obj[key] is JsonArray array && array.Count > 0;

    private static bool HasEmptySections(JsonNode? bodyBlocks)
    {
        var parsed = ParseBlocks(bodyBlocks);
        if (parsed is not JsonObject obj || !obj.TryGetPropertyValue("sections", out var sections)) return false;
        return sections is not JsonArray array || array.Count == 0;
    }
}
