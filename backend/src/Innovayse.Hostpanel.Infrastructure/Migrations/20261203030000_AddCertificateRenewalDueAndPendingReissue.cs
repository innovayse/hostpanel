using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Innovayse.Hostpanel.Infrastructure.Migrations
{
    /// <summary>
    /// Adds to a certificate order the request of a reissue whose outcome is not recorded yet (saved with the reissue's claim), the
    /// paid invoice line of its latest paid renewal, and whether that renewal waits for a running reissue. Every existing row has
    /// no pending request, no paid line and no due renewal.
    /// </summary>
    public partial class AddCertificateRenewalDueAndPendingReissue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PendingReissueRequest",
                table: "CertificateOrders",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RenewalInvoiceItemId",
                table: "CertificateOrders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsRenewalDue",
                table: "CertificateOrders",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PendingReissueRequest",
                table: "CertificateOrders");

            migrationBuilder.DropColumn(
                name: "RenewalInvoiceItemId",
                table: "CertificateOrders");

            migrationBuilder.DropColumn(
                name: "IsRenewalDue",
                table: "CertificateOrders");
        }
    }
}
