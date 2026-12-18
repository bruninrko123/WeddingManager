using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WeddingManager.Infraestructure.Migrations
{
    /// <inheritdoc />
    public partial class AddApplicationErrorTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ApplicationErrors",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ErrorId = table.Column<Guid>(type: "uuid", nullable: false),
                    TraceId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    OccurredAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExceptionType = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    ErrorCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    HttpStatusCode = table.Column<int>(type: "integer", nullable: false),
                    HttpMethod = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    RequestPath = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Message = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    StackTrace = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                    DiagnosticsJson = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationErrors", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationErrors_ErrorCode",
                table: "ApplicationErrors",
                column: "ErrorCode");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationErrors_ErrorId",
                table: "ApplicationErrors",
                column: "ErrorId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationErrors_OccurredAt",
                table: "ApplicationErrors",
                column: "OccurredAt");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationErrors_TraceId",
                table: "ApplicationErrors",
                column: "TraceId");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationErrors_UserId",
                table: "ApplicationErrors",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ApplicationErrors");
        }
    }
}
