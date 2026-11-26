using System.Text.RegularExpressions;

namespace Skin20.Api.Common;

/// <summary>
/// 後台填、前台會放進 <c>href</c> 或 301 <c>Location</c> 的網址（2026-11-26 上線前稽核）。
/// <para>
/// 🔴 原本設定的 Url 型別只用 <c>Uri.TryCreate(Absolute)</c>，<c>javascript:alert(1)</c> 照樣通過；
/// 選單網址與 301 目標完全不驗。前台 <c>apps/web/app/utils/safeUrl.ts</c> 是另一道、規則相同 ——
/// 改一邊要改另一邊。
/// </para>
/// </summary>
public static partial class SafeUrl
{
    /// <summary>站內路徑：<c>/…</c>，但不是 <c>//</c> 或 <c>/\</c>（瀏覽器會當成站外網址）。</summary>
    public static bool IsSitePath(string? v)
        => v is not null && SitePathRegex().IsMatch(v);

    /// <summary><c>http(s)://主機…</c>。</summary>
    public static bool IsHttp(string? v)
        => v is not null && HttpRegex().IsMatch(v);

    /// <summary>連結可以用的一切：站內路徑、http(s)、<c>#</c>、<c>mailto:</c>、<c>tel:</c>。</summary>
    public static bool IsLink(string? v)
        => v is not null && (IsSitePath(v) || IsHttp(v) || LocalSchemeRegex().IsMatch(v));

    [GeneratedRegex(@"^/(?![/\\])[^\s\x00-\x1f]*$")]
    private static partial Regex SitePathRegex();

    [GeneratedRegex(@"^https?://[^/\\\s\x00-\x1f][^\s\x00-\x1f]*$", RegexOptions.IgnoreCase)]
    private static partial Regex HttpRegex();

    [GeneratedRegex(@"^(#|mailto:|tel:)[^\s\x00-\x1f]+$", RegexOptions.IgnoreCase)]
    private static partial Regex LocalSchemeRegex();
}
