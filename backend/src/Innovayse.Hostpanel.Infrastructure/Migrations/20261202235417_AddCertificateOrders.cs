using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Innovayse.Hostpanel.Infrastructure.Migrations
{
    /// <summary>
    /// Adds the <c>CertificateOrders</c> table: one row per certificate service, holding the client's request (CSR, names,
    /// validation method, organization), the order at the certificate authority under the host's idempotency reference, and
    /// the issued certificate (public material only, never a key). Hand-written; nothing existing changes.
    /// </summary>
    public partial class AddCertificateOrders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CertificateOrders",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ServiceId = table.Column<int>(type: "integer", nullable: false),
                    ServerId = table.Column<int>(type: "integer", nullable: false),
                    ProductCode = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    TermMonths = table.Column<int>(type: "integer", nullable: false),
                    ServiceReference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ProvisioningRef = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    PreviousProvisioningRef = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    CsrPem = table.Column<string>(type: "character varying(16000)", maxLength: 16000, nullable: true),
                    CommonName = table.Column<string>(type: "character varying(253)", maxLength: 253, nullable: true),
                    Sans = table.Column<string>(type: "jsonb", nullable: false),
                    DcvMethod = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    ApproverEmail = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    Organization = table.Column<string>(type: "jsonb", nullable: true),
                    ValidationSteps = table.Column<string>(type: "jsonb", nullable: false),
                    CertificatePem = table.Column<string>(type: "character varying(64000)", maxLength: 64000, nullable: true),
                    ChainPem = table.Column<string>(type: "character varying(64000)", maxLength: 64000, nullable: true),
                    SerialNumber = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    NotBefore = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    NotAfter = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    FailureCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CheckedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    NextCheckAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CertificateOrders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CertificateOrders_ClientServices_ServiceId",
                        column: x => x.ServiceId,
                        principalTable: "ClientServices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CertificateOrders_ServiceId",
                table: "CertificateOrders",
                column: "ServiceId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CertificateOrders_ServiceReference",
                table: "CertificateOrders",
                column: "ServiceReference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CertificateOrders_Status_NextCheckAt",
                table: "CertificateOrders",
                columns: new[] { "Status", "NextCheckAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CertificateOrders");
        }
    }
}
