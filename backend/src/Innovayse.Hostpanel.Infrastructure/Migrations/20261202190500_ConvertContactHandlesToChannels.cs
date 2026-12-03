using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Innovayse.Hostpanel.Infrastructure.Migrations
{
    /// <summary>
    /// Turns the two messenger handles the storefront used to read (<c>portal.contact.whatsapp</c>, a phone number, and
    /// <c>portal.contact.telegram</c>, a handle) into entries of the generic contact channel list
    /// (<c>portal.contact.channels</c>) and removes the old rows. Data only: no schema change, the model snapshot is
    /// untouched.
    /// </summary>
    /// <remarks>
    /// This is the one place the host still knows those two services, and only to read what an operator already stored:
    /// the old storefront built <c>https://wa.me/{digits}</c> from the number (every non-digit dropped) and
    /// <c>https://t.me/{handle}</c> from the handle (a leading <c>@</c> dropped), and the new list stores the finished
    /// address. A value that would not have made a working link (no digits, a handle with characters a handle cannot
    /// have) is dropped rather than carried over. If the list row already holds a value the operator saved, it is kept
    /// and the old rows are still removed.
    /// </remarks>
    public partial class ConvertContactHandlesToChannels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // TRANSITIONAL: listed for the post-deploy cleanup; once every deployment has run it, nothing here is needed again.
            migrationBuilder.Sql(
                """
                INSERT INTO "Settings" ("Key", "Value", "Description")
                SELECT 'portal.contact.channels',
                       jsonb_agg(entry ORDER BY ord)::text,
                       'Ways to reach you, shown as floating actions, on the contact page and in the footer: a JSON list of up to 10 entries {label, icon, url, hint}; url is https, mailto or tel. Empty hides them.'
                FROM (
                    SELECT 1 AS ord,
                           jsonb_build_object('label', 'WhatsApp', 'icon', 'chat', 'url', 'https://wa.me/' || digits) AS entry
                    FROM (SELECT regexp_replace("Value", '\D', '', 'g') AS digits
                          FROM "Settings" WHERE "Key" = 'portal.contact.whatsapp') whatsapp
                    WHERE digits <> '' AND length(digits) <= 20
                    UNION ALL
                    SELECT 2,
                           jsonb_build_object('label', 'Telegram', 'icon', 'send', 'url', 'https://t.me/' || handle)
                    FROM (SELECT regexp_replace(btrim("Value"), '^@', '') AS handle
                          FROM "Settings" WHERE "Key" = 'portal.contact.telegram') telegram
                    WHERE handle ~ '^[A-Za-z0-9_]{1,64}$'
                ) entries
                HAVING count(*) > 0
                -- The seeder may already have created the list empty (the API started before this ran): fill that row in,
                -- but never overwrite a list an operator saved.
                ON CONFLICT ("Key") DO UPDATE SET "Value" = EXCLUDED."Value" WHERE btrim("Settings"."Value") = '';

                DELETE FROM "Settings" WHERE "Key" IN ('portal.contact.whatsapp', 'portal.contact.telegram');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Nothing to undo: the list is the operator's from here on, and the per-service rows are not seeded any more.
        }
    }
}
