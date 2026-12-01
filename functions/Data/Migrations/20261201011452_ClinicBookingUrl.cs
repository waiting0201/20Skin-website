using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Skin20.Api.Data.Migrations
{
    /// <summary>
    /// 據點多一欄「預約連結」（2026-12-01，CLAUDE.md 決策 38）：兩個院區用的是不同的預約系統，
    /// 預約網址因此跟著據點走，不再是全站設定的一個網址。
    ///
    /// <para>
    /// 兩個院區的網址一起寫進<b>工作副本與已發布快照</b> —— 前台讀的是快照（決策 14），
    /// 只寫欄位的話要等院方重新發布那一筆才會出現預約按鈕。
    /// 🔴 只在還是空的時候寫：重跑安全，也不會蓋掉院方之後在後台改的網址。
    /// </para>
    /// <para>
    /// ⚠️ Down 只刪欄位；快照裡多出來的 <c>fields.bookingUrl</c> 留著，舊程式不讀它，沒有害處。
    /// </para>
    /// </summary>
    public partial class ClinicBookingUrl : Migration
    {
        private const string Rows = """
            (N'siji', N'https://dashboard.pinmed.co/zh-TW/clinic/565810a2-74a8-46f1-9a74-b88ccdf62b13/home'),
            (N'erlin', N'https://booking.20skin.tw/login')
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BookingUrl",
                table: "Clinics",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.Sql($"""
                UPDATE c SET BookingUrl = src.Url
                FROM Clinics c
                JOIN ContentItems ci ON ci.Id = c.Id
                JOIN (VALUES {Rows}) AS src(Slug, Url) ON ci.Slug = src.Slug
                WHERE c.BookingUrl IS NULL OR c.BookingUrl = N'';

                UPDATE cv SET Snapshot = JSON_MODIFY(cv.Snapshot, '$.fields.bookingUrl', src.Url)
                FROM ContentVersions cv
                JOIN ContentItems ci ON ci.PublishedVersionId = cv.Id
                JOIN Clinics c ON c.Id = ci.Id
                JOIN (VALUES {Rows}) AS src(Slug, Url) ON ci.Slug = src.Slug
                WHERE ISJSON(cv.Snapshot) = 1
                  AND ISNULL(JSON_VALUE(cv.Snapshot, '$.fields.bookingUrl'), N'') = N'';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BookingUrl",
                table: "Clinics");
        }
    }
}
