using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KnustHallMaintenance.Migrations
{
    /// <inheritdoc />
    public partial class QrLocationsAndRepairPhotos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "RoomNumber",
                table: "Complaints",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AddColumn<int>(
                name: "Kind",
                table: "ComplaintPhotos",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "ReportLocations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    Hall = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReportLocations", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Complaints_Hall_RoomNumber_Category_DateCreated",
                table: "Complaints",
                columns: new[] { "Hall", "RoomNumber", "Category", "DateCreated" });

            migrationBuilder.CreateIndex(
                name: "IX_ReportLocations_Code",
                table: "ReportLocations",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReportLocations_Hall_Name",
                table: "ReportLocations",
                columns: new[] { "Hall", "Name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ReportLocations");

            migrationBuilder.DropIndex(
                name: "IX_Complaints_Hall_RoomNumber_Category_DateCreated",
                table: "Complaints");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "ComplaintPhotos");

            migrationBuilder.AlterColumn<string>(
                name: "RoomNumber",
                table: "Complaints",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);
        }
    }
}
