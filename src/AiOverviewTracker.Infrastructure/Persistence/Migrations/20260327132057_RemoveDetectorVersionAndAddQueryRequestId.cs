using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AiOverviewTracker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveDetectorVersionAndAddQueryRequestId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DetectorVersion",
                table: "checks");

            migrationBuilder.AddColumn<string>(
                name: "RequestId",
                table: "queries",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RequestId",
                table: "queries");

            migrationBuilder.AddColumn<string>(
                name: "DetectorVersion",
                table: "checks",
                type: "text",
                nullable: true);
        }
    }
}
