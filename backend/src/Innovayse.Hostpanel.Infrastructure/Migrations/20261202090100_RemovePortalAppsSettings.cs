using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Innovayse.Hostpanel.Infrastructure.Migrations
{
    /// <summary>
    /// Data migration: deletes the leftover <c>portal.apps.*</c> rows from the settings table. That key family was
    /// removed from the code earlier, so nothing reads or writes it any more; the schema does not change.
    /// </summary>
    public partial class RemovePortalAppsSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM \"Settings\" WHERE \"Key\" LIKE 'portal.apps.%';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The deleted rows held values for keys no code reads; there is nothing meaningful to restore.
        }
    }
}
