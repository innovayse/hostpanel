using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Innovayse.Hostpanel.Infrastructure.Migrations
{
    /// <summary>
    /// Adds <c>Products.PanelOptionsJson</c>, the choices handed to the provisioning panel's plugin with every create, and
    /// <c>Products.ClientMayReinstall</c>, off for every existing product so no client gains a destructive action unasked.
    /// </summary>
    public partial class AddProductPanelOptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PanelOptionsJson",
                table: "Products",
                type: "character varying(8000)",
                maxLength: 8000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ClientMayReinstall",
                table: "Products",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PanelOptionsJson",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "ClientMayReinstall",
                table: "Products");
        }
    }
}
