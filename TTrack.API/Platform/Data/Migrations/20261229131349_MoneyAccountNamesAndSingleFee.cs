using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TTrack.API.Platform.Data.Migrations
{
    /// <inheritdoc />
    public partial class MoneyAccountNamesAndSingleFee : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Transactions_FeeForTransactionId",
                schema: "money",
                table: "Transactions");

            migrationBuilder.DropIndex(
                name: "IX_Account_HouseholdId_OwnerUserId_Name",
                schema: "money",
                table: "Account");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_FeeForTransactionId",
                schema: "money",
                table: "Transactions",
                column: "FeeForTransactionId",
                unique: true,
                filter: "[FeeForTransactionId] IS NOT NULL AND [IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_Account_HouseholdId_OwnerUserId_Visibility_Name",
                schema: "money",
                table: "Account",
                columns: new[] { "HouseholdId", "OwnerUserId", "Visibility", "Name" },
                unique: true,
                filter: "[IsArchived] = 0 AND [IsDeleted] = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Transactions_FeeForTransactionId",
                schema: "money",
                table: "Transactions");

            migrationBuilder.DropIndex(
                name: "IX_Account_HouseholdId_OwnerUserId_Visibility_Name",
                schema: "money",
                table: "Account");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_FeeForTransactionId",
                schema: "money",
                table: "Transactions",
                column: "FeeForTransactionId");

            migrationBuilder.CreateIndex(
                name: "IX_Account_HouseholdId_OwnerUserId_Name",
                schema: "money",
                table: "Account",
                columns: new[] { "HouseholdId", "OwnerUserId", "Name" },
                unique: true,
                filter: "[IsArchived] = 0 AND [IsDeleted] = 0");
        }
    }
}
