using Microsoft.AspNetCore.Http;

namespace Skin20.Api.Services;

/// <summary>
/// 登入次數限制（docs/11-backend-design.md §5.2、docs/08 §A-3）。
///
/// <para>
/// 🔴 <b>這是後台唯一的硬防線。</b> IP 白名單不做（2026-08-13）、雙因素不做（2026-09-11），
/// 而後台路徑 <c>/admin/</c> 是客戶指定、與舊站相同、公開可猜。
/// </para>
/// <para>
/// ⚠️ <b>只以帳號計數，沒有來源 IP 維度</b>（2026-09-14 院方決定拿掉）。連帶後果要知道：
/// 同一個 IP 輪流試多個帳號（密碼噴灑）這一種，次數限制<b>抓不到</b> ——
/// 擋它的只剩 reCAPTCHA v3，而 v3 是分數制、連不上 Google 時放行（docs/10 §5.1）。
/// </para>
/// <para>
/// ⚠️ <b>狀態存 DB（<c>LoginThrottles</c>），不要用 <c>MemoryCache</c></b> ——
/// Flex Consumption 是多執行個體，記憶體計數形同虛設。
/// </para>
/// <para>⚠️ 這是<b>計數器不是日誌</b>：成功登入即刪除、鎖定到期即歸零，不留歷史。</para>
/// </summary>
public interface IRateLimitService
{
    /// <summary>該帳號超限時丟 <c>AppException.RateLimited</c>。</summary>
    Task EnsureNotLockedAsync(string userName, CancellationToken ct = default);

    /// <summary>
    /// 記該帳號的一次失敗。達門檻即鎖定並<b>即時寄出告警信</b>（不留存紀錄）。
    /// <para>
    /// ⚠️ <paramref name="ipAddress"/> <b>不參與計數</b>（2026-09-14 起），
    /// 只寫進告警信讓收信的人看得到來源。
    /// </para>
    /// </summary>
    Task RecordFailureAsync(string userName, string? ipAddress, CancellationToken ct = default);

    /// <summary>登入成功：清掉該帳號的計數。</summary>
    Task ClearAsync(string userName, CancellationToken ct = default);

    /// <summary>公開寫入端點的頻率限制（<c>/contact</c>、<c>/questions/miss</c>）。</summary>
    Task EnsurePublicQuotaAsync(string bucket, string? ipAddress, CancellationToken ct = default);
}

/// <summary>
/// 通知信（docs/11 §12）。
/// <para>
/// ⚠️ <b>寄信失敗不得讓表單提交失敗</b> —— <c>/contact</c> 是「只寄信不落庫」，
/// 但使用者送出後看到錯誤卻不知道有沒有寄到，比慢一點更糟。失敗只記 log。
/// </para>
/// <para>
/// 🔴 <b>日誌不得寫入表單內容</b>：那批資料刻意不落庫（docs/02 §2 個資責任），
/// 寫進日誌等於繞過該決策。
/// </para>
/// </summary>
public interface IEmailService
{
    Task SendAsync(string to, string subject, string body, CancellationToken ct = default);
}

/// <summary>
/// 機器人驗證。供應商為 <b>reCAPTCHA v3</b>（2026-09-12 定案，docs/10 §5）。
/// <para>
/// ⚠️ <b>介面刻意不帶供應商名稱</b> —— 換成 Turnstile 時只有 <c>BotCheckService</c>
/// 要改，呼叫端一行都不用動。請不要讓 <c>recaptcha</c> 這個字漏到 Handler 或 DTO 裡。
/// </para>
/// <para>
/// 🔴 v3 是<b>分數制</b>：它不會擋下任何人，只回 0.0–1.0。門檻、<c>action</c> 比對、
/// 以及「連不上時怎麼辦」全部是實作的責任 —— 三者的理由見 <c>BotCheckService</c> 的註解。
/// </para>
/// </summary>
public interface IBotCheckService
{
    /// <summary>未通過時丟 <c>AppException</c>（<c>BOT_CHECK_FAILED</c>）。</summary>
    Task EnsureHumanAsync(string? token, string action, CancellationToken ct = default);
}

/// <summary>
/// AI 語料的嵌入（CLAUDE.md 決策 28）。
/// <para>
/// ⚠️ <b>介面刻意不帶供應商名稱</b>，理由與 <see cref="IBotCheckService"/> 逐字相同 ——
/// 請不要讓 <c>gemini</c> 這個字漏到 Handler 或 DTO 裡。
/// </para>
/// <para>
/// 🔴 <b>一塊一個向量。</b> 實作必須把每一段文字包成各自獨立的請求項目 ——
/// 把多段塞進同一個 <c>content</c> 的多個 <c>part</c>，回來的是<b>一個聚合向量</b>，
/// 而且<b>不會報錯</b>。症狀是「索引建完、API 全部 200、檢索結果卻像亂數」。
/// </para>
/// <para>未設定金鑰或服務連不上時丟 <c>AppException</c>（<c>AI_UNAVAILABLE</c>）——
/// 這裡<b>沒有「放行」這個選項</b>，與機器人驗證相反。</para>
/// </summary>
public interface IAiEmbeddingService
{
    /// <summary>向量維度（由設定決定，索引與查詢必須一致）。</summary>
    int Dimensions { get; }

