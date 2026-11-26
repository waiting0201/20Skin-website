using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Skin20.Api.Common;
using Skin20.Api.Models.Dtos;
using Skin20.Api.Services;

namespace Skin20.Api.Handlers;

/// <summary>
/// docs/10 §3.4：上傳。
/// <para>
/// ⚠️ <b>不是媒體庫</b>（2026-09-11 定案）——沒有清單、沒有刪除端點，也沒有 <c>MediaAssets</c> 表。
/// 上傳完成後回傳一組圖片值，由前端塞進內容欄位，隨內容一起存（docs/08 §0 決策五）。
/// 舊檔案的清除是<b>內容存檔時</b>的事，見 <see cref="ContentHandler"/>。
/// </para>
/// <para>
/// ⚠️ 檔案<b>不經過 API 的 request body</b>——瀏覽器直傳 Blob（docs/09 §9）。
/// 直傳模式下伺服器端驗不了 magic bytes，補救在 <see cref="CommitAsync"/> 讀回檔頭驗證，
/// 不通過就把 blob 刪掉（docs/11 §9）。
/// </para>
/// <para>
/// ⚠️ 分層鐵律（docs/11 §2）：Handler 內<b>禁止直接寫 SQL</b>；<b>禁止重複檢查權限碼</b>——
/// 授權集中在 <c>AppRouter</c>。本 Handler 完全不碰資料庫。
/// </para>
/// </summary>
public sealed class UploadHandler(
    IBlobStorageService blobStorage, IConfiguration configuration, ILogger<UploadHandler> logger)
{
    /// <summary>
    /// 公開圖片容器：只放圖片，內容等同對外發佈（docs/11 §9 第 3 條）。
    /// 名稱來自 <c>local.settings.example.json</c> 已建立的設定鍵。
    /// </summary>
    private readonly string publicContainer = configuration["BLOB_PUBLIC_CONTAINER"] ?? "media";

    /// <summary>
    /// 允許的副檔名。
    /// ⚠️ <b>只收圖片</b>：拿掉媒體庫之後，非圖片檔案在後台沒有任何欄位可以承接
    /// （docs/02 §4）。日後要放 PDF 是「內文檔案區塊」這個獨立需求，不是這裡放寬一個副檔名。
    /// </summary>
    private static readonly HashSet<string> AllowedImageExtensions = [".jpg", ".jpeg", ".png", ".gif", ".webp"];

    private const long MaxImageBytes = 10 * 1024 * 1024;

    public async Task<IActionResult> RequestSasAsync(HttpRequest req)
    {
        var dto = await req.ReadFromJsonAsync<UploadSasRequestDto>(req.HttpContext.RequestAborted)
            ?? throw AppException.BadRequest(ErrorCodes.ValidationRequired, "缺少上傳請求內容。");

        if (string.IsNullOrWhiteSpace(dto.FileName))
            throw AppException.BadRequest(ErrorCodes.ValidationRequired, "缺少檔名。");

        var extension = Path.GetExtension(dto.FileName).ToLowerInvariant();
        if (extension == ".jpeg") extension = ".jpg"; // 對齊 MediaSniffer 判定出的副檔名

        if (!AllowedImageExtensions.Contains(extension))
            throw AppException.BadRequest(ErrorCodes.UploadType, "不支援的檔案類型，只能上傳圖片。");

        var (blobPath, uploadUrl, expiresAt) = await blobStorage.CreateUploadSasAsync(
            publicContainer, extension, req.HttpContext.RequestAborted);

        return new OkObjectResult(ApiResponse.Ok(new UploadSasResponseDto(blobPath, uploadUrl, expiresAt)));
    }

    public async Task<IActionResult> CommitAsync(HttpRequest req)
    {
        var ct = req.HttpContext.RequestAborted;

        var dto = await req.ReadFromJsonAsync<UploadCommitRequestDto>(ct)
            ?? throw AppException.BadRequest(ErrorCodes.ValidationRequired, "缺少回報內容。");

        if (string.IsNullOrWhiteSpace(dto.BlobPath) || string.IsNullOrWhiteSpace(dto.OriginalFileName))
            throw AppException.BadRequest(ErrorCodes.ValidationRequired, "缺少 blobPath 或原始檔名。");

        // 🔴 只收 SAS 簽出來的暫存檔（2026-11-26 上線前稽核）。下面每一條失敗分支都會刪掉
        //    dto.BlobPath、成功時 PromoteAsync 也會刪掉來源 —— 不擋的話，送一個正式圖片的路徑
        //    （看公開網址就知道）就能把線上那張圖搬走或刪掉。
        if (!BlobPaths.IsIncoming(dto.BlobPath))
            throw AppException.BadRequest(ErrorCodes.ValidationRequired, "blobPath 不是有效的上傳暫存路徑。");

        // ⚠️ 直傳模式下伺服器端驗不了上傳「過程」——驗證全部後移到這裡：
        // 下載整份內容、判定真實型別、量測大小（docs/11 §9）。
        // 🔴 大小先看屬性、超過就不下載：SAS 本身限制不了大小，先下載再比等於讓人用一個幾 GB 的檔
        //    把 Function 的記憶體吃光。
        var inspection = await blobStorage.InspectAsync(publicContainer, dto.BlobPath, MaxImageBytes, ct);

        if (inspection.ByteSize > MaxImageBytes)
        {
            await blobStorage.DeleteAsync(publicContainer, dto.BlobPath, ct);
            throw AppException.BadRequest(
                ErrorCodes.UploadSize, $"檔案大小超過上限（{MaxImageBytes / 1024 / 1024} MB）。");
        }

        var detection = MediaSniffer.Detect(inspection.Head);

        if (detection is null || !detection.IsImage)
        {
            await blobStorage.DeleteAsync(publicContainer, dto.BlobPath, ct);
            throw AppException.BadRequest(ErrorCodes.UploadType, "檔案不是可辨識的圖片格式。");
        }

        // 🔴 衍生尺寸（ImageVariants）先編碼、再搬正式路徑：解不開的圖在這一步就失敗，
        //    只需要清掉 incoming/ 那個暫存檔；反過來的話要多清一個已經在正式路徑的原檔。
        //    ⚠️ 副檔名以 magic bytes 判定的為準（detection.Extension），不是使用者送來的檔名。
        IReadOnlyList<ImageVariants.Variant> variants = [];
        if (ImageVariants.HasVariants(detection.Extension))
        {
            try
            {
                // 解碼＋四次縮放編碼是純 CPU 工作，丟到執行緒池，不佔著請求執行緒。
                variants = await Task.Run(() => ImageVariants.Generate(inspection.Content), ct);
            }
            catch (ImageVariantException ex)
            {
                await blobStorage.DeleteAsync(publicContainer, dto.BlobPath, ct);
                logger.LogWarning(ex, "圖片無法產生衍生尺寸：{BlobPath}", dto.BlobPath);
                throw AppException.BadRequest(ErrorCodes.UploadType, "圖片無法解碼，請換一張圖片再試。");
            }
        }

        // 🔴 不以內容雜湊命名、不做去重（docs/08 §0 決策五）。一個欄位獨佔一個 blob：
        //    沒有 MediaUsages 之後「還有誰在用這個檔案」無從查起，去重會讓內容存檔時的
        //    「刪掉換掉的舊檔」變成可能刪掉別人正在用的檔案。多存一份位元組比斷圖便宜。
        var now = Clock.UtcNow;
        var finalBlobPath = $"{now:yyyy}/{now:MM}/{Guid.NewGuid():N}{detection.Extension}";

        var publicUrl = await blobStorage.PromoteAsync(
            publicContainer, dto.BlobPath, finalBlobPath, detection.ContentType, ct);

        // 🔴 衍生尺寸寫不齊，整個回報就必須失敗並清乾淨。前台假設「blob 網域上的每一張 jpg／png／webp
        //    都有四個尺寸」，半套的狀態＝某些寬度的破圖，而且沒有任何錯誤訊息。
        //    ⚠️ 清理用獨立的逾時，不吃 ct：失敗的常見原因就是用戶端斷線（ct 已取消），
        //    用它去清等於什麼都沒清。
        try
        {
            await Task.WhenAll(variants.Select(v => blobStorage.UploadAsync(
                publicContainer, v.Path(finalBlobPath), v.Data,
                ImageVariants.ContentType, ImageVariants.CacheControl, ct)));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "衍生尺寸寫入失敗，回報取消並清除：{BlobPath}", finalBlobPath);
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await blobStorage.DeleteImageAsync(publicContainer, finalBlobPath, cleanup.Token);
            throw;
        }

        var dimensions = MediaSniffer.TryReadDimensions(detection.ContentType, inspection.Head);

        // ⚠️ Variants 刻意留 null：衍生尺寸靠檔名慣例（ImageVariants），不寫資料庫。
        return new OkObjectResult(ApiResponse.Ok(
            new UploadedImageDto(finalBlobPath, publicUrl, dto.Alt, dimensions?.Width, dimensions?.Height, null),
            "上傳成功。"));
    }
}
