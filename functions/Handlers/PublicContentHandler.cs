using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Skin20.Api.Common;
using Skin20.Api.Models.Entities;
using Skin20.Api.Services.Dapper;

namespace Skin20.Api.Handlers;

/// <summary>
/// 前台（SSR）的內容讀取端點。
///
/// <para>
/// 🔴 <b>2026-09-15 新增。</b> 前台改成執行期算繪之前，這些資料是建置期由
/// <c>tools/content-export</c> 直接讀資料庫烤成 <c>apps/web/content/*.json</c> 的；
/// 改成即時算繪之後，同一批資料必須能在請求當下拿得到。
/// </para>
///
/// <para>
/// ⚠️ <b>回傳的是版本快照本身，不另外定義一組公開 DTO。</b> 這是刻意的：
/// <c>tools/content-export</c> 產出的形狀就是前台 <c>app/data/_content.ts</c> 的契約
/// （<c>ContentRecord</c>），2397 行的形狀轉接層是對著它寫的。再定義一份 DTO 等於
/// 把同一個形狀維護兩次，而且兩邊分岔時不會有任何錯誤訊息。
/// ⚠️ 這**不是**在外洩內部格式 —— 那份快照今天就已經整包內聯進靜態產物、
/// 隨每一頁送到瀏覽器，公開端點沒有多暴露任何東西。
/// </para>
///
/// <para>
/// ⚠️ 分層鐵律（docs/11 §2）：Handler 內禁止直接寫 SQL，讀走 Dapper ReadService；
/// 授權集中在 <c>AppRouter</c>，這裡不重複檢查。
/// </para>
/// </summary>
public sealed class PublicContentHandler(
    IPublicContentReadService content,
    IHttpContextAccessor httpContextAccessor)
{
    /// <summary>文章列表的預設每頁筆數。與前台的分頁一致（每頁 12 篇）。</summary>
    private const int DefaultPageSize = 12;
    private const int MaxPageSize = 100;

    /// <summary>一次最多取幾筆。⚠️ 夾住上限，否則 <c>?ids=</c> 就是一個公開的
    /// 「把整個資料庫拉出來」開關。</summary>
    private const int MaxBatchIds = 100;

    /// <summary>
    /// 列表回應要剝掉內文的單元。
    ///
    /// <para>
    /// 🔴 文章有 1100 篇、內文合計 8.4 MB —— 列表帶上 <c>bodyBlocks</c> 等於每次翻頁
    /// 都把整個語料庫傳一次。建置期的匯出工具早就在做同一件事
    /// （<c>tools/content-export/Program.cs</c> 把內文拆成 article-bodies/{slug}.json）。
    /// </para>
    ///
    /// <para>
    /// 🔴 <b>只有文章，不要順手把頁面也剝掉。</b> 頁面同樣有 <c>bodyBlocks</c>，
    /// 但只有 6 筆、而且前台的 <c>/about/</c>、法務三頁是**直接吃列表**的 ——
    /// 一起剝掉的話那幾頁會變成「有標題、沒有內文」，而且不會有任何錯誤。
    /// ⚠️ 2026-09-15 真的寫錯過一次，靠「API 回應 vs 匯出產物逐筆比對」抓到，
    /// 6 筆頁面的內文整個消失。<b>加新單元時先想清楚它的內文誰在吃。</b>
    /// </para>
    /// </summary>
    private static readonly HashSet<ContentType> StripBodyInList = [ContentType.Article];

    private static readonly Dictionary<string, ContentType> UnitTypes = new()
    {
        [UnitCodes.Treatment] = ContentType.Treatment,
        [UnitCodes.Doctor] = ContentType.Doctor,
        [UnitCodes.Concern] = ContentType.Concern,
        [UnitCodes.Article] = ContentType.Article,
        [UnitCodes.Case] = ContentType.Case,
        [UnitCodes.Faq] = ContentType.Faq,
        [UnitCodes.Clinic] = ContentType.Clinic,
        [UnitCodes.Page] = ContentType.Page,
        [UnitCodes.Term] = ContentType.Term,
    };

    /// <summary>
    /// <c>GET /{unit}</c>：某個單元的全部可見內容（不含內文）。
    /// <para>⚠️ 文章一律分頁 —— 1100 筆一次送出沒有任何呼叫端需要。</para>
    /// </summary>
    public async Task<IActionResult> ListAsync(HttpRequest req, string unit)
    {
        var type = ResolveUnit(unit);

        if (type == ContentType.Article)
        {
            var (page, pageSize) = ReadPaging(req);
            var authorDoctorId = int.TryParse(req.Query["authorDoctorId"], out var a) && a > 0 ? a : (int?)null;
            // ⚠️ 只認得 `sort=latest` 這一個值，其餘一律退回預設排序 ——
            //    排序子句會拼進 SQL，不可以讓呼叫端決定欄位名。
            var latestFirst = req.Query["sort"].ToString() == "latest";
            var categoryTermId = int.TryParse(req.Query["categoryTermId"], out var c) && c > 0 ? c : (int?)null;
            var tagTermId = int.TryParse(req.Query["tagTermId"], out var t) && t > 0 ? t : (int?)null;
            var (items, total) = await content.PageAsync(
                (byte)type, page, pageSize, authorDoctorId, latestFirst, categoryTermId, tagTermId);
            var shaped = await ShapeAsync(items, stripHeavy: true);

            CacheControl.Public(httpContextAccessor.HttpContext?.Response);
            return new OkObjectResult(ApiResponse.Ok(new
            {
                items = shaped,
                page,
                pageSize,
                totalCount = total,
            }));
        }

        var rows = await content.ListAsync((byte)type);
        var list = await ShapeAsync(rows, stripHeavy: true);

        // `GET /term?termType=1,2,3`：只要分類、不要 393 筆標籤（2026-10-02）。
        // ⚠️ 前台把 SSR 的取值結果放進 hydration payload，而幾乎每一頁都要查分類 ——
        //    整包 406 筆送下去，首頁 payload 光這一支就 gzip 11 KB，大多數頁面一筆標籤都用不到。
        // ⚠️ 在塑形之後篩：termType 在 fields 裡，與讀取路徑無關，也不必動 SQL。
        //    沒帶或解析不出任何合法值＝不篩，與舊行為相同。
        if (type == ContentType.Term && ParseTermTypes(req.Query["termType"]) is { Count: > 0 } termTypes)
        {
            list = list
                .Where(o => o["fields"]?["termType"]?.GetValueKind() == JsonValueKind.Number
                    && termTypes.Contains(o["fields"]!["termType"]!.GetValue<int>()))
                .ToList();
        }

        CacheControl.Public(httpContextAccessor.HttpContext?.Response);
        return new OkObjectResult(ApiResponse.Ok(list));
    }

    /// <summary>
    /// <c>GET /content?path=/blog/xxx/</c>：依網址取單筆（含內文）。
    /// <para>前台的路由就是網址，所以內頁用這一支最直接，不必先知道它屬於哪個單元。</para>
    /// </summary>
    public async Task<IActionResult> GetByPathAsync(HttpRequest req)
    {
        var path = req.Query["path"].ToString();
        if (string.IsNullOrWhiteSpace(path))
            throw AppException.BadRequest(ErrorCodes.ValidationFormat, "缺少 path 參數。");

        // ⚠️ 正規化成「前後都有斜線」——資料庫的 UrlPath 一律是那個形狀，
        //    少一個尾斜線就查不到，而且回的是 404、看起來像內容不存在。
        if (!path.StartsWith('/')) path = '/' + path;
        if (!path.EndsWith('/')) path += '/';

        var row = await content.GetByPathAsync(path)
            ?? throw AppException.NotFound($"內容 {path}");

        var shaped = await ShapeAsync([row], stripHeavy: false);

        CacheControl.Public(httpContextAccessor.HttpContext?.Response);
        return new OkObjectResult(ApiResponse.Ok(shaped[0]));
    }

    /// <summary>
    /// <c>GET /content/batch?ids=1,2,3</c>：依 id 批次取（含內文）。
    ///
    /// <para>
    /// 🔴 給「關聯目標需要的欄位不只標題」的情況用：療程卡片要顯示關聯文章的封面與
    /// 日期，而 <c>relations[]</c> 只帶 slug／title／urlPath。文章 1100 筆，
    /// 不可能為了 11 筆關聯把整批載回來。
    /// </para>
    ///
    /// <para>
    /// ⚠️ 找不到的 id **靜默略過**，不回 404 —— 一批裡混到一個已下架的內容是正常的，
    /// 呼叫端本來就要處理「關聯指向草稿」的情況（前台會渲染成純文字而不是連結）。
    /// </para>
    /// </summary>
    public async Task<IActionResult> BatchAsync(HttpRequest req)
    {
        var raw = req.Query["ids"].ToString();
        var ids = raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(v => int.TryParse(v, out var id) ? id : 0)
            .Where(id => id > 0)
            .Distinct()
            .Take(MaxBatchIds)
            .ToArray();

        var rows = await content.GetByIdsAsync(ids);
        var shaped = await ShapeAsync(rows, stripHeavy: false);

        CacheControl.Public(httpContextAccessor.HttpContext?.Response);
        return new OkObjectResult(ApiResponse.Ok(shaped));
    }

    /// <summary>
    /// <c>GET /article/popular-tags?limit=12</c>：側欄「熱門標籤」。
    /// <para>⚠️ 依實際引用篇數排，**在 SQL 層算**。前台原本是把全部文章讀進來自己統計，
    /// 那在建置期可以，執行期等於為了 12 個標籤傳 2.3 MB。</para>
    /// </summary>
    public async Task<IActionResult> PopularTagsAsync(HttpRequest req)
    {
        var limit = int.TryParse(req.Query["limit"], out var n) && n is > 0 and <= 50 ? n : 12;
        var tags = await content.GetPopularTagsAsync(limit);

        CacheControl.Public(httpContextAccessor.HttpContext?.Response, 900);
        return new OkObjectResult(ApiResponse.Ok(tags));
    }

    /// <summary>
    /// <c>GET /home</c>：首頁的七個版位。
    ///
    /// <para>
    /// 🔴 讀的是「首頁那筆 Page **已核准版本**的快照」，不是 <c>HomeSections</c> 即時表
    /// —— 理由見 <c>IPublicContentReadService.GetHomeSnapshotAsync</c>。
    /// </para>
    ///
    /// <para>
    /// 🔴 <b>八大專科入口、醫師與據點三個版位不吃快照裡的名單，改成自動列出整個單元</b>
    /// （2026-09-18，決策 30；八大專科入口 2026-10-01 加入；<see cref="AutoSections"/>）。名單與順序都跟著單元走。
    /// </para>
    ///
    /// <para>
    /// ⚠️ <b>其餘版位「引用了哪幾筆」來自快照，網址用現在的值、標題用已發布的快照。</b>
    /// 網址改了要跟著走（否則首頁會連到舊網址），而標題是內容性欄位 ——
    /// 用 <c>ContentItems.Title</c> 等於「在後台改了標題、還沒發布，首頁卡片當場就換掉」
    /// （決策 14 的同一條，選單 2026-09-18 才修過一次）。
    /// </para>
    ///
    /// <para>
    /// ⚠️ <b>只輸出前台看得到的引用。</b> 版位勾了一筆草稿時，不該渲染出一個連到 404 的卡片。
    /// </para>
    /// </summary>
    public async Task<IActionResult> HomeAsync(HttpRequest req)
    {
        var snapshotJson = await content.GetHomeSnapshotAsync();
        var sections = ReadHomeSections(snapshotJson);

        // 手挑的版位：快照裡的那份名單。⚠️ 自動版位的 id 不要一起撈 —— 它們的名單
        //    根本不看快照，撈了只是白跑一趟（而且快照那份遲早會過期）。
        var referencedIds = sections
            .Where(s => !AutoSections.ContainsKey(s.SectionKey))
            .SelectMany(s => s.ItemIds)
            .Distinct()
            .ToArray();
        var referenced = (await content.GetRelationTargetsAsync(referencedIds))
            .ToDictionary(t => t.Id);

        // 自動版位：整個單元，依單元自己的 SortOrder。⚠️ 只有真的有自動版位時才查。
        var autoTypes = sections
            .Select(s => AutoSections.TryGetValue(s.SectionKey, out var t) ? (byte)t : (byte)0)
            .Where(t => t != 0)
            .Distinct()
            .ToArray();
        var autoItems = autoTypes.Length == 0
            ? []
            : (await content.GetHomeAutoItemsAsync(autoTypes))
                .GroupBy(r => r.ContentType)
                .ToDictionary(g => g.Key, g => g.ToList());

        var result = new JsonArray();
        foreach (var section in sections)
        {
            var items = new JsonArray();
            var sortOrder = 0;

            if (AutoSections.TryGetValue(section.SectionKey, out var autoType))
            {
                foreach (var row in autoItems.GetValueOrDefault((byte)autoType, []))
                {
                    items.Add(new JsonObject
                    {
                        ["contentItemId"] = row.Id,
                        ["contentType"] = row.ContentType,
                        ["slug"] = row.Slug,
                        ["urlPath"] = row.UrlPath,
                        ["title"] = row.Title,
                        ["sortOrder"] = sortOrder++,
                    });
                }
            }
            else
            {
                foreach (var id in section.ItemIds)
                {
                    if (!referenced.TryGetValue(id, out var item) || !item.IsVisible) continue;
                    items.Add(new JsonObject
                    {
                        ["contentItemId"] = item.Id,
                        ["contentType"] = item.ContentType,
                        ["slug"] = item.Slug,
                        ["urlPath"] = item.UrlPath,
                        // ⚠️ 快照的標題優先，即時值只是快照壞掉時的保底（同 MenuAsync／ShapeAsync）。
                        ["title"] = string.IsNullOrWhiteSpace(item.SnapshotTitle) ? item.Title : item.SnapshotTitle,
                        ["sortOrder"] = sortOrder++,
                    });
                }
            }

            result.Add(new JsonObject
            {
                ["sectionKey"] = section.SectionKey,
                ["title"] = section.Title,
                ["subtitle"] = section.Subtitle,
                ["isEnabled"] = section.IsEnabled,
                ["sortOrder"] = section.SortOrder,
                // 版位設定在快照裡是 JSON 字串，這裡解析成物件 —— 前端不必再 parse 一次。
                ["settings"] = string.IsNullOrWhiteSpace(section.Settings)
                    ? null
                    : JsonNode.Parse(section.Settings),
                ["items"] = items,
            });
        }

        CacheControl.Public(httpContextAccessor.HttpContext?.Response);
        return new OkObjectResult(ApiResponse.Ok(result));
    }

    /// <summary>
    /// <c>GET /menu</c>：導覽選單與頁尾（docs/08 §G-3）。
    ///
    /// <para>⚠️ <c>linkKind=1</c>（指向內容）的網址由 <c>ContentItems.UrlPath</c> 決定，
    /// <b>不在選單裡另存一份</b> —— 內容改網址時選單要跟著走。</para>
    ///
    /// <para>
    /// 🔴 <b>2026-09-18 起選單不再是第二份資料。</b> 兩件事在這裡發生：
    /// ① <c>label</c> 留空時用被指到那筆內容的標題；
    /// ② <c>autoChildren</c> 不是 0 的節點，子項目改成算繪當下取該單元的全部項目
    /// （名稱、網址、順序都跟著單元走，<b>自存的子項目一律忽略</b>）。
    /// 在那之前 48 個節點全是手打副本，正式站因此出現過同一個分類在選單叫「醫美保養」、
    /// 在「分類與標籤」叫「膚質改善」，而兩邊的順序也各是一份。
    /// </para>
    ///
    /// <para>⚠️ 自動子項目<b>沒有</b> <c>relAttr</c>／<c>openInNewTab</c>：它們都是站內網址。</para>
    /// </summary>
    public async Task<IActionResult> MenuAsync(HttpRequest req)
    {
        var rows = await content.GetMenuItemsAsync();

        var targetIds = rows.Where(r => r.ContentItemId is not null)
            .Select(r => r.ContentItemId!.Value).Distinct().ToArray();
        var targets = (await content.GetRelationTargetsAsync(targetIds)).ToDictionary(t => t.Id);

        // ⚠️ 只有真的有節點在用時才去查 —— 全部改回手動維護時不該多一次往返。
        var autoChildren = rows.Any(m => m.AutoChildren != 0)
            ? (await content.GetMenuAutoChildrenAsync()).GroupBy(c => c.Source)
                .ToDictionary(g => g.Key, g => g.ToList())
            : [];

        JsonArray AutoBuild(byte source) =>
            new(autoChildren.GetValueOrDefault(source, [])
                .Select(c => (JsonNode)new JsonObject
                {
                    ["label"] = c.Title,
                    ["linkKind"] = (byte)MenuLinkKind.ContentItem,
                    ["url"] = c.UrlPath,
                    ["external"] = false,
                    ["relAttr"] = null,
                    ["openInNewTab"] = false,
                    ["children"] = new JsonArray(),
                })
                .ToArray());

        JsonArray Build(string menuKey, int? parentId) =>
            new(rows.Where(m => m.MenuKey == menuKey && m.ParentId == parentId)
                .Select(m =>
                {
                    var target = targets.GetValueOrDefault(m.ContentItemId ?? 0);
                    return (JsonNode)new JsonObject
                    {
                        // 留空＝跟著內容的標題走。⚠️ 退路是空字串而不是省略這個鍵：
                        //    前台 `toNavItem` 直接讀 label，少了鍵會渲染成 undefined。
                        // ⚠️ 快照的標題優先，即時值只是快照壞掉時的保底（同 ShapeAsync 的規則）。
                        ["label"] = string.IsNullOrWhiteSpace(m.Label)
                            ? (string.IsNullOrWhiteSpace(target?.SnapshotTitle) ? target?.Title : target.SnapshotTitle) ?? string.Empty
                            : m.Label,
                        ["linkKind"] = m.LinkKind,
                        ["url"] = m.Url ?? target?.UrlPath,
                        ["external"] = m.LinkKind == 3,
                        ["relAttr"] = m.RelAttr,
                        ["openInNewTab"] = m.OpenInNewTab,
                        ["children"] = m.AutoChildren != 0 ? AutoBuild(m.AutoChildren) : Build(menuKey, m.Id),
                    };
                })
                .ToArray());

        CacheControl.Public(httpContextAccessor.HttpContext?.Response);
        return new OkObjectResult(ApiResponse.Ok(new JsonObject
        {
            ["main"] = Build("main", null),
            ["footer"] = Build("footer", null),
        }));
    }

    /// <summary>
    /// 「自動列出全部」的版位 → 它列的單元（2026-09-18，決策 30）。
    ///
    /// <para>
    /// 🔴 <b>這兩個版位在後台不再逐筆挑選。</b> 正式資料裡它們挑的本來就是整個單元
    /// （醫師 14/14、據點 2/2）—— 那不是策展，是同一批內容的<b>第二份順序</b>：
    /// 在「內容 → 醫師」拖一次，首頁不會跟，而且兩邊都沒有任何徵兆
    /// （選單 2026-09-18 才因為同一個形狀分岔過，症狀是名稱不一致）。
    /// </para>
    ///
    /// <para>
    /// ⚠️ <b>精選療程（4/28）與最新文章（4/1100）不在這裡</b>，它們是真的挑選 ——
    /// 順序自己一份是對的。<b>品牌理念摘要也不在</b>：它指向 <c>Page</c>，
    /// 「自動列出全部頁面」沒有意義。
    /// </para>
    ///
    /// <para>
    /// ⚠️ 自動版位的成員與順序是<b>即時值</b>，所以內容清單拖完立刻生效、
    /// 不必再回首頁按一次發布（與選單的自動子項目一致）。
    /// 版位自己的<c>快照名單</c>仍原樣留在資料庫裡，切回手挑時還在。
    /// </para>
    ///
    /// <para>
    /// 🔴 <b>八大專科入口（<c>specialties</c>）2026-10-01 也改成自動列出全部困擾。</b>
    /// 在此之前它讀的是版位 <c>settings</c> 裡手打的八列（標題＋slug＋網址＋圖示），
    /// 而那八列就是全部 8 個困擾、順序也一樣 —— 等於困擾在資料庫裡有<b>第二份</b>
    /// 名稱、網址與順序，後台還改不到（決策 23 那一句「要增刪請洽工程端」）。
    /// 圖示是版面素材（決策 14），前台用 <c>concernIconFor()</c> 依 slug 對照，
    /// 與困擾總覽頁同一份。⚠️ 那份 <c>settings</c> 不刪（理由同上：切回來時還在）。
    /// </para>
    /// </summary>
    private static readonly Dictionary<string, ContentType> AutoSections = new()
    {
        ["specialties"] = ContentType.Concern,
        ["doctors"] = ContentType.Doctor,
        ["clinics"] = ContentType.Clinic,
    };

    /// <summary>從首頁快照裡讀出版位。快照沒有 <c>homeSections</c> 時回空清單。</summary>
    private static List<HomeSectionShape> ReadHomeSections(string? snapshotJson)
    {
        var rows = new List<HomeSectionShape>();
        if (string.IsNullOrWhiteSpace(snapshotJson)) return rows;

        if (JsonNode.Parse(snapshotJson) is not JsonObject root
            || root["homeSections"] is not JsonArray sections)
        {
            return rows;
        }

        foreach (var section in sections.OfType<JsonObject>())
        {
            var itemIds = (section["items"] as JsonArray ?? [])
                .OfType<JsonObject>()
                .Select(i => i["contentItemId"]?.GetValue<int>())
                .Where(id => id is not null)
                .Select(id => id!.Value)
                .ToList();

            rows.Add(new HomeSectionShape(
                section["sectionKey"]?.GetValue<string>() ?? string.Empty,
                section["title"]?.GetValue<string>(),
                section["subtitle"]?.GetValue<string>(),
                section["isEnabled"]?.GetValue<bool>() ?? true,
                section["sortOrder"]?.GetValue<int>() ?? 0,
                section["settings"]?.GetValue<string>(),
                itemIds));
        }

        return rows;
    }

    private sealed record HomeSectionShape(
        string SectionKey, string? Title, string? Subtitle, bool IsEnabled,
        int SortOrder, string? Settings, List<int> ItemIds);

    // ════════════════════════════════════════════════════════════════════
    // 組形狀
    // ════════════════════════════════════════════════════════════════════

    /// <summary>
    /// 把資料列組成前台要的 <c>ContentRecord</c>。
    /// <para>
    /// ⚠️ 欄位的覆寫順序與 <c>tools/content-export/Program.cs</c> 一致：
    /// 快照裡也有 slug／title 這些欄位，但**以 <c>ContentItems</c> 上的現值為準** ——
    /// 改了網址卻沒重新發布時，快照裡是舊網址，照快照走會產生連不到的連結。
    /// </para>
    /// </summary>
    private async Task<List<JsonObject>> ShapeAsync(
        IReadOnlyList<PublicContentRow> rows, bool stripHeavy)
    {
        var result = new List<JsonObject>(rows.Count);
        var relationTargetIds = new HashSet<int>();

        foreach (var row in rows)
        {
            if (JsonNode.Parse(row.Snapshot) is not JsonObject snapshot) continue;

            // 🔴 **哪些欄位可以用即時值蓋掉快照，是有規則的，不要憑感覺加。**
            //    規則：**結構性的欄位用即時值，內容性的欄位用已核准快照。**
            //    ⚠️ 這份清單刻意與 `tools/content-export` 的 SELECT 覆寫一致
            //    （urlPath／sortOrder／includeInSitemap／updatedAt）——
            //    那是搬遷時用 golden-diff 驗過的行為。
            snapshot["id"] = row.Id;
            snapshot["contentType"] = row.ContentType;

            // 結構性：網址必須與路由實際提供的一致，否則站內連結會指到不存在的頁。
            // slug 一併用即時值 —— urlPath 是由它推導的，兩者分家會產出自相矛盾的資料。
            snapshot["slug"] = row.Slug;
            snapshot["urlPath"] = row.UrlPath;

            snapshot["sortOrder"] = row.SortOrder;
            snapshot["includeInSitemap"] = row.IncludeInSitemap;
            snapshot["updatedAt"] = row.UpdatedAt.ToString("s");

            // 🔴 **標題一定要用已核准快照的，不可以用 ContentItems.Title。**
            //    後者是**工作副本** —— 編輯在後台改了標題、還沒送審，蓋上去就等於
            //    「未核准的編輯直接上線」（CLAUDE.md 決策 14 明列的兩種災難之一）。
            //    ⚠️ 2026-09-16 實際踩過並修正：我在 SSR 改版時多寫了一行
            //    `snapshot["title"] = row.Title`，而它有一個乾淨的反證 ——
            //    migration `RenameMakeupStylePageTitle`（09-14）只改了
            //    `ContentItems.Title`，靜態版線上到 09-15 覆核時仍顯示舊標題（正確），
            //    SSR 版卻在沒有任何人重新發布的情況下換成了新標題（錯誤）。
            //    ⚠️ 只有快照真的沒有標題時才退回即時值，那是資料壞掉的保底，不是常態。
            if (snapshot["title"] is null || string.IsNullOrEmpty(snapshot["title"]!.GetValue<string>()))
                snapshot["title"] = row.Title;

            // 「內容夠不夠實在，值得被索引嗎」。⚠️ 判斷只有一份（Common/Indexability.cs）——
            //    前台的 noIndex 與 sitemap 的收錄範圍都讀這一個值，不各判一次。
            snapshot["indexable"] = Indexability.IsIndexable(row.ContentType, snapshot);

            if (stripHeavy
                && StripBodyInList.Contains((ContentType)row.ContentType)
                && snapshot["fields"] is JsonObject fields
                && fields.ContainsKey("bodyBlocks"))
            {
                fields["bodyBlocks"] = null;
            }

            if (snapshot["relations"] is JsonArray relations)
                foreach (var relation in relations.OfType<JsonObject>())
                    if (relation["toContentItemId"]?.GetValue<int>() is int toId)
                        relationTargetIds.Add(toId);

            result.Add(snapshot);
        }

        if (relationTargetIds.Count == 0) return result;

        // 關聯目標的顯示欄位。⚠️ 連未發布的也撈 —— 分得出「指向草稿」與「指向不存在」，
        //    前者照樣輸出、由前端決定要不要渲染成連結（遷移期間 27 項療程還是草稿，
        //    靜默丟掉會讓困擾頁的建議療程整段消失）。
        var targets = (await content.GetRelationTargetsAsync(relationTargetIds))
            .ToDictionary(t => t.Id);

        foreach (var snapshot in result)
        {
            if (snapshot["relations"] is not JsonArray relations) continue;
            foreach (var relation in relations.OfType<JsonObject>())
            {
                var toId = relation["toContentItemId"]?.GetValue<int>();
                if (toId is null || !targets.TryGetValue(toId.Value, out var target)) continue;

                relation["toSlug"] = target.Slug;
                relation["toUrlPath"] = target.UrlPath;
                // ⚠️ 標題用已發布的快照，即時值只是保底 —— 關聯卡片（困擾頁的建議療程、
                //    療程頁的相關文章）與首頁、選單同一條規則（決策 14／30）。
                relation["toTitle"] = string.IsNullOrWhiteSpace(target.SnapshotTitle)
                    ? target.Title
                    : target.SnapshotTitle;
                // ⚠️「已發布」的意思是**前台看得到**，不是 Status=3。工作副本回到草稿的
                //    頁面仍然在線上（看的是已核准的那一版，docs/11 §6.4）。
                relation["toIsPublished"] = target.IsVisible;
            }
        }

        return result;
    }

    private static ContentType ResolveUnit(string unit) =>
        UnitTypes.TryGetValue(unit, out var type)
            ? type
            : throw AppException.NotFound($"內容單元 {unit}");

    /// <summary>
    /// <c>termType=1,2,3</c> → {1,2,3}。非數字或超出 byte 範圍的片段略過；全部不合法＝空集合（不篩）。
    /// </summary>
    internal static HashSet<int> ParseTermTypes(string? raw)
    {
        var result = new HashSet<int>();
        if (string.IsNullOrWhiteSpace(raw)) return result;
        foreach (var part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (int.TryParse(part, out var v) && v is > 0 and <= byte.MaxValue) result.Add(v);
        }
        return result;
    }

    private static (int Page, int PageSize) ReadPaging(HttpRequest req)
    {
        // ⚠️ 頁碼也要夾：`page=2147483647` 會讓 (page-1)*pageSize 溢位成負數，SQL 回 500。
        var page = int.TryParse(req.Query["page"], out var p) && p > 0 ? Math.Min(p, 100_000) : 1;
        var size = int.TryParse(req.Query["pageSize"], out var s) && s > 0 ? s : DefaultPageSize;
        // ⚠️ 上限要夾住 —— 少了它，`?pageSize=99999` 就是一個任何人都打得到的
        //    「把整個資料庫拉出來」開關。
        return (page, Math.Min(size, MaxPageSize));
    }
}
