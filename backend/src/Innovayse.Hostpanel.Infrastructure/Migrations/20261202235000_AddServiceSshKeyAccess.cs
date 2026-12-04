using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Innovayse.Hostpanel.Infrastructure.Migrations
{
    /// <summary>
    /// Adds the SSH public key an order line and the service it creates carry for a virtual server (null on every existing row), and
    /// whether a service's server has no root password at all and is reached only with that key (false on every existing row, so
    /// every service keeps the password it has).
    /// </summary>
    public partial class AddServiceSshKeyAccess : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SshPublicKey",
                table: "OrderItems",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SshPublicKey",
                table: "ClientServices",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "SshKeyOnly",
                table: "ClientServices",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SshKeyOnly",
                table: "ClientServices");

            migrationBuilder.DropColumn(
                name: "SshPublicKey",
                table: "ClientServices");

            migrationBuilder.DropColumn(
                name: "SshPublicKey",
                table: "OrderItems");
        }
    }
}
