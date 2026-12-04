using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Innovayse.Hostpanel.Infrastructure.Migrations
{
    /// <summary>
    /// Adds the approver address per name of a certificate order for e-mail validation (null on every existing row: such an order
    /// keeps using its one approver address for every name).
    /// </summary>
    public partial class AddCertificateApproverEmails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ApproverEmails",
                table: "CertificateOrders",
                type: "jsonb",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ApproverEmails",
                table: "CertificateOrders");
        }
    }
}
