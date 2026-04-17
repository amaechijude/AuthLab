using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuthLab.Migrations
{
    /// <inheritdoc />
    public partial class Init2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "RefreshedOn",
                table: "OtpCodes",
                newName: "CreatedOn");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "CreatedOn",
                table: "OtpCodes",
                newName: "RefreshedOn");
        }
    }
}
