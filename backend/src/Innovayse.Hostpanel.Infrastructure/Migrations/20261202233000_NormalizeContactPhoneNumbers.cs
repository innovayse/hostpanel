using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Innovayse.Hostpanel.Infrastructure.Migrations
{
    /// <summary>
    /// Brings the phone numbers already stored on clients and contacts to the E.164 form new input is stored in, where
    /// that can be done without guessing. Data only: no schema change, the model snapshot is untouched.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Only a number written internationally is rewritten: after the separators people type (spaces, parentheses, dots,
    /// hyphens, slashes) are removed it is a <c>+</c> or <c>00</c> followed by a non-zero digit and 7 to 15 digits in all,
    /// which is exactly the E.164 number with its formatting removed, so nothing about the number changes. A number written
    /// in national form, or one with an extension, letters or anything else, is left as it is: reading it needs the
    /// numbering plan of its country, which SQL does not have. Such a number still reaches a registrar in parts, because
    /// the registrar contact mapping reads it in the contact's country, and it is normalised the next time someone saves the
    /// form, whose validation now asks for a valid number.
    /// </para>
    /// <para>The rewrite is idempotent: a value already in E.164 matches and is skipped by the inequality.</para>
    /// </remarks>
    public partial class NormalizeContactPhoneNumbers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            foreach (var table in new[] { "Clients", "Contacts" })
            {
                migrationBuilder.Sql(
                    $$"""
                    UPDATE "{{table}}" AS t
                    SET "Phone" = '+' || regexp_replace(n.stripped, '^(\+|00)', '')
                    FROM (
                        SELECT "Id", regexp_replace(btrim("Phone"), '[[:space:]()./-]', '', 'g') AS stripped
                        FROM "{{table}}"
                        WHERE "Phone" IS NOT NULL
                    ) AS n
                    WHERE t."Id" = n."Id"
                      AND n.stripped ~ '^(\+|00)[1-9][0-9]{6,14}$'
                      AND t."Phone" <> '+' || regexp_replace(n.stripped, '^(\+|00)', '');
                    """);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Nothing to undo: only formatting was removed, and the E.164 form is what the application stores from here on.
        }
    }
}
