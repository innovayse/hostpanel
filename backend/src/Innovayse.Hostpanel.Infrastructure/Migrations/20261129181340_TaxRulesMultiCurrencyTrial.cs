using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Innovayse.Hostpanel.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class TaxRulesMultiCurrencyTrial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TaxRules_Country_Region",
                table: "TaxRules");

            migrationBuilder.AlterColumn<string>(
                name: "Country",
                table: "TaxRules",
                type: "character varying(2)",
                maxLength: 2,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(2)",
                oldMaxLength: 2);

            migrationBuilder.AddColumn<string>(
                name: "AppliesTo",
                table: "TaxRules",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "All");

            // Rules made before tax types existed were all VAT, and they applied to every client; an empty string would
            // not read back as either enum.
            migrationBuilder.AddColumn<string>(
                name: "Type",
                table: "TaxRules",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Vat");

            migrationBuilder.AddColumn<decimal>(
                name: "TaxAmount",
                table: "InvoiceItems",
                type: "numeric(18,4)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "TaxRate",
                table: "InvoiceItems",
                type: "numeric(5,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "IsRateManual",
                table: "Currencies",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RateUpdatedAt",
                table: "Currencies",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TrialDays",
                table: "ClientServices",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_TaxRules_Country_Region_AppliesTo",
                table: "TaxRules",
                columns: new[] { "Country", "Region", "AppliesTo" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            // A trial used to end its length after the order (StartTrial ran at creation), so that length is the gap between
            // the two, capped at the product's trial days for a service whose CreatedAt was backdated. Without it a trial activated after this release would end at its activation (TrialDays 0).
            migrationBuilder.Sql("""
                UPDATE "ClientServices"
                SET "TrialDays" = LEAST(
                        GREATEST(0, ROUND(EXTRACT(EPOCH FROM (cs."TrialEndsAt" - cs."CreatedAt")) / 86400))::int,
                        COALESCE(p."TrialDays", 365))
                FROM "ClientServices" cs
                LEFT JOIN "Products" p ON p."Id" = cs."ProductId"
                WHERE cs."Id" = "ClientServices"."Id" AND cs."TrialStatus" IS NOT NULL AND cs."TrialEndsAt" IS NOT NULL;
                """);

            // The countdown of a trial now starts at activation: a trial not activated yet has no end, as the code leaves it.
            migrationBuilder.Sql("""
                UPDATE "ClientServices"
                SET "TrialEndsAt" = NULL
                WHERE "TrialStatus" = 'Active' AND "Status" = 'Pending';
                """);

            // Old invoices kept their tax only on the invoice. Share it over the lines the way Invoice.ShareTaxOverLines does:
            // each line takes the running total of the lines times the tax, rounded to the currency's minor unit, less what the
            // lines before it took, so the shares add up to the invoice's tax exactly.
            migrationBuilder.Sql("""
                WITH running AS (
                    SELECT ii."Id",
                           -- An imported invoice kept TaxRate 0 with the source's tax: its lines take the rate that tax
                           -- amounts to, as Invoice.ImportTotals gives them, capped at the column's limit.
                           CASE WHEN i."TaxRate" = 0 AND i."Tax" <> 0 AND i."SubTotal" <> 0
                                THEN LEAST(ROUND(i."Tax" * 100 / i."SubTotal", 2), 999.99)
                                ELSE i."TaxRate" END AS rate,
                           CASE WHEN SUM(ii."Amount") OVER w_all = 0 THEN 0
                                ELSE ROUND(i."Tax" * SUM(ii."Amount") OVER w_run / SUM(ii."Amount") OVER w_all,
                                           CASE WHEN UPPER(i."Currency") IN ('BIF','CLP','DJF','GNF','ISK','JPY','KMF','KRW','PYG',
                                                                             'RWF','UGX','UYI','VND','VUV','XAF','XOF','XPF') THEN 0
                                                WHEN UPPER(i."Currency") IN ('BHD','IQD','JOD','KWD','LYD','OMR','TND') THEN 3
                                                ELSE 2 END)
                           END AS run_tax,
                           ii."InvoiceId" AS invoice_id
                    FROM "InvoiceItems" ii
                    JOIN "Invoices" i ON i."Id" = ii."InvoiceId"
                    WINDOW w_all AS (PARTITION BY ii."InvoiceId"),
                           w_run AS (PARTITION BY ii."InvoiceId" ORDER BY ii."Id")
                ),
                shares AS (
                    SELECT "Id", rate,
                           run_tax - COALESCE(LAG(run_tax) OVER (PARTITION BY invoice_id ORDER BY "Id"), 0) AS amount
                    FROM running
                )
                UPDATE "InvoiceItems" ii
                SET "TaxRate" = s.rate, "TaxAmount" = s.amount
                FROM shares s
                WHERE s."Id" = ii."Id";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The old schema has no default (country-less) rule and one rule per place: rules only the new schema can hold
            // are removed, or restoring the NOT NULL country and the (Country, Region) index would fail.
            migrationBuilder.Sql("""
                DELETE FROM "TaxRules" WHERE "Country" IS NULL OR "AppliesTo" <> 'All';
                """);

            migrationBuilder.DropIndex(
                name: "IX_TaxRules_Country_Region_AppliesTo",
                table: "TaxRules");

            migrationBuilder.DropColumn(
                name: "AppliesTo",
                table: "TaxRules");

            migrationBuilder.DropColumn(
                name: "Type",
                table: "TaxRules");

            migrationBuilder.DropColumn(
                name: "TaxAmount",
                table: "InvoiceItems");

            migrationBuilder.DropColumn(
                name: "TaxRate",
                table: "InvoiceItems");

            migrationBuilder.DropColumn(
                name: "IsRateManual",
                table: "Currencies");

            migrationBuilder.DropColumn(
                name: "RateUpdatedAt",
                table: "Currencies");

            migrationBuilder.DropColumn(
                name: "TrialDays",
                table: "ClientServices");

            migrationBuilder.AlterColumn<string>(
                name: "Country",
                table: "TaxRules",
                type: "character varying(2)",
                maxLength: 2,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(2)",
                oldMaxLength: 2,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TaxRules_Country_Region",
                table: "TaxRules",
                columns: new[] { "Country", "Region" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);
        }
    }
}
