using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TTrack.API.Modules.Budgets.Dtos;
using TTrack.API.Modules.Categories.Dtos;
using TTrack.API.Modules.Reports.Dtos;
using TTrack.API.Modules.Transactions.Entities;
using TTrack.API.Platform.Data;
using TTrack.API.Platform.Household;
using TTrack.API.Platform.Household.Entities;
using TTrack.API.Tests.Infrastructure;

namespace TTrack.API.Tests.Integration.Money;

[Collection("api")]
public sealed class BudgetTests(ApiFixture fx) : IAsyncLifetime
{
    public Task InitializeAsync() => fx.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private static readonly DateOnly Jan = MoneyClient.Start;
    private static readonly DateOnly Feb = Jan.AddMonths(1);
    private static readonly DateOnly Mar = Jan.AddMonths(2);

    private static string Url(DateOnly date, BudgetScope scope = BudgetScope.Household, string rest = "") =>
        $"/api/v1/budgets/{date:yyyy-MM-dd}{rest}?scope={scope}";

    private static Task<BudgetDto> GetAsync(Session s, DateOnly date, BudgetScope scope = BudgetScope.Household) =>
        s.GetOkAsync<BudgetDto>(Url(date, scope));

    private static Task<HttpResponseMessage> TrySaveAsync(Session s, DateOnly date, SaveBudgetRequest request, BudgetScope scope = BudgetScope.Household) =>
        s.Client.PutAsJsonAsync(Url(date, scope), request, Family.Json);

    private static async Task<BudgetDto> SaveAsync(Session s, DateOnly date, SaveBudgetRequest request, BudgetScope scope = BudgetScope.Household)
    {
        var response = await TrySaveAsync(s, date, request, scope);
        response.IsSuccessStatusCode.Should().BeTrue(await response.Content.ReadAsStringAsync());
        return await response.ReadAsync<BudgetDto>();
    }

    private static SaveBudgetRequest Plan(params SaveBudgetLine[] lines) => new(null, lines);

    [Fact]
    public async Task Spent_equals_the_category_report_and_a_parent_line_covers_its_subcategories()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var food = await me.CategoryAsync("Food");
        var groceries = await me.CategoryAsync("Groceries");
        var fuel = await me.CategoryAsync("Fuel");
        var cash = await me.AddAccountAsync("Cash");
        await me.AddAsync(new(TransactionType.Expense, Jan, 40, cash.Id, CategoryId: groceries));
        await me.AddAsync(new(TransactionType.Expense, Jan.AddDays(30), 5, cash.Id, CategoryId: food));
        await me.AddAsync(new(TransactionType.Expense, Jan, 30, cash.Id, CategoryId: fuel));
        await me.AddAsync(new(TransactionType.Expense, Feb, 999, cash.Id, CategoryId: groceries)); // next month

        var budget = await SaveAsync(me, Jan.AddDays(14), Plan(new SaveBudgetLine(food, 100)));
        var report = await me.GetOkAsync<ReportDto>("/api/v1/reports?from=2026-01-01&to=2026-01-31");

