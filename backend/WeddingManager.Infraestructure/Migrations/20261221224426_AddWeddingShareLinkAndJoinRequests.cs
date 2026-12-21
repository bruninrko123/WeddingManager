using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WeddingManager.Infraestructure.Migrations
{
    /// <inheritdoc />
    public partial class AddWeddingShareLinkAndJoinRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ShareLinkCode",
                table: "Weddings",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ShareLinkEnabled",
                table: "Weddings",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ShareLinkUpdatedAt",
                table: "Weddings",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "WeddingJoinRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WeddingId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    RequestedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ReviewedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ReviewedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    AssignedRole = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WeddingJoinRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WeddingJoinRequests_Users_ReviewedByUserId",
                        column: x => x.ReviewedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WeddingJoinRequests_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_WeddingJoinRequests_Weddings_WeddingId",
                        column: x => x.WeddingId,
                        principalTable: "Weddings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Weddings_ShareLinkCode",
                table: "Weddings",
                column: "ShareLinkCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WeddingJoinRequests_ReviewedByUserId",
                table: "WeddingJoinRequests",
                column: "ReviewedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_WeddingJoinRequests_UserId",
                table: "WeddingJoinRequests",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_WeddingJoinRequests_WeddingId_Status_RequestedAt",
                table: "WeddingJoinRequests",
                columns: new[] { "WeddingId", "Status", "RequestedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_WeddingJoinRequests_WeddingId_UserId",
                table: "WeddingJoinRequests",
                columns: new[] { "WeddingId", "UserId" },
                unique: true,
                filter: "\"Status\" = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WeddingJoinRequests");

            migrationBuilder.DropIndex(
                name: "IX_Weddings_ShareLinkCode",
                table: "Weddings");

            migrationBuilder.DropColumn(
                name: "ShareLinkCode",
                table: "Weddings");

            migrationBuilder.DropColumn(
                name: "ShareLinkEnabled",
                table: "Weddings");

            migrationBuilder.DropColumn(
                name: "ShareLinkUpdatedAt",
                table: "Weddings");
        }
    }
}
