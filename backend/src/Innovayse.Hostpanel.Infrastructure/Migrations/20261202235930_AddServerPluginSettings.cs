using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Innovayse.Hostpanel.Infrastructure.Migrations
{
    /// <summary>
    /// Adds <c>Servers.PluginSettingsJson</c>: the values saved for the per-server fields a server's plugin declares, stored
    /// encrypted as one JSON object. Existing servers have none, so the column starts null.
    /// </summary>
    public partial class AddServerPluginSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PluginSettingsJson",
                table: "Servers",
                type: "character varying(21383)",
                maxLength: 21383,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PluginSettingsJson",
                table: "Servers");
        }
    }
}
