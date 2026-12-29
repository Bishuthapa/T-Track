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

            // The old index has no Visibility, so a Shared and a Private account of one person can't both keep a name.
            // The Shared one gets its id added: "Savings (12)".
            migrationBuilder.Sql("""
                UPDATE s SET Name = CONCAT(LEFT(s.Name, 80), ' (', s.Id, ')')
                FROM money.Account s
                INNER JOIN money.Account p ON p.HouseholdId = s.HouseholdId AND p.OwnerUserId = s.OwnerUserId AND p.Name = s.Name
                WHERE s.Visibility = 0 AND s.IsArchived = 0 AND s.IsDeleted = 0
                  AND p.Visibility = 1 AND p.IsArchived = 0 AND p.IsDeleted = 0;
                """);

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
