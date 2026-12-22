using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WeddingManager.Infraestructure.Migrations
{
    /// <inheritdoc />
    public partial class AddWeddingDefaultLanguage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DefaultLanguage",
                table: "Weddings",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "en");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DefaultLanguage",
                table: "Weddings");
        }
    }
}
