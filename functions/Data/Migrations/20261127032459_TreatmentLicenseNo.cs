using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Skin20.Api.Data.Migrations
{
    /// <summary>
    /// 療程的許可證字號獨立成一欄（2026-11-27，Tim 指定）。
    ///
    /// <para>
    /// 在此之前字號是「儀器／原廠資訊」兩欄表格裡的一列（項目＝<c>醫療器材許可字號</c>，
    /// 由 <c>tools/legacy-import/import-treatments.mjs</c> 自舊站照搬）。字號只有內容、沒有項目可填，
    /// 院方在後台找不到「改字號的地方」。正式資料 27 筆有這一列，只有 picosure-pro 另有廠牌與機型兩列。
    /// </para>
    /// <para>
    /// 只搬<b>工作副本</b>（<c>Treatments</c>），不動已發布快照：快照要等院方重新發布才換，
    /// 在那之前前台與 <c>Indexability</c> 都從快照的 deviceInfo 那一列取字號（退路）。
    /// ⚠️ 其餘列原樣保留（以 OPENJSON 的原始 <c>value</c> 重組，不經 FOR JSON，鍵不會被改寫）；
    /// 只剩字號那一列的療程，DeviceInfo 變成 NULL。
    /// ⚠️ 已經有 LicenseNo 的不動（重跑安全）。
    /// </para>
    /// </summary>
    public partial class TreatmentLicenseNo : Migration
    {
        private const string Label = "醫療器材許可字號";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LicenseNo",
                table: "Treatments",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.Sql($"""
                UPDATE t
                SET LicenseNo = lic.v,
                    DeviceInfo = rest.j
                FROM Treatments t
                CROSS APPLY (
                    SELECT TOP 1 LTRIM(RTRIM(JSON_VALUE(d.value, '$.value'))) AS v
                    FROM OPENJSON(t.DeviceInfo) d
                    WHERE JSON_VALUE(d.value, '$.label') = N'{Label}'
                    ORDER BY CAST(d.[key] AS int)
                ) lic
                CROSS APPLY (
                    SELECT N'[' + STRING_AGG(CAST(d.value AS nvarchar(max)), N',') WITHIN GROUP (ORDER BY CAST(d.[key] AS int)) + N']' AS j
                    FROM OPENJSON(t.DeviceInfo) d
                    WHERE ISNULL(JSON_VALUE(d.value, '$.label'), N'') <> N'{Label}'
                ) rest
                WHERE ISJSON(t.DeviceInfo) = 1
                  AND t.LicenseNo IS NULL
                  AND NULLIF(lic.v, N'') IS NOT NULL
                  AND LEN(lic.v) <= 100;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // 字號放回儀器表的最後一列（正式資料原本就在最後）。
            migrationBuilder.Sql($"""
                UPDATE Treatments
                SET DeviceInfo = JSON_MODIFY(
                        CASE WHEN ISJSON(DeviceInfo) = 1 THEN DeviceInfo ELSE N'[]' END,
                        'append $',
                        JSON_QUERY((SELECT N'{Label}' AS label, LicenseNo AS value FOR JSON PATH, WITHOUT_ARRAY_WRAPPER)))
                WHERE LicenseNo IS NOT NULL;
                """);

            migrationBuilder.DropColumn(
                name: "LicenseNo",
                table: "Treatments");
        }
    }
}
