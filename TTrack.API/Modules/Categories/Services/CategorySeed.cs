using TTrack.API.Modules.Categories.Entities;

namespace TTrack.API.Modules.Categories.Services;

/// <summary>The default list (docs/modules/CATEGORIES.md). Order here is the order on screen.</summary>
internal static class CategorySeed
{
    internal sealed record Parent(CategoryKind Kind, string Name, params string[] Children);

    internal const string BankFeesName = "Bank & wallet fees";

    internal static readonly Parent[] All =
    [
        new(CategoryKind.Expense, "Food", "Groceries", "Restaurants", "Snacks & tea"),
        new(CategoryKind.Expense, "Transport", "Fuel", "Bus, taxi & Pathao", "Vehicle maintenance"),
        new(CategoryKind.Expense, "Housing", "Rent", "Repairs"),
        new(CategoryKind.Expense, "Utilities", "Electricity (NEA)", "Water (KUKL)", "Gas", "Internet", "Mobile recharge"),
        new(CategoryKind.Expense, "Health", "Medicine", "Doctor", "Insurance"),
        new(CategoryKind.Expense, "Education", "Fees", "Books", "Courses"),
        new(CategoryKind.Expense, "Shopping", "Clothes", "Electronics", "Household items"),
        new(CategoryKind.Expense, "Family", "Family support", "Gifts"),
        new(CategoryKind.Expense, "Festivals", "Dashain", "Tihar", "Other festivals"),
        new(CategoryKind.Expense, "Entertainment", "Subscriptions", "Movies", "Travel"),
        new(CategoryKind.Expense, "Finance", BankFeesName, "Interest paid", "Tax"),
        new(CategoryKind.Expense, "Other"),
        new(CategoryKind.Income, "Salary"),
        new(CategoryKind.Income, "Freelance & business"),
        new(CategoryKind.Income, "Interest & dividends"),
        new(CategoryKind.Income, "Remittance received"),
        new(CategoryKind.Income, "Gifts received"),
        new(CategoryKind.Income, "Refunds"),
        new(CategoryKind.Income, "Other income"),
    ];
}
