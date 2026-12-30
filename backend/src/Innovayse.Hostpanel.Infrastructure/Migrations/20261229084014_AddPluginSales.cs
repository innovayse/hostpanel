using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Innovayse.Hostpanel.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPluginSales : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_FulfilmentRecords_InvoiceId_PluginId_Kind",
                table: "FulfilmentRecords");

            migrationBuilder.AddColumn<bool>(
                name: "IsOfferRemoved",
                table: "Products",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsOneTime",
                table: "Products",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "OfferKey",
                table: "Products",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OwnerPluginId",
                table: "Products",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OwnerPluginId",
                table: "ProductGroups",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsOneTime",
                table: "InvoiceItems",
                type: "boolean",
                nullable: true,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Sequence",
                table: "FulfilmentRecords",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "IsOneTime",
                table: "ClientServices",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_Products_OwnerPluginId_OfferKey",
                table: "Products",
                columns: new[] { "OwnerPluginId", "OfferKey" },
                unique: true,
                filter: "\"OwnerPluginId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ProductGroups_OwnerPluginId",
                table: "ProductGroups",
                column: "OwnerPluginId",
                unique: true,
                filter: "\"OwnerPluginId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_FulfilmentRecords_InvoiceId_PluginId_Kind_Sequence",
                table: "FulfilmentRecords",
                columns: new[] { "InvoiceId", "PluginId", "Kind", "Sequence" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Products_OwnerPluginId_OfferKey",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_ProductGroups_OwnerPluginId",
                table: "ProductGroups");

            migrationBuilder.DropIndex(
                name: "IX_FulfilmentRecords_InvoiceId_PluginId_Kind_Sequence",
                table: "FulfilmentRecords");

            migrationBuilder.DropColumn(
                name: "IsOfferRemoved",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "IsOneTime",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "OfferKey",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "OwnerPluginId",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "OwnerPluginId",
                table: "ProductGroups");

            migrationBuilder.DropColumn(
                name: "IsOneTime",
                table: "InvoiceItems");

            migrationBuilder.DropColumn(
                name: "Sequence",
                table: "FulfilmentRecords");

            migrationBuilder.DropColumn(
                name: "IsOneTime",
                table: "ClientServices");

            migrationBuilder.CreateIndex(
                name: "IX_FulfilmentRecords_InvoiceId_PluginId_Kind",
                table: "FulfilmentRecords",
                columns: new[] { "InvoiceId", "PluginId", "Kind" },
                unique: true);
        }
    }
}
