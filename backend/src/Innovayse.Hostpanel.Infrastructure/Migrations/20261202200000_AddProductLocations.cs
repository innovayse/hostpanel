using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Innovayse.Hostpanel.Infrastructure.Migrations
{
    /// <summary>
    /// Adds the locations a virtual server product may be created in (a jsonb list of the platform's location ids; existing products
    /// get an empty list, which leaves the location to the platform's default as before), and the location an order line resolved
    /// and the service it creates keeps, null on every existing row.
    /// </summary>
    public partial class AddProductLocations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LocationIds",
                table: "Products",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'[]'::jsonb");

            migrationBuilder.AddColumn<string>(
                name: "LocationId",
                table: "OrderItems",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LocationId",
                table: "ClientServices",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LocationId",
                table: "ClientServices");

            migrationBuilder.DropColumn(
                name: "LocationId",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "LocationIds",
                table: "Products");
        }
    }
}
