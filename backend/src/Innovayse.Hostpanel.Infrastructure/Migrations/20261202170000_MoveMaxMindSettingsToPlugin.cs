using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Innovayse.Hostpanel.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MoveMaxMindSettingsToPlugin : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // TRANSITIONAL: listed for the post-deploy cleanup; once every deployment has run it, nothing here is needed again.
            // The host no longer carries its own MaxMind provider; the plugin with the id "maxmind-minfraud" reads its
            // settings from integration:maxmind-minfraud:{accountId,licenseKey,is_enabled}. The licence key is copied as
            // stored: the setting cipher does not bind a value to its key, so the protected value stays readable.
            // A value the operator already saved for the plugin wins. The old keys are removed afterwards.
            migrationBuilder.Sql(
                """
                INSERT INTO "Settings" ("Key", "Value", "Description")
                SELECT 'integration:maxmind-minfraud:accountId', "Value", 'MaxMind account id (moved from the built-in integration).'
                FROM "Settings" WHERE "Key" = 'integration:maxmind:account_id' AND btrim("Value") <> ''
                ON CONFLICT ("Key") DO NOTHING;

                INSERT INTO "Settings" ("Key", "Value", "Description")
                SELECT 'integration:maxmind-minfraud:licenseKey', "Value", 'MaxMind licence key (moved from the built-in integration).'
                FROM "Settings" WHERE "Key" = 'integration:maxmind:license_key' AND btrim("Value") <> ''
                ON CONFLICT ("Key") DO NOTHING;

                INSERT INTO "Settings" ("Key", "Value", "Description")
                SELECT 'integration:maxmind-minfraud:is_enabled', "Value", 'Whether the maxmind-minfraud integration is enabled.'
                FROM "Settings" WHERE "Key" = 'integration:maxmind:is_enabled'
                ON CONFLICT ("Key") DO NOTHING;

                DELETE FROM "Settings" WHERE "Key" LIKE 'integration:maxmind:%';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Nothing to undo: the built-in provider is gone, and the plugin's settings are the operator's from here on.
        }
    }
}
