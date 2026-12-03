using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Innovayse.Hostpanel.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPendingGatewayRefunds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PendingGatewayRefunds",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    InvoiceId = table.Column<int>(type: "integer", nullable: false),
                    GatewayModuleId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    GatewayOrderId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    RefundId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                    AmountMinor = table.Column<long>(type: "bigint", nullable: false),
                    AlreadyRefundedMinor = table.Column<long>(type: "bigint", nullable: false),
                    PaymentTransactionId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    GatewayReference = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    ClaimUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                    Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CheckedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ResolvedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PendingGatewayRefunds", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PendingGatewayRefunds_Invoices_InvoiceId",
                        column: x => x.InvoiceId,
                        principalTable: "Invoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PendingGatewayRefunds_GatewayModuleId_GatewayOrderId",
                table: "PendingGatewayRefunds",
                columns: new[] { "GatewayModuleId", "GatewayOrderId" });

            migrationBuilder.CreateIndex(
                name: "IX_PendingGatewayRefunds_InvoiceId_Status",
                table: "PendingGatewayRefunds",
                columns: new[] { "InvoiceId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PendingGatewayRefunds_RefundId",
                table: "PendingGatewayRefunds",
                column: "RefundId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PendingGatewayRefunds_Status_CheckedAt",
                table: "PendingGatewayRefunds",
                columns: new[] { "Status", "CheckedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PendingGatewayRefunds");
        }
    }
}
