using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Skin20.Api.Data.Migrations
{
    /// <summary>
    /// robots.txt 的 <c>Sitemap:</c> 那一行改成 www（2026-11-30，標準網址由 <c>20skin.tw</c> 改為
    /// <c>www.20skin.tw</c>，見 <c>apps/web/shared/site.ts</c>）。
    ///
    /// <para>
    /// 🔴 <b>只替換那一行，不整份覆蓋</b> —— EF 產出的 <c>UpdateData</c> 是無條件覆蓋，
    /// 院方若已在後台改過 robots.txt，那次改動會被靜靜蓋掉。用 <c>REPLACE</c>，
    /// 其餘內容原樣保留；值裡沒有那一行就什麼都不做。
    /// </para>
    /// <para>
    /// 🔴 字串常值一律 <c>N</c> 前綴（同 <c>ScrubAdminPathFromRobotsTxt</c>）。
    /// </para>
    /// </summary>
    public partial class RobotsSitemapWww : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                UPDATE SiteSettings
                SET    SettingValue = REPLACE(SettingValue,
                                              N'Sitemap: https://20skin.tw/sitemap.xml',
                                              N'Sitemap: https://www.20skin.tw/sitemap.xml')
                WHERE  SettingKey = N'seo.robotsTxt'
                  AND  SettingValue LIKE N'%Sitemap: https://20skin.tw/sitemap.xml%';
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                UPDATE SiteSettings
                SET    SettingValue = REPLACE(SettingValue,
                                              N'Sitemap: https://www.20skin.tw/sitemap.xml',
                                              N'Sitemap: https://20skin.tw/sitemap.xml')
                WHERE  SettingKey = N'seo.robotsTxt'
                  AND  SettingValue LIKE N'%Sitemap: https://www.20skin.tw/sitemap.xml%';
            ");
        }
    }
}
