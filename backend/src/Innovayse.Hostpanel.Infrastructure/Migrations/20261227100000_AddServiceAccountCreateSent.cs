using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Innovayse.Hostpanel.Infrastructure.Migrations
{
    /// <summary>
    /// Records on each service whether a create it sent may have made its panel account, which is what lets a retry take over an
    /// account it finds. Services that exist already get <c>false</c>: a pending one whose earlier create was never confirmed is
    /// left to staff when the panel turns out to hold the account.
    /// </summary>
    public partial class AddServiceAccountCreateSent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AccountCreateSent",
                table: "ClientServices",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AccountCreateSent",
                table: "ClientServices");
        }
    }
}
