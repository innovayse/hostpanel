using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Innovayse.Hostpanel.Infrastructure.Migrations
{
    /// <summary>
    /// Records on each cancellation request whether the request itself switched the service's end-of-cycle termination on, so
    /// withdrawing it (the new <c>Withdrawn</c> status, stored in the existing string column) switches off only what it set.
    /// Requests that exist already get <c>false</c>: withdrawing one leaves the service's termination setting as it is.
    /// </summary>
    public partial class AddCancellationRequestSetAutoTerminate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "SetAutoTerminate",
                table: "CancellationRequests",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SetAutoTerminate",
                table: "CancellationRequests");
        }
    }
}
