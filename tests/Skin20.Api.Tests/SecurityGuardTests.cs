using Microsoft.AspNetCore.Http;
using Skin20.Api.Common;
using Skin20.Api.Services;

namespace Skin20.Api.Tests;

/// <summary>
/// 2026-11-26 上線前稽核加的三道把關。每一道擋錯都是靜默的（刪掉線上圖片、存進 javascript: 連結、
/// 限流被繞過），所以用測試釘住。
/// </summary>
public class SecurityGuardTests
{
    [Theory]
    [InlineData("incoming/0123456789abcdef0123456789abcdef.jpg", true)]
    [InlineData("incoming/0123456789abcdef0123456789abcdef.webp", true)]
    [InlineData("2026/09/0123456789abcdef0123456789abcdef.jpg", false)]     // 正式圖不可以拿來 commit
    [InlineData("incoming/../system-state/ai-index/manifest.json", false)]
    [InlineData("incoming/0123456789abcdef0123456789abcdef.svg", false)]
    [InlineData("incoming/x.jpg", false)]
    public void Commit_only_accepts_issued_temp_paths(string path, bool ok)
        => Assert.Equal(ok, BlobPaths.IsIncoming(path));

    [Theory]
    [InlineData("2026/09/0123456789abcdef0123456789abcdef.jpg", true)]
    [InlineData("2026/09/0123456789abcdef0123456789abcdef.w1200.webp", true)]
    [InlineData("2026/11/0123456789abcdef0123456789abcdef.jpeg", true)]     // 舊站匯入的副檔名
    [InlineData("../system-state/ai-index/manifest.json", false)]
    [InlineData("2026/09/../../system-state/x.json", false)]
    [InlineData("system-state/ai-index/0123456789abcdef0123456789abcdef.json", false)]
    [InlineData("", false)]
    public void Delete_only_touches_managed_image_paths(string path, bool ok)
        => Assert.Equal(ok, BlobPaths.IsManaged(path));

    [Theory]
    [InlineData("/team/", true)]
    [InlineData("https://line.me/R/ti/p/@x", true)]
    [InlineData("mailto:a@b.tw", true)]
    [InlineData("tel:+88648961100", true)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData(" javascript:alert(1)", false)]
    [InlineData("//evil.com", false)]
    [InlineData("/\\evil.com", false)]
    [InlineData("data:text/html,x", false)]
    [InlineData("https:///x", false)]
    public void Link_whitelist(string url, bool ok)
        => Assert.Equal(ok, SafeUrl.IsLink(url));

    [Theory]
    [InlineData("1.2.3.4", "1.2.3.4")]
    [InlineData("1.2.3.4:56789", "1.2.3.4")]
    [InlineData("[2001:db8::1]:443", "2001:db8::1")]
    [InlineData("2001:db8::1", "2001:db8::1")]
    [InlineData("not-an-ip", null)]
    public void ParseIp_normalizes_or_rejects(string raw, string? expected)
        => Assert.Equal(expected, RequestContext.ParseIp(raw));

    [Fact]
    public void Client_supplied_forwarded_for_is_ignored_in_favor_of_the_last_hop()
    {
        var ctx = new DefaultHttpContext();
        // 攻擊者自己帶了一段，Azure 前端把真正的連線位址附加在尾端。
        ctx.Request.Headers["X-Forwarded-For"] = "9.9.9.9, 203.0.113.7:51234";
        Assert.Equal("203.0.113.7", RequestContext.IpAddress(ctx.Request));
    }
}
