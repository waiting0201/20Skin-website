using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Skin20.Api.Data.Migrations
{
    /// <summary>
    /// 舊主站兩張院區頁的 301（2026-12-01）。
    ///
    /// <para>
    /// 正式網域上線（2026-11-30）之後，<c>/contact-20.php</c> 與 <c>/contact-4G.php</c> 在新站都是 404，
    /// 而搜尋引擎仍收著它們。兩頁都是舊站的二林院區頁，轉到 <c>/clinics/erlin/</c>。
    /// ⚠️ <c>contact-20.php</c> 上寫的是「儒林路二段 308 號、04-8958789」，與新站（310 號、04-8958678，取自舊站 contact.php）
    /// 不一致 —— 正確資料待院方確認；這條規則的用意正是讓搜尋結果只剩新站這一套。
    /// </para>
    /// <para>
    /// 盤點時漏掉它們的原因：legacy-import 的頁面清單來自 contact.php 的站內連結，而那頁只用錨點（<c>contact.php#20</c>），
    /// 從沒連到這兩個檔名。是外部搜尋結果才發現的。
    /// </para>
    /// <para>
    /// ⚠️ 寫法同 <see cref="LegacyBodyLinkRedirects"/>：<c>FromPath</c> 存小寫（<c>RedirectHandler.NormalizePath</c>），
    /// 目標頁不存在不建、<c>FromPath</c> 已有規則不動，<c>Source = 3</c>（手動）並帶 <c>ToContentItemId</c>。
    /// </para>
    /// </summary>
    public partial class LegacyContactRedirects : Migration
    {
        private const string Rows = """
            (N'/contact-20.php', N'/clinics/erlin/'),
            (N'/contact-4g.php', N'/clinics/erlin/')
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                INSERT INTO Redirects (FromPath, ToPath, ToContentItemId, StatusCode, IsActive, Source, IsVerified, CreatedAt)
                SELECT src.FromPath, src.ToPath, ci.Id, 301, 1, 3, 1, SYSUTCDATETIME()
                FROM (VALUES {Rows}) AS src(FromPath, ToPath)
                JOIN ContentItems ci
                  ON ci.UrlPath = CAST(src.ToPath AS nvarchar(400)) COLLATE Latin1_General_100_BIN2
                 AND ci.Status = 3
                WHERE NOT EXISTS (
                    SELECT 1 FROM Redirects r
                    WHERE r.FromPath = CAST(src.FromPath AS nvarchar(400)) COLLATE Latin1_General_100_BIN2);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                DELETE r FROM Redirects r
                JOIN (VALUES {Rows}) AS src(FromPath, ToPath)
                  ON r.FromPath = CAST(src.FromPath AS nvarchar(400)) COLLATE Latin1_General_100_BIN2
                 AND r.ToPath = CAST(src.ToPath AS nvarchar(400)) COLLATE Latin1_General_100_BIN2
                WHERE r.Source = 3;
                """);
        }
    }
}
