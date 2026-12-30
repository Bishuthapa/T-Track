using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TTrack.API.Platform.Data.Migrations
{
    /// <inheritdoc />
    public partial class NamesCompareByByte : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The key holds the column, so it is taken off while the collation changes. EF does not do this by itself.
            migrationBuilder.DropPrimaryKey(name: "PK_TransactionTag", schema: "money", table: "TransactionTag");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                schema: "money",
                table: "TransactionTag",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                collation: "Latin1_General_100_BIN2",
                oldClrType: typeof(string),
                oldType: "nvarchar(30)",
                oldMaxLength: 30,
                oldCollation: "Latin1_General_100_CI_AS_KS_WS_SC");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                schema: "money",
                table: "Category",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: false,
                collation: "Latin1_General_100_BIN2",
                oldClrType: typeof(string),
                oldType: "nvarchar(60)",
                oldMaxLength: 60,
                oldCollation: "Latin1_General_100_CI_AS_KS_WS_SC");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TransactionTag", schema: "money", table: "TransactionTag", columns: new[] { "TransactionId", "Name" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The key holds the column, so it is taken off while the collation changes. EF does not do this by itself.
            migrationBuilder.DropPrimaryKey(name: "PK_TransactionTag", schema: "money", table: "TransactionTag");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                schema: "money",
                table: "TransactionTag",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                collation: "Latin1_General_100_CI_AS_KS_WS_SC",
                oldClrType: typeof(string),
                oldType: "nvarchar(30)",
                oldMaxLength: 30,
                oldCollation: "Latin1_General_100_BIN2");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                schema: "money",
                table: "Category",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: false,
                collation: "Latin1_General_100_CI_AS_KS_WS_SC",
                oldClrType: typeof(string),
                oldType: "nvarchar(60)",
                oldMaxLength: 60,
                oldCollation: "Latin1_General_100_BIN2");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TransactionTag", schema: "money", table: "TransactionTag", columns: new[] { "TransactionId", "Name" });
        }
    }
}
