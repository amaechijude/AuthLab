using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuthLab.Migrations
{
    /// <inheritdoc />
    public partial class oauthAccount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "RetryAttempt",
                table: "OtpCodes",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "UserEmail",
                table: "OtpCodes",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "OauthAccounts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "text", nullable: false),
                    ProviderUserSubject = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OauthAccounts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OauthAccounts_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OauthAccounts_Provider_ProviderUserSubject",
                table: "OauthAccounts",
                columns: new[] { "Provider", "ProviderUserSubject" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OauthAccounts_UserId",
                table: "OauthAccounts",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OauthAccounts");

            migrationBuilder.DropColumn(
                name: "RetryAttempt",
                table: "OtpCodes");

            migrationBuilder.DropColumn(
                name: "UserEmail",
                table: "OtpCodes");
        }
    }
}
