using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WeddingManager.Infraestructure.Migrations
{
    /// <inheritdoc />
    public partial class AddWeddingGuestsAndAttendance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AllowEditsBeforeDeadline",
                table: "Weddings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ConfirmDeadline",
                table: "Weddings",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ConfirmEnabled",
                table: "Weddings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "ConfirmMessage",
                table: "Weddings",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DefaultPhoneCountryCode",
                table: "Weddings",
                type: "character varying(8)",
                maxLength: 8,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InviteMessageTemplate",
                table: "Weddings",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReminderMessageTemplate",
                table: "Weddings",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "GuestCustomFields",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WeddingId = table.Column<Guid>(type: "uuid", nullable: false),
                    Key = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Label = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    DefaultValue = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    DisplayOrder = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GuestCustomFields", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GuestCustomFields_Weddings_WeddingId",
                        column: x => x.WeddingId,
                        principalTable: "Weddings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GuestGroups",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WeddingId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    ContactName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Phone = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    Side = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    ConfirmCode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    InviteSentAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastRespondedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    GuestNote = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CustomValues = table.Column<string>(type: "jsonb", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GuestGroups", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GuestGroups_Weddings_WeddingId",
                        column: x => x.WeddingId,
                        principalTable: "Weddings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Guests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GuestGroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    FullName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    AgeGroup = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    AttendanceStatus = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    ResponseSource = table.Column<int>(type: "integer", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    DietaryNotes = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    IsPlusOne = table.Column<bool>(type: "boolean", nullable: false),
                    DisplayOrder = table.Column<int>(type: "integer", nullable: false),
                    RespondedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Guests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Guests_GuestGroups_GuestGroupId",
                        column: x => x.GuestGroupId,
                        principalTable: "GuestGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Guests_Users_UpdatedByUserId",
                        column: x => x.UpdatedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GuestCustomFields_WeddingId_Key",
                table: "GuestCustomFields",
                columns: new[] { "WeddingId", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GuestGroups_ConfirmCode",
                table: "GuestGroups",
                column: "ConfirmCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GuestGroups_WeddingId",
                table: "GuestGroups",
                column: "WeddingId");

            migrationBuilder.CreateIndex(
                name: "IX_Guests_GuestGroupId",
                table: "Guests",
                column: "GuestGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_Guests_UpdatedByUserId",
                table: "Guests",
                column: "UpdatedByUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GuestCustomFields");

            migrationBuilder.DropTable(
                name: "Guests");

            migrationBuilder.DropTable(
                name: "GuestGroups");

            migrationBuilder.DropColumn(
                name: "AllowEditsBeforeDeadline",
                table: "Weddings");

            migrationBuilder.DropColumn(
                name: "ConfirmDeadline",
                table: "Weddings");

            migrationBuilder.DropColumn(
                name: "ConfirmEnabled",
                table: "Weddings");

            migrationBuilder.DropColumn(
                name: "ConfirmMessage",
                table: "Weddings");

            migrationBuilder.DropColumn(
                name: "DefaultPhoneCountryCode",
                table: "Weddings");

            migrationBuilder.DropColumn(
                name: "InviteMessageTemplate",
                table: "Weddings");

            migrationBuilder.DropColumn(
                name: "ReminderMessageTemplate",
                table: "Weddings");
        }
    }
}