    /// <summary>模型代號，寫進 manifest 供比對 —— 換模型就得整批重建。</summary>
    string ModelId { get; }

    /// <summary>語料端：一次一批，回傳與輸入同順序、已 L2 正規化的向量。</summary>
    Task<IReadOnlyList<float[]>> EmbedDocumentsAsync(IReadOnlyList<string> texts, CancellationToken ct = default);

    /// <summary>查詢端：使用者那一句話。</summary>
    Task<float[]> EmbedQueryAsync(string text, CancellationToken ct = default);
}

/// <summary>
/// AI 生成（CLAUDE.md 決策 28）。介面同樣不帶供應商名稱。
/// <para>
/// 🔴 回答<b>只能</b>來自傳進去的片段（docs/04 §4：「不使用模型的一般知識回答醫療問題」）。
/// 那是 <c>systemInstruction</c> 的責任，寫在實作裡並受驗收題組把關。
/// </para>
/// </summary>
public interface IAiChatService
{
    /// <summary>回傳模型輸出的原始文字（含最後一行的 <c>SOURCES:</c>）。連不上時丟 <c>AI_UNAVAILABLE</c>。</summary>
    Task<string> CompleteAsync(string systemInstruction, string userMessage, CancellationToken ct = default);
}

/// <summary>
/// Blob 儲存（docs/09 §9、docs/11 §9）。
/// <para>
/// ⚠️ 檔案<b>不經過 API 的 request body</b>：後台向這裡取短效寫入 SAS，瀏覽器直傳。
/// SAS 以 <b>Managed Identity 取 user delegation key</b> 簽發，系統內不存放儲存體金鑰。
/// </para>
/// </summary>
public interface IBlobStorageService
{
    /// <summary>短效、write-only、限定單一 blob 名稱。檔名由<b>伺服器決定</b>，不採用前端送來的。</summary>
    Task<(string BlobPath, string UploadUrl, DateTimeOffset ExpiresAt)> CreateUploadSasAsync(
        string containerName, string extension, CancellationToken ct = default);

    /// <summary>
    /// 下載整份 blob 內容，回傳檔頭（供 magic bytes 判定）、位元組數與完整內容的 SHA-256。
    /// <para>
    /// ⚠️ 直傳模式下伺服器端看不到上傳過程，<b>這是唯一能驗證檔案真實型別、量測大小、
    /// 計算雜湊的時機</b>。副檔名與 Content-Type 是使用者說了算，不能當依據（docs/11 §9）。
    /// </para>
    /// <para>找不到指定 blob 時丟 <c>AppException</c>（<c>NOT_FOUND</c>）。</para>
    /// </summary>
    /// <summary>超過 <paramref name="maxBytes"/> 時不下載，回傳的 <c>Content</c> 是空的、<c>ByteSize</c> 是實際大小。</summary>
    Task<BlobInspectionResult> InspectAsync(string containerName, string blobPath, long maxBytes, CancellationToken ct = default);

    /// <summary>
    /// 驗證通過後，把暫存 blob（SAS 簽發時的隨機檔名）搬到以內容雜湊命名的正式路徑，
    /// 並設定長效 <c>Cache-Control</c>（docs/08 §E-1「檔名用內容雜湊」；docs/07 §3：
    /// 架構中沒有 CDN，靠雜湊檔名＋長效快取取代 CDN 的快取失效機制）。回傳最終公開 URL。
    /// </summary>
    Task<string> PromoteAsync(
        string containerName, string tempBlobPath, string finalBlobPath, string contentType,
        CancellationToken ct = default);

    /// <summary>驗證不通過時把已上傳的 blob 刪掉 —— 光是拒絕寫記錄會留下無主檔案。</summary>
    Task DeleteAsync(string containerName, string blobPath, CancellationToken ct = default);

    /// <summary>
    /// 寫入一個 blob（覆寫同名檔），並一併設定 Content-Type 與長效 <c>Cache-Control</c>。
    /// 目前只給衍生尺寸用（<see cref="Skin20.Api.Common.ImageVariants"/>）。
    /// 🔴 <b>失敗會往外丟</b>（不像 <see cref="DeleteAsync"/> 吞掉）：呼叫端要靠它得知「衍生尺寸沒寫齊」。
    /// </summary>
    Task UploadAsync(
        string containerName, string blobPath, byte[] content, string contentType, string cacheControl,
        CancellationToken ct = default);

