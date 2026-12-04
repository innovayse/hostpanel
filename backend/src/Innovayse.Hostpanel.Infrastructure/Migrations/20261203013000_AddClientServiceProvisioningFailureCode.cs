using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Innovayse.Hostpanel.Infrastructure.Migrations
{
    /// <summary>
    /// Adds <c>ClientServices.ProvisioningFailureCode</c>, the error code of the last provisioning attempt that failed for a reason a
    /// retry cannot cure (null on every existing row: such a service stays in the automatic retry until it fails that way).
    /// </summary>
    public partial class AddClientServiceProvisioningFailureCode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ProvisioningFailureCode",
                table: "ClientServices",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ProvisioningFailureCode",
                table: "ClientServices");
        }
    }
}
