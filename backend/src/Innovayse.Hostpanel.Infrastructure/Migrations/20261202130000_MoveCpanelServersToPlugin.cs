using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Innovayse.Hostpanel.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MoveCpanelServersToPlugin : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // TRANSITIONAL: listed for the post-deploy cleanup; once every deployment has run it, nothing here is needed again.
            // The host no longer carries its own cPanel/WHM provider; the plugin with the id "cpanel" serves the module
            // "cpanel". It reads the API token, the WHM user and the access hash from the same server columns the old
            // provider used, so a server needs only the plugin's module id and the plugin needs its switch on. Servers
            // stored the built-in module as "CPanel"; module ids compare ignoring case, so this only names them the way
            // the plugin declares its id.
            migrationBuilder.Sql(
                """
                UPDATE "Servers" SET "Module" = 'cpanel' WHERE lower("Module") = 'cpanel' AND "Module" <> 'cpanel';

                INSERT INTO "Settings" ("Key", "Value", "Description")
                SELECT 'integration:cpanel:is_enabled', 'true', 'Whether the cpanel integration is enabled.'
                WHERE EXISTS (SELECT 1 FROM "Servers" WHERE lower("Module") = 'cpanel')
                ON CONFLICT ("Key") DO NOTHING;
                """);

            // The old built-in integration kept host, port, username and api_token under the same
            // integration:cpanel: namespace the plugin now owns. api_token already is the plugin's key (a secret on both
            // sides) and stays as stored, still protected. port was the WHM API port and username the WHM API user; they
            // move to the plugin's whm_port and api_username, unless the operator already saved those, and a port the
            // plugin would refuse (not 1 to 65535) is not carried over. host has no plugin setting (a server carries its
            // own host name) and is removed with the old keys.
            migrationBuilder.Sql(
                """
                INSERT INTO "Settings" ("Key", "Value", "Description")
                SELECT 'integration:cpanel:whm_port', btrim("Value"), 'WHM API port (moved from the built-in integration).'
                FROM "Settings"
                WHERE "Key" = 'integration:cpanel:port'
                  AND CASE WHEN btrim("Value") ~ '^[0-9]{1,5}$' THEN btrim("Value")::integer END BETWEEN 1 AND 65535
                ON CONFLICT ("Key") DO NOTHING;

                INSERT INTO "Settings" ("Key", "Value", "Description")
                SELECT 'integration:cpanel:api_username', btrim("Value"), 'WHM API user (moved from the built-in integration).'
                FROM "Settings"
                WHERE "Key" = 'integration:cpanel:username' AND btrim("Value") <> ''
                ON CONFLICT ("Key") DO NOTHING;

                DELETE FROM "Settings"
                WHERE "Key" IN ('integration:cpanel:host', 'integration:cpanel:port', 'integration:cpanel:username');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Nothing to undo: the old module text differs only in case, which no reader of it tells apart, and the
            // switch is the operator's setting from here on.
        }
    }
}
