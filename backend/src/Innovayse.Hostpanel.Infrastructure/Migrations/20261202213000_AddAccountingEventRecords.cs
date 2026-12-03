using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Innovayse.Hostpanel.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAccountingEventRecords : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The document version of the accounting sync. Existing rows start at their last known change, so a backfill
            // filtered on ChangedSince still finds them; every later save stamps it.
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "UpdatedAt",
                table: "Invoices",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "UpdatedAt",
                table: "CreditNotes",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.Sql(
                "UPDATE \"Invoices\" SET \"UpdatedAt\" = GREATEST(\"CreatedAt\", COALESCE(\"PaidAt\", \"CreatedAt\"), COALESCE(\"LapsedAt\", \"CreatedAt\"));");
            migrationBuilder.Sql(
                "UPDATE \"CreditNotes\" SET \"UpdatedAt\" = GREATEST(\"CreatedAt\", COALESCE(\"IssuedAt\", \"CreatedAt\"), COALESCE(\"AppliedAt\", \"CreatedAt\"), COALESCE(\"VoidedAt\", \"CreatedAt\"));");

            migrationBuilder.CreateTable(
                name: "AccountingEventRecords",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PluginId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    InvoiceId = table.Column<int>(type: "integer", nullable: true),
                    CreditNoteId = table.Column<int>(type: "integer", nullable: true),
                    InvoiceTransactionId = table.Column<int>(type: "integer", nullable: true),
                    DeletedInvoiceId = table.Column<int>(type: "integer", nullable: true),
                    DeletedCreditNoteId = table.Column<int>(type: "integer", nullable: true),
                    DeletedInvoiceTransactionId = table.Column<int>(type: "integer", nullable: true),
                    DocumentSnapshot = table.Column<string>(type: "jsonb", nullable: true),
                    DocumentVersion = table.Column<long>(type: "bigint", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    NextAttemptAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastErrorCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountingEventRecords", x => x.Id);
                    table.CheckConstraint("CK_AccountingEventRecords_OneDocument", "(COALESCE(\"InvoiceId\", \"DeletedInvoiceId\") IS NULL) <> (COALESCE(\"CreditNoteId\", \"DeletedCreditNoteId\") IS NULL)");
                    table.ForeignKey(
                        name: "FK_AccountingEventRecords_CreditNotes_CreditNoteId",
                        column: x => x.CreditNoteId,
                        principalTable: "CreditNotes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_AccountingEventRecords_InvoiceTransactions_InvoiceTransactionId",
                        column: x => x.InvoiceTransactionId,
                        principalTable: "InvoiceTransactions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_AccountingEventRecords_Invoices_InvoiceId",
                        column: x => x.InvoiceId,
                        principalTable: "Invoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AccountingEventRecords_CreditNoteId",
                table: "AccountingEventRecords",
                column: "CreditNoteId");

            migrationBuilder.CreateIndex(
                name: "IX_AccountingEventRecords_InvoiceId",
                table: "AccountingEventRecords",
                column: "InvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_AccountingEventRecords_InvoiceTransactionId",
                table: "AccountingEventRecords",
                column: "InvoiceTransactionId");

            migrationBuilder.CreateIndex(
                name: "IX_AccountingEventRecords_PluginId_CreditNoteId_Kind",
                table: "AccountingEventRecords",
                columns: new[] { "PluginId", "CreditNoteId", "Kind" },
                unique: true,
                filter: "\"CreditNoteId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AccountingEventRecords_PluginId_InvoiceId_Id",
                table: "AccountingEventRecords",
                columns: new[] { "PluginId", "InvoiceId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_AccountingEventRecords_PluginId_InvoiceTransactionId",
                table: "AccountingEventRecords",
                columns: new[] { "PluginId", "InvoiceTransactionId" },
                unique: true,
                filter: "\"InvoiceTransactionId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AccountingEventRecords_Status_NextAttemptAt",
                table: "AccountingEventRecords",
                columns: new[] { "Status", "NextAttemptAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AccountingEventRecords");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "CreditNotes");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "Invoices");
        }
    }
}