        (budget.From, budget.To).Should().Be((Jan, Feb.AddDays(-1)));
        budget.Lines.Should().Equal(new BudgetLineDto(food, 100, false, 0, 45, 55));
        budget.Unbudgeted.Should().Equal(new CategoryTotalDto(fuel, 30));
        budget.TotalSpent.Should().Be(report.Expense).And.Be(75);
        (budget.Limit, budget.Spent, budget.Left).Should().Be((100m, 45m, 55m));
    }

    [Fact]
    public async Task A_cap_counts_every_expense()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var cash = await me.AddAccountAsync("Cash");
        await me.AddAsync(new(TransactionType.Expense, Jan, 30, cash.Id, CategoryId: await me.CategoryAsync("Fuel")));

        var budget = await SaveAsync(me, Jan, new SaveBudgetRequest(20, []));

        (budget.Limit, budget.Spent, budget.Left).Should().Be((20m, 30m, -10m));
    }

    [Fact]
    public async Task Lines_that_would_count_money_twice_or_make_no_sense_are_refused()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var food = await me.CategoryAsync("Food");
        var groceries = await me.CategoryAsync("Groceries");

        foreach (var lines in new SaveBudgetLine[][]
        {
            [new(food, 100), new(groceries, 50)],
            [new(await me.CategoryAsync("Salary"), 100)],
            [new(food, 0)],
            [new(food, 1), new(food, 2)],
            [new(999_999, 1)],
            [null!],
        })
            await (await TrySaveAsync(me, Jan, new SaveBudgetRequest(null, lines))).ShouldFailOnAsync("lines");
    }

    [Fact]
    public async Task Rollover_carries_what_was_left_or_overspent_month_after_month()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var fuel = await me.CategoryAsync("Fuel");
        var cash = await me.AddAccountAsync("Cash");
        var line = new SaveBudgetLine(fuel, 100, Rollover: true);
        foreach (var month in new[] { Jan, Feb, Mar }) await SaveAsync(me, month, Plan(line));
        await me.AddAsync(new(TransactionType.Expense, Jan, 30, cash.Id, CategoryId: fuel));
        await me.AddAsync(new(TransactionType.Expense, Feb, 250, cash.Id, CategoryId: fuel));

        (await GetAsync(me, Jan)).Lines.Single().Carried.Should().Be(0);
        (await GetAsync(me, Feb)).Lines.Single().Carried.Should().Be(70);
        var march = await GetAsync(me, Mar);
        march.Lines.Single().Should().Be(new BudgetLineDto(fuel, 100, true, -80, 0, 20));
        march.Limit.Should().Be(20);
    }

    [Fact]
    public async Task Last_month_can_be_copied_once()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var fuel = await me.CategoryAsync("Fuel");
        await SaveAsync(me, Jan, new SaveBudgetRequest(500, [new(fuel, 100, true)]));
        (await GetAsync(me, Feb)).Should().Match<BudgetDto>(b => !b.Exists && b.CanCopy);

        var copy = await me.PostOkAsync<BudgetDto>(Url(Feb, rest: "/copy-from-previous"), new { });
        var again = await me.Client.PostAsync(Url(Feb, rest: "/copy-from-previous"), null);

        copy.Cap.Should().Be(500);
        copy.Lines.Single().Should().Match<BudgetLineDto>(l => l.CategoryId == fuel && l.Limit == 100 && l.Rollover);
        again.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task The_household_budget_never_shows_private_money_and_a_personal_one_is_only_its_owners()
    {
        var (owner, member) = await Family.CreateAsync(fx.Factory);
        var fuel = await owner.CategoryAsync("Fuel");
        var shared = await owner.AddAccountAsync("Shared");
        var secret = await member.AddAccountAsync("Secret", visibility: Visibility.Private);
        await owner.AddAsync(new(TransactionType.Expense, Jan, 10, shared.Id, CategoryId: fuel));
        await member.AddAsync(new(TransactionType.Expense, Jan, 99, secret.Id, CategoryId: fuel));

        await SaveAsync(owner, Jan, Plan(new SaveBudgetLine(fuel, 100)));
        await SaveAsync(member, Jan, Plan(new SaveBudgetLine(fuel, 500)), BudgetScope.Personal);

        (await GetAsync(owner, Jan)).Spent.Should().Be(10);
        (await GetAsync(member, Jan)).Should().Match<BudgetDto>(b => b.Spent == 10 && !b.CanEdit);
        (await GetAsync(member, Jan, BudgetScope.Personal)).Should().Match<BudgetDto>(b => b.Spent == 99 && b.Limit == 500);
        (await GetAsync(owner, Jan, BudgetScope.Personal)).Should().Match<BudgetDto>(b => !b.Exists && b.Spent == 0 && b.TotalSpent == 10);
        (await TrySaveAsync(member, Jan, Plan())).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Merging_categories_moves_their_limits_along_private_budgets_too()
    {
        var (owner, member) = await Family.CreateAsync(fx.Factory);
        var fuel = await owner.CategoryAsync("Fuel");
        var rent = await owner.CategoryAsync("Rent");
        await SaveAsync(owner, Jan, Plan(new SaveBudgetLine(fuel, 100), new SaveBudgetLine(rent, 500)));
        await SaveAsync(member, Jan, Plan(new SaveBudgetLine(fuel, 70)), BudgetScope.Personal);

        (await owner.Client.PostAsync($"/api/v1/categories/{fuel}/merge-into/{rent}", null)).EnsureSuccessStatusCode();

        (await GetAsync(owner, Jan)).Lines.Single().Should().Match<BudgetLineDto>(l => l.CategoryId == rent && l.Limit == 600);
        (await GetAsync(member, Jan, BudgetScope.Personal)).Lines.Single().Should().Match<BudgetLineDto>(l => l.CategoryId == rent && l.Limit == 70);
    }

    [Fact]
    public async Task Saving_after_the_budget_month_setting_changed_leaves_the_budget_in_its_month()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        await SaveAsync(me, Jan.AddMonths(-1), new SaveBudgetRequest(100, []));
        await SaveAsync(me, Jan, new SaveBudgetRequest(200, []));

        await SetMonthAsync(me, BudgetMonthMode.FromDay, 25);
        await SaveAsync(me, Jan, new SaveBudgetRequest(250, []));
        await SetMonthAsync(me, BudgetMonthMode.AdMonth, null);

        (await GetAsync(me, Jan)).Cap.Should().Be(250);
        (await GetAsync(me, Jan.AddMonths(-1))).Cap.Should().Be(100);
    }

    private static async Task SetMonthAsync(Session s, BudgetMonthMode mode, int? startDay)
    {
        var settings = new HouseholdSettingsDto("NPR", "Asia/Kathmandu", mode, startDay, true);
        (await s.Client.PutAsJsonAsync("/api/v1/household/settings", settings, Family.Json)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Copying_and_merging_never_list_a_category_beside_its_parent()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var food = await me.CategoryAsync("Food");
        var groceries = await me.CategoryAsync("Groceries");
        var fuel = await me.CategoryAsync("Fuel");
        var rent = await me.CategoryAsync("Rent");
        await SaveAsync(me, Jan, Plan(new SaveBudgetLine(food, 100), new SaveBudgetLine(rent, 40), new SaveBudgetLine(fuel, 7)));

        // Rent moves under Food: January now lists both, and the copy puts them together.
        (await me.Client.PutAsJsonAsync($"/api/v1/categories/{rent}", new UpdateCategoryRequest("Rent", food), Family.Json))
            .EnsureSuccessStatusCode();
        var copy = await me.PostOkAsync<BudgetDto>(Url(Feb, rest: "/copy-from-previous"), new { });
        copy.Lines.Select(l => (l.CategoryId, l.Limit)).Should().BeEquivalentTo([(food, 140m), (fuel, 7m)]);

        // Merging Fuel into a subcategory of Food does the same to a budget that already has Food.
        (await me.Client.PostAsync($"/api/v1/categories/{fuel}/merge-into/{groceries}", null)).EnsureSuccessStatusCode();
        (await GetAsync(me, Feb)).Lines.Select(l => (l.CategoryId, l.Limit)).Should().Equal((food, 147m));
    }

    [Fact]
    public async Task A_copy_with_nothing_left_to_copy_says_so()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var fuel = await me.CategoryAsync("Fuel");
        await SaveAsync(me, Jan, Plan(new SaveBudgetLine(fuel, 100)));
        (await me.Client.PostAsync($"/api/v1/categories/{fuel}/archive", null)).EnsureSuccessStatusCode();

        var copy = await me.Client.PostAsync(Url(Feb, rest: "/copy-from-previous"), null);

        copy.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await GetAsync(me, Feb)).Exists.Should().BeFalse();
    }

    [Fact]
    public async Task Changing_only_a_line_counts_as_changing_the_budget()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var fuel = await me.CategoryAsync("Fuel");
        await SaveAsync(me, Jan, Plan(new SaveBudgetLine(fuel, 100)));

        fx.Clock.Advance(TimeSpan.FromMinutes(10));
        var before = fx.Clock.UtcNow.AddMinutes(-1);
        await SaveAsync(me, Jan, Plan(new SaveBudgetLine(fuel, 120)));

        using var scope = fx.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Budgets.IgnoreQueryFilters().SingleAsync()).UpdatedAt.Should().BeAfter(before);
    }

    [Fact]
    public async Task A_salary_day_household_budgets_from_that_day()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        await SetMonthAsync(me, BudgetMonthMode.FromDay, 25);

        var budget = await GetAsync(me, Feb.AddDays(9));

        (budget.From, budget.To).Should().Be((new DateOnly(2026, 1, 25), new DateOnly(2026, 2, 24)));
    }
}
