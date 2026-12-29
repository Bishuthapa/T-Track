using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TTrack.API.Platform.Data.Migrations
{
    /// <inheritdoc />
    public partial class MoneyAccountsCategoriesTransactions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "money");

            migrationBuilder.CreateTable(
                name: "Account",
                schema: "money",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    Institution = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Currency = table.Column<string>(type: "nchar(3)", fixedLength: true, maxLength: 3, nullable: false),
                    OpeningBalance = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    OpeningDate = table.Column<DateOnly>(type: "date", nullable: false),
                    IncludeInNetWorth = table.Column<bool>(type: "bit", nullable: false),
                    IsArchived = table.Column<bool>(type: "bit", nullable: false),
                    OwnerUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Visibility = table.Column<int>(type: "int", nullable: false),
                    HouseholdId = table.Column<int>(type: "int", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Account", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Account_Household_HouseholdId",
                        column: x => x.HouseholdId,
                        principalSchema: "auth",
                        principalTable: "Household",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Category",
                schema: "money",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    ParentId = table.Column<int>(type: "int", nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsArchived = table.Column<bool>(type: "bit", nullable: false),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false),
                    SystemKey = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    HouseholdId = table.Column<int>(type: "int", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Category", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Category_Category_ParentId",
                        column: x => x.ParentId,
                        principalSchema: "money",
                        principalTable: "Category",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Category_Household_HouseholdId",
                        column: x => x.HouseholdId,
                        principalSchema: "auth",
                        principalTable: "Household",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Transactions",
                schema: "money",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Type = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    AccountId = table.Column<int>(type: "int", nullable: false),
                    ToAccountId = table.Column<int>(type: "int", nullable: true),
                    ToAmount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: true),
                    AdjustmentDirection = table.Column<int>(type: "int", nullable: true),
                    CategoryId = table.Column<int>(type: "int", nullable: true),
                    Payee = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    FeeForTransactionId = table.Column<int>(type: "int", nullable: true),
                    ClientRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    HouseholdId = table.Column<int>(type: "int", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Transactions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Transactions_Account_AccountId",
                        column: x => x.AccountId,
                        principalSchema: "money",
                        principalTable: "Account",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Transactions_Account_ToAccountId",
                        column: x => x.ToAccountId,
                        principalSchema: "money",
                        principalTable: "Account",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Transactions_Category_CategoryId",
                        column: x => x.CategoryId,
                        principalSchema: "money",
                        principalTable: "Category",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Transactions_Household_HouseholdId",
                        column: x => x.HouseholdId,
                        principalSchema: "auth",
                        principalTable: "Household",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Transactions_Transactions_FeeForTransactionId",
                        column: x => x.FeeForTransactionId,
                        principalSchema: "money",
                        principalTable: "Transactions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Account_HouseholdId",
                schema: "money",
                table: "Account",
                column: "HouseholdId");

            migrationBuilder.CreateIndex(
                name: "IX_Account_HouseholdId_OwnerUserId_Name",
                schema: "money",
                table: "Account",
                columns: new[] { "HouseholdId", "OwnerUserId", "Name" },
                unique: true,
                filter: "[IsArchived] = 0 AND [IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_Category_HouseholdId",
                schema: "money",
                table: "Category",
                column: "HouseholdId");

            migrationBuilder.CreateIndex(
                name: "IX_Category_HouseholdId_Kind_ParentId_Name",
                schema: "money",
                table: "Category",
                columns: new[] { "HouseholdId", "Kind", "ParentId", "Name" },
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_Category_ParentId",
                schema: "money",
                table: "Category",
                column: "ParentId");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_AccountId",
                schema: "money",
                table: "Transactions",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_CategoryId",
                schema: "money",
                table: "Transactions",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_FeeForTransactionId",
                schema: "money",
                table: "Transactions",
                column: "FeeForTransactionId");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_HouseholdId",
                schema: "money",
                table: "Transactions",
                column: "HouseholdId");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_HouseholdId_AccountId_Date",
                schema: "money",
                table: "Transactions",
                columns: new[] { "HouseholdId", "AccountId", "Date" });

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_HouseholdId_CategoryId_Date",
                schema: "money",
                table: "Transactions",
                columns: new[] { "HouseholdId", "CategoryId", "Date" });

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_HouseholdId_CreatedByUserId_ClientRequestId",
                schema: "money",
                table: "Transactions",
                columns: new[] { "HouseholdId", "CreatedByUserId", "ClientRequestId" },
                unique: true,
                filter: "[ClientRequestId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_HouseholdId_Date",
                schema: "money",
                table: "Transactions",
                columns: new[] { "HouseholdId", "Date" });

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_HouseholdId_ToAccountId_Date",
                schema: "money",
                table: "Transactions",
                columns: new[] { "HouseholdId", "ToAccountId", "Date" },
                filter: "[ToAccountId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_ToAccountId",
                schema: "money",
                table: "Transactions",
                column: "ToAccountId");

            migrationBuilder.RunSqlFile("vLedger_v1.sql");
            migrationBuilder.RunSqlFile("VisibleLedger_v1.sql");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP FUNCTION money.VisibleLedger;");
            migrationBuilder.Sql("DROP VIEW money.vLedger;");

            migrationBuilder.DropTable(
                name: "Transactions",
                schema: "money");

            migrationBuilder.DropTable(
                name: "Account",
                schema: "money");

            migrationBuilder.DropTable(
                name: "Category",
                schema: "money");
        }
    }
}
