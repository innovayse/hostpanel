using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Innovayse.Hostpanel.Infrastructure.Migrations
{
    /// <summary>
    /// Adds the licence product type's columns, all nullable so every existing row stays valid: <c>Products.LicenceProductId</c> (the
    /// vendor product a licence product sells), <c>ClientServices.LicenceBinding</c> and <c>ClientServices.LicenceReference</c> (the
    /// address the licence is bound to and the host's stable reference sent to the vendor), and <c>OrderItems.LicenceBinding</c> (the
    /// address the order line was placed with).
    /// </summary>
    public partial class AddLicenceProducts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LicenceProductId",
                table: "Products",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LicenceBinding",
                table: "ClientServices",
                type: "character varying(253)",
                maxLength: 253,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LicenceReference",
                table: "ClientServices",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LicenceBinding",
                table: "OrderItems",
                type: "character varying(253)",
                maxLength: 253,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LicenceProductId",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "LicenceBinding",
                table: "ClientServices");

            migrationBuilder.DropColumn(
                name: "LicenceReference",
                table: "ClientServices");

            migrationBuilder.DropColumn(
                name: "LicenceBinding",
                table: "OrderItems");
        }
    }
}
