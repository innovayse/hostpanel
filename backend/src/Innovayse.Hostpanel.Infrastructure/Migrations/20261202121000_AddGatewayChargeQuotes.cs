using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Innovayse.Hostpanel.Infrastructure.Migrations
{
    /// <summary>Adds the exchange rate snapshots locked for gateway sessions charged in a currency other than the invoice's.</summary>
    public partial class AddGatewayChargeQuotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "GatewayChargeQuotes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    InvoiceId = table.Column<int>(type: "integer", nullable: false),
                    GatewayModuleId = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    GatewayOrderId = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    InvoiceCurrency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    InvoiceAmountMinor = table.Column<long>(type: "bigint", nullable: false),
                    ChargeCurrency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    ChargeCurrencyNumeric = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    ChargeAmountMinor = table.Column<long>(type: "bigint", nullable: false),
                    Rate = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: false),
                    QuotedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GatewayChargeQuotes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GatewayChargeQuotes_Invoices_InvoiceId",
                        column: x => x.InvoiceId,
                        principalTable: "Invoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GatewayChargeQuotes_GatewayModuleId_GatewayOrderId",
                table: "GatewayChargeQuotes",
                columns: new[] { "GatewayModuleId", "GatewayOrderId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GatewayChargeQuotes_InvoiceId",
                table: "GatewayChargeQuotes",
                column: "InvoiceId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GatewayChargeQuotes");
        }
    }
}
