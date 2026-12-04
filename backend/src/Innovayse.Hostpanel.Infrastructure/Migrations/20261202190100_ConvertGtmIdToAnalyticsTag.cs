using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Innovayse.Hostpanel.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ConvertGtmIdToAnalyticsTag : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // TRANSITIONAL: listed for the post-deploy cleanup; once every deployment has run it, nothing here is needed again.
            // The host no longer knows any analytics vendor: it loads the https script address in portal.analytics.script_url.
            // An operator's saved Google Tag Manager id becomes that address (the one place the vendor's host is spelled out,
            // because it is legacy data being carried over). A script address the operator already saved wins. Only a well-formed
            // id converts; the old row is removed in every case.
            migrationBuilder.Sql(
                """
                INSERT INTO "Settings" ("Key", "Value", "Description")
                SELECT 'portal.analytics.script_url',
                       'https://www.googletagmanager.com/gtm.js?id=' || upper(btrim("Value")),
                       'https:// address of the analytics script. Loads only after a visitor accepts all cookies. Empty loads nothing.'
                FROM "Settings"
                WHERE "Key" = 'portal.analytics.gtm_id' AND upper(btrim("Value")) ~ '^GTM-[A-Z0-9]{4,12}$'
                ON CONFLICT ("Key") DO UPDATE SET "Value" = EXCLUDED."Value" WHERE "Settings"."Value" = '';

                DELETE FROM "Settings" WHERE "Key" = 'portal.analytics.gtm_id';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Nothing to undo: the vendor-specific setting is gone, and the script address is the operator's from here on.
        }
    }
}
