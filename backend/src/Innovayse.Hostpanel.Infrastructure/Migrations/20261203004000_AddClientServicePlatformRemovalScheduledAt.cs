using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Innovayse.Hostpanel.Infrastructure.Migrations
{
    /// <summary>
    /// Adds <c>ClientServices.PlatformRemovalScheduledAt</c>: when a virtual server platform removes a terminated server that it keeps
    /// until the end of the paid term. Nullable, so every existing service stays valid and none has a date.
    /// </summary>
    public partial class AddClientServicePlatformRemovalScheduledAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PlatformRemovalScheduledAt",
                table: "ClientServices",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PlatformRemovalScheduledAt",
                table: "ClientServices");
        }
    }
}
