using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TTrack.API.Platform.Data.Migrations
{
    /// <inheritdoc />
    public partial class CategoryColorAndIcon : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Color",
                schema: "money",
                table: "Category",
                type: "nvarchar(7)",
                maxLength: 7,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Icon",
                schema: "money",
                table: "Category",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Color",
                schema: "money",
                table: "Category");

            migrationBuilder.DropColumn(
                name: "Icon",
                schema: "money",
                table: "Category");
        }
    }
}
