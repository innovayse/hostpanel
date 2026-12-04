using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Innovayse.Hostpanel.Infrastructure.Migrations
{
    /// <summary>
    /// Adds the configurable options chosen on an order line (<c>OrderItemOptions</c>) and the ones a service runs with
    /// (<c>ServiceOptions</c>), each a snapshot of the catalogue's names and the amounts sold.
    /// </summary>
    public partial class AddConfigurableOptionSelections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OrderItemOptions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OrderItemId = table.Column<int>(type: "integer", nullable: false),
                    ProductOptionGroupId = table.Column<int>(type: "integer", nullable: false),
                    ProductOptionId = table.Column<int>(type: "integer", nullable: true),
                    GroupName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    OptionName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    TextValue = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    RecurringAmount = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                    SetupAmount = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderItemOptions", x => x.Id);
                    table.CheckConstraint("CK_OrderItemOptions_AmountsNotNegative", "\"RecurringAmount\" >= 0 AND \"SetupAmount\" >= 0");
                    table.CheckConstraint("CK_OrderItemOptions_QuantityPositive", "\"Quantity\" >= 1");
                    table.ForeignKey(
                        name: "FK_OrderItemOptions_OrderItems_OrderItemId",
                        column: x => x.OrderItemId,
                        principalTable: "OrderItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ServiceOptions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ClientServiceId = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_ServiceOptions", x => x.Id);
                    table.CheckConstraint("CK_ServiceOptions_QuantityPositive", "\"Quantity\" >= 1");
                    table.CheckConstraint("CK_ServiceOptions_RecurringAmountNotNegative", "\"RecurringAmount\" >= 0");
                    table.ForeignKey(
                        name: "FK_ServiceOptions_ClientServices_ClientServiceId",
                        column: x => x.ClientServiceId,
                        principalTable: "ClientServices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrderItemOptions_OrderItemId_ProductOptionGroupId",
                table: "OrderItemOptions",
                columns: new[] { "OrderItemId", "ProductOptionGroupId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ServiceOptions_ClientServiceId_ProductOptionGroupId",
                table: "ServiceOptions",
                columns: new[] { "ClientServiceId", "ProductOptionGroupId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OrderItemOptions");

            migrationBuilder.DropTable(
                name: "ServiceOptions");
        }
    }
}
