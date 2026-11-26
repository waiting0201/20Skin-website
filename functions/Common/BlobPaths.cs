using System.Text.RegularExpressions;

namespace Skin20.Api.Common;

/// <summary>
/// 公開容器裡 blob 名稱的兩種合法形狀（2026-11-26 上線前稽核補上）。
/// <para>
/// 🔴 在此之前 <c>blobPath</c> 一律照用戶端送來的值使用：
/// <c>POST /admin/upload/commit</c> 收任何路徑（會讀回、複製、再<b>刪掉來源</b>），
/// 內容欄位裡的 <c>blobPath</c> 在換圖清檔時也照刪 —— 任何能上傳或編輯內容的帳號，
/// 都能把一張正在線上的圖（路徑看公開網址就知道）搬走或刪掉。
/// </para>
/// </summary>
public static partial class BlobPaths
{
    /// <summary>SAS 簽發的暫存檔：<c>incoming/{32hex}.{ext}</c>（見 <c>BlobStorageService.CreateUploadSasAsync</c>）。</summary>
    public static bool IsIncoming(string? blobPath)
        => blobPath is not null && IncomingRegex().IsMatch(blobPath);

    /// <summary>
    /// 正式路徑：<c>{yyyy}/{MM}/{32hex}{ext}</c>，或它的衍生尺寸 <c>….w{寬度}.webp</c>。
    /// 上傳 commit、<c>tools/content-import</c> 與 <c>tools/legacy-import</c> 三條路產出的都是這個形狀。
    /// ⚠️ 副檔名放寬到任意 2–5 個小寫英數字：舊站匯入的副檔名取自原網址，不保證只有那四種。
    /// 這裡要擋的是「指到別的資料夾／別的容器」，不是副檔名。
    /// </summary>
    public static bool IsManaged(string? blobPath)
        => blobPath is not null && ManagedRegex().IsMatch(blobPath);

    [GeneratedRegex(@"^incoming/[0-9a-f]{32}\.(jpg|png|gif|webp)$")]
    private static partial Regex IncomingRegex();

    [GeneratedRegex(@"^\d{4}/\d{2}/[0-9a-f]{32}(\.w\d{3,4})?\.[a-z0-9]{2,5}$")]
    private static partial Regex ManagedRegex();
}
