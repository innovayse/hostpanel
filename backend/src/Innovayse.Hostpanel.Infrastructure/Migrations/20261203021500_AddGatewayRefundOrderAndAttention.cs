using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Innovayse.Hostpanel.Infrastructure.Migrations
{
    /// <summary>
    /// Keeps the gateway order a gateway refund was paid back on with its ledger row, so a refund through one order counts
    /// only that order's earlier refunds at that order's rate; rows a pending refund recorded get the order it was started
    /// on, every other existing row stays null (unknown). Adds the reason a pending refund needs staff attention and when
    /// staff were told a pending refund was overdue.
    /// </summary>
    public partial class AddGatewayRefundOrderAndAttention : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "GatewayOrderId",
                table: "Transactions",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AttentionReason",
                table: "PendingGatewayRefunds",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "OverdueAlertedAt",
                table: "PendingGatewayRefunds",
                type: "timestamp with time zone",
                nullable: true);

            // A completed pending refund names the order its ledger row was paid back on: same invoice, gateway and reference.
            migrationBuilder.Sql(
                """
                UPDATE "Transactions" AS t
                SET "GatewayOrderId" = p."GatewayOrderId"
                FROM "PendingGatewayRefunds" AS p
                WHERE t."Source" = 'GatewayRefund'
                  AND t."GatewayOrderId" IS NULL
                  AND p."Status" = 'Completed'
                  AND t."InvoiceId" = p."InvoiceId"
                  AND t."PaymentMethod" = p."GatewayModuleId"
                  AND t."TransactionId" = p."GatewayReference";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // A refund that needs attention has no status before this migration; it goes back to pending, its amount reserved.
            migrationBuilder.Sql(
                """UPDATE "PendingGatewayRefunds" SET "Status" = 'Pending' WHERE "Status" = 'NeedsAttention';""");

            migrationBuilder.DropColumn(
                name: "GatewayOrderId",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "AttentionReason",
                table: "PendingGatewayRefunds");

            migrationBuilder.DropColumn(
                name: "OverdueAlertedAt",
                table: "PendingGatewayRefunds");
        }
    }
}
