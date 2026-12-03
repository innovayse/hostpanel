using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Innovayse.Hostpanel.Infrastructure.Migrations
{
    /// <summary>
    /// Adds the configurable options a plan change request carries over to the new plan or drops, fixed when the request is
    /// made. Existing requests have none, which is what they were quoted with.
    /// </summary>
    public partial class AddServiceChangeRequestOptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ServiceChangeRequestOptions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ServiceChangeRequestId = table.Column<int>(type: "integer", nullable: false),
                    IsCarried = table.Column<bool>(type: "boolean", nullable: false),
                    ProductOptionGroupId = table.Column<int>(type: "integer", nullable: false),
                    ProductOptionId = table.Column<int>(type: "integer", nullable: true),
                    GroupName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    OptionName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    TextValue = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    RecurringAmount = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceChangeRequestOptions", x => x.Id);
                    table.CheckConstraint("CK_ServiceChangeRequestOptions_QuantityPositive", "\"Quantity\" >= 1");
                    table.CheckConstraint("CK_ServiceChangeRequestOptions_RecurringAmountNotNegative", "\"RecurringAmount\" >= 0");
                    table.ForeignKey(
                        name: "FK_ServiceChangeRequestOptions_ServiceChangeRequests_ServiceChangeRequestId",
                        column: x => x.ServiceChangeRequestId,
                        principalTable: "ServiceChangeRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ServiceChangeRequestOptions_ServiceChangeRequestId",
                table: "ServiceChangeRequestOptions",
                column: "ServiceChangeRequestId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "ServiceChangeRequestOptions");
        }
    }
}
