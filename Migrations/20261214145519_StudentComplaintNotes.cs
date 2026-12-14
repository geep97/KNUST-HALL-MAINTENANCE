using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KnustHallMaintenance.Migrations
{
    /// <inheritdoc />
    public partial class StudentComplaintNotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "UpdatedById",
                table: "ComplaintUpdates",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "StudentAuthorId",
                table: "ComplaintUpdates",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ComplaintUpdates_StudentAuthorId",
                table: "ComplaintUpdates",
                column: "StudentAuthorId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ComplaintUpdates_SingleAuthor",
                table: "ComplaintUpdates",
                sql: "([UpdatedById] IS NOT NULL AND [StudentAuthorId] IS NULL) OR ([UpdatedById] IS NULL AND [StudentAuthorId] IS NOT NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_ComplaintUpdates_Students_StudentAuthorId",
                table: "ComplaintUpdates",
                column: "StudentAuthorId",
                principalTable: "Students",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ComplaintUpdates_Students_StudentAuthorId",
                table: "ComplaintUpdates");

            migrationBuilder.DropIndex(
                name: "IX_ComplaintUpdates_StudentAuthorId",
                table: "ComplaintUpdates");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ComplaintUpdates_SingleAuthor",
                table: "ComplaintUpdates");

            migrationBuilder.DropColumn(
                name: "StudentAuthorId",
                table: "ComplaintUpdates");

            migrationBuilder.AlterColumn<int>(
                name: "UpdatedById",
                table: "ComplaintUpdates",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);
        }
    }
}