    /// <summary>
    /// 刪一張<b>圖片</b>：原檔，加上它的四個衍生尺寸（<see cref="Skin20.Api.Common.ImageVariants"/>）。
    /// 🔴 所有「刪圖片」的地方都要走這一支，不要直接 <see cref="DeleteAsync"/> 原檔 ——
    /// 否則衍生檔變成永遠不會被清掉的孤兒（它們沒有任何欄位指著，對帳工具只會當成「原檔孤兒的附屬」）。
    /// 同樣不往外丟例外。
    /// </summary>
    Task DeleteImageAsync(string containerName, string blobPath, CancellationToken ct = default);
}

/// <summary>
/// <see cref="IBlobStorageService.InspectAsync"/> 的結果。<see cref="Head"/> 只是前面一小段
/// 位元組供 magic bytes 判定，不是整份內容；<see cref="Content"/> 才是整份
/// （衍生尺寸要解碼整張圖，不想為此再下載第二次）。
/// </summary>
public sealed record BlobInspectionResult(byte[] Head, long ByteSize, string Sha256Hex, byte[] Content);


/// <summary>
/// 目前登入者。由 <c>AppRouter</c> 驗完 JWT 後寫進 <c>HttpContext.User</c>。
/// <para>
/// ⚠️ <b>身分一律看 <c>sub</c></b> —— <c>NotifyEmail</c> 是選填的，email claim 可能不存在
/// （docs/08 §A-1）。
/// </para>
/// </summary>
public static class RequestContext
{
    public static int UserId(HttpRequest req)
    {
        var raw = req.HttpContext.User.FindFirst(Common.TokenClaims.Subject)?.Value;
        return int.TryParse(raw, out var id)
            ? id
            : throw Common.AppException.Unauthorized("憑證缺少使用者識別。");
    }

    public static bool IsSuperAdmin(HttpRequest req)
        => req.HttpContext.User.FindFirst(Common.TokenClaims.IsSuperAdmin)?.Value == "true";

    public static IReadOnlyList<string> Roles(HttpRequest req)
        => [.. req.HttpContext.User.FindAll(Common.TokenClaims.Roles).Select(c => c.Value)];

    /// <summary>
    /// 來源 IP。Function App 前面有 Azure 的前端，真實位址在 <c>X-Forwarded-For</c> 裡；
    /// 取不到時回 <c>null</c>，由呼叫端決定要不要因此放行（公開端點的頻率限制會略過該次檢查；
    /// 登入的次數限制不受影響 —— 它只看帳號，不看 IP）。
    /// <para>
    /// 🔴 **取最後一段，不是第一段**（2026-11-26 上線前稽核）。Azure 前端是把它看到的連線位址
    /// **附加在尾端**；用戶端自己送的 <c>X-Forwarded-For</c> 會原樣留在前面。取第一段等於讓
    /// 攻擊者自己決定限流鍵 —— 每個請求換一個值就永遠碰不到 <c>/ai/ask</c>、<c>/contact</c> 的門檻，
    /// 也能拿別人的 IP 把別人鎖住。
    /// ⚠️ 若日後在 <c>api.20skin.tw</c> 前面再加一層代理（Cloudflare 之類），最後一段會變成
    /// 那層代理的位址，這裡要改成「從尾端往前數、跳過信任的代理」。
    /// </para>
    /// </summary>
    public static string? IpAddress(HttpRequest req)
    {
        var forwarded = string.Join(',', req.Headers["X-Forwarded-For"].ToArray());
        if (!string.IsNullOrWhiteSpace(forwarded))
        {
            var last = forwarded.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .LastOrDefault();
            var parsed = ParseIp(last);
            if (parsed is not null) return parsed;
        }

        return req.HttpContext.Connection.RemoteIpAddress?.ToString();
    }

    /// <summary>
    /// <c>1.2.3.4</c>、<c>1.2.3.4:56789</c>（Azure 會帶連接埠）、<c>[::1]:443</c>、<c>::1</c> → 正規化的位址字串；
    /// 不是合法位址就回 <c>null</c>（不讓任意字串變成限流鍵）。
    /// </summary>
    internal static string? ParseIp(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var s = raw.Trim();

        if (s.StartsWith('['))
        {
            var close = s.IndexOf(']');
            if (close > 0) s = s[1..close];
        }
        else if (s.Count(c => c == ':') == 1)
        {
            s = s[..s.IndexOf(':')];
        }

        return System.Net.IPAddress.TryParse(s, out var ip) ? ip.ToString() : null;
    }
}
