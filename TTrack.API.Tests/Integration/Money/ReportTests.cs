using System.Net;
using System.Net.Http.Json;
using TTrack.API.Modules.Transactions.Dtos;
using FluentAssertions;
using TTrack.API.Modules.Reports.Dtos;
using TTrack.API.Modules.Transactions.Entities;
using TTrack.API.Platform.Data;
using TTrack.API.Tests.Infrastructure;

namespace TTrack.API.Tests.Integration.Money;

[Collection("api")]
public sealed class ReportTests(ApiFixture fx) : IAsyncLifetime
{
    public Task InitializeAsync() => fx.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private static readonly DateOnly Jan1 = MoneyClient.Start;
    private static Task<ReportDto> ReportAsync(Session s, string extra = "", string from = "2026-01-01", string to = "2026-01-31") =>
        s.GetOkAsync<ReportDto>($"/api/v1/reports?from={from}&to={to}{extra}");

    [Fact]
    public async Task Totals_equal_the_transaction_list_and_leave_transfers_out()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var salary = await me.CategoryAsync("Salary");
        var groceries = await me.CategoryAsync("Groceries");
        var fuel = await me.CategoryAsync("Fuel");
        var cash = await me.AddAccountAsync("Cash", opening: 500);
        var bank = await me.AddAccountAsync("Bank");
        var usd = await me.AddAccountAsync("Dollars", currency: "USD");
        await me.AddAsync(new(TransactionType.Income, Jan1, 1000, bank.Id, CategoryId: salary));
        await me.AddAsync(new(TransactionType.Expense, Jan1, 40, cash.Id, CategoryId: groceries));
        await me.AddAsync(new(TransactionType.Expense, Jan1.AddDays(2), 60, cash.Id, CategoryId: groceries));
        await me.AddAsync(new(TransactionType.Expense, Jan1.AddDays(2), 30, cash.Id, CategoryId: fuel));
        await me.AddAsync(new(TransactionType.Expense, Jan1, 9, usd.Id, CategoryId: fuel)); // other currency: not summed
        await me.AddAsync(new(TransactionType.Expense, Jan1.AddDays(40), 7, cash.Id, CategoryId: fuel)); // next month
        await me.AddAsync(MoneyClient.Transfer(bank.Id, cash.Id, 200, fee: 5));

        var report = await ReportAsync(me);
        var list = await me.ListAsync("&from=2026-01-01&to=2026-01-31");

        report.Income.Should().Be(list.SumIncome).And.Be(1000);
        report.Expense.Should().Be(list.SumExpense).And.Be(135); // the fee counts, the transfer does not
        report.ExpenseByCategory.First().Should().Be(new CategoryTotalDto(groceries, 100));
        report.ExpenseByCategory.Sum(c => c.Total).Should().Be(report.Expense);
        report.Days.Select(d => d.Date).Should().Equal(Jan1, Jan1.AddDays(2));
        report.Days.Sum(d => d.Expense).Should().Be(report.Expense);
    }

    [Fact]
    public async Task Private_money_shows_only_to_its_owner_and_the_scope_and_net_worth_filters_apply()
    {
        var (owner, member) = await Family.CreateAsync(fx.Factory);
        var food = await owner.CategoryAsync("Groceries");
        var shared = await owner.AddAccountAsync("Shared");
        var secret = await member.AddAccountAsync("Secret", visibility: Visibility.Private);
        var club = await owner.AddAccountAsync("Club", inNetWorth: false);
        await owner.AddAsync(new(TransactionType.Expense, Jan1, 10, shared.Id, CategoryId: food));
        await member.AddAsync(new(TransactionType.Expense, Jan1, 99, secret.Id, CategoryId: food));
        await owner.AddAsync(new(TransactionType.Expense, Jan1, 3, club.Id, CategoryId: food));

        (await ReportAsync(owner)).Expense.Should().Be(13);
        (await ReportAsync(owner, "&netWorthOnly=true")).Expense.Should().Be(10);
        (await ReportAsync(member)).Expense.Should().Be(112);
        (await ReportAsync(member, "&scope=Me")).Expense.Should().Be(99);
    }

    [Fact]
    public async Task Spending_by_member_covers_shared_accounts_only_and_payees_are_ranked()
    {
        var (owner, member) = await Family.CreateAsync(fx.Factory);
        var food = await owner.CategoryAsync("Groceries");
        var shared = await owner.AddAccountAsync("Shared");
        var secret = await member.AddAccountAsync("Secret", visibility: Visibility.Private);
        await owner.AddAsync(new(TransactionType.Expense, Jan1, 10, shared.Id, CategoryId: food, Payee: "Bhatbhateni"));
        await member.AddAsync(new(TransactionType.Expense, Jan1, 25, shared.Id, CategoryId: food, Payee: "Corner shop"));
        await member.AddAsync(new(TransactionType.Expense, Jan1, 99, secret.Id, CategoryId: food, Payee: "Surprise"));

        var mine = await ReportAsync(owner);
        mine.SharedByMember.Select(m => m.Total).Should().Equal(25, 10);
        mine.TopPayees.Should().Equal(new NameTotalDto("Corner shop", 25), new NameTotalDto("Bhatbhateni", 10));
        (await ReportAsync(member)).SharedByMember.Sum(m => m.Total).Should().Be(35); // their private spending stays out
        (await ReportAsync(member)).TopPayees.First().Should().Be(new NameTotalDto("Surprise", 99));
    }

    [Fact]
    public async Task Net_worth_on_past_dates_follows_the_entries_and_hides_private_money()
    {
        var (owner, member) = await Family.CreateAsync(fx.Factory);
        var food = await owner.CategoryAsync("Groceries");
        var shared = await owner.AddAccountAsync("Shared", opening: 100);
        await member.AddAccountAsync("Secret", opening: 1000, visibility: Visibility.Private);
        await owner.AddAsync(new(TransactionType.Expense, Jan1.AddDays(40), 30, shared.Id, CategoryId: food));

        var url = "/api/v1/reports/net-worth?date=2026-01-31&date=2026-02-28";
        (await owner.GetOkAsync<List<NetWorthPointDto>>(url)).Select(x => x.Total).Should().Equal(100, 70);
        (await member.GetOkAsync<List<NetWorthPointDto>>(url)).Select(x => x.Total).Should().Equal(1100, 1070);
    }

    [Fact]
    public async Task Tags_are_saved_searched_and_reported_and_a_private_tag_stays_private()
    {
        var (owner, member) = await Family.CreateAsync(fx.Factory);
        var food = await owner.CategoryAsync("Groceries");
        var shared = await owner.AddAccountAsync("Shared");
        var secret = await member.AddAccountAsync("Secret", visibility: Visibility.Private);
        var lunch = await owner.AddAsync(new(TransactionType.Expense, Jan1, 10, shared.Id, CategoryId: food,
            Tags: ["#trip", " Trip ", "work", ""]));
        await member.AddAsync(new(TransactionType.Expense, Jan1, 99, secret.Id, CategoryId: food, Tags: ["surprise"]));

        lunch.Tags.Should().Equal("trip", "work");
        (await owner.GetOkAsync<List<string>>("/api/v1/tags")).Should().BeEquivalentTo("trip", "work");
        (await member.GetOkAsync<List<string>>("/api/v1/tags")).Should().BeEquivalentTo("trip", "work", "surprise");
        (await owner.ListAsync("&tag=trip")).Items.Should().ContainSingle(t => t.Id == lunch.Id);
        (await owner.ListAsync("&tag=surprise")).Items.Should().BeEmpty();
        (await ReportAsync(owner)).SpendingByTag.Should().Equal(new NameTotalDto("trip", 10), new NameTotalDto("work", 10));

        // Changing replaces the tags; delete and restore keeps them.
        var update = new SaveTransactionRequest(TransactionType.Expense, Jan1, 10, shared.Id, CategoryId: food, Tags: ["work", "home"]);
        (await owner.Client.PutAsJsonAsync($"/api/v1/transactions/{lunch.Id}", update, Family.Json)).EnsureSuccessStatusCode();
        (await owner.Client.DeleteAsync($"/api/v1/transactions/{lunch.Id}")).EnsureSuccessStatusCode();
        (await owner.PostOkAsync<TransactionDto>($"/api/v1/transactions/{lunch.Id}/restore", new { })).Tags.Should().Equal("home", "work");

        await (await owner.TryAddAsync(update with { Tags = [new string('x', 31)] })).ShouldFailOnAsync("tags");
    }

    [Fact]
    public async Task Tags_the_database_would_confuse_save_cleanly_respell_and_search_with_a_hash()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var food = await me.CategoryAsync("Groceries");
        var cash = await me.AddAccountAsync("Cash");
        var request = new SaveTransactionRequest(TransactionType.Expense, Jan1, 10, cash.Id, CategoryId: food,
            Tags: ["\U0001F389", "\U0001F382", "\u2705", "\u274C", "\u26FD", "\u26BD", "work", "Work", "home loan"]);

        var entry = await me.AddAsync(request);
        entry.Tags.Should().BeEquivalentTo("\U0001F389", "\U0001F382", "\u2705", "\u274C", "\u26FD", "\u26BD", "work", "home", "loan");

        var response = await me.Client.PutAsJsonAsync($"/api/v1/transactions/{entry.Id}", request with { Tags = ["Work"] }, Family.Json);
        response.EnsureSuccessStatusCode();
        (await me.GetOkAsync<TransactionDto>($"/api/v1/transactions/{entry.Id}")).Tags.Should().Equal("Work");
        (await me.ListAsync("&q=%23wor")).Items.Should().ContainSingle();

        // Byte-for-byte columns, but people still don't care about capitals.
        await me.AddAsync(request with { Tags = ["work"] });
        (await me.ListAsync("&tag=WORK")).Items.Should().HaveCount(2);
        (await me.ListAsync("&q=grocer")).Items.Should().HaveCount(2);
        (await me.GetOkAsync<List<string>>("/api/v1/tags?q=WOR")).Should().ContainSingle();
        (await ReportAsync(me)).SpendingByTag.Should().ContainSingle().Which.Total.Should().Be(20);
    }

    [Fact]
    public async Task Balance_corrections_are_reported_on_their_own()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var cash = await me.AddAccountAsync("Cash", opening: 100);
        await me.AddAsync(new(TransactionType.Adjustment, Jan1, 30, cash.Id, AdjustmentDirection: AdjustmentDirection.Decrease, Note: "count"));

        var report = await ReportAsync(me);

        report.Adjustments.Should().Be(-30);
        report.Expense.Should().Be(0);
    }

    [Fact]
    public async Task Another_members_private_corrections_stay_out()
    {
        var (owner, member) = await Family.CreateAsync(fx.Factory);
        var secret = await member.AddAccountAsync("Secret", opening: 100, visibility: Visibility.Private);
        await member.AddAsync(new(TransactionType.Adjustment, Jan1, 40, secret.Id, AdjustmentDirection: AdjustmentDirection.Decrease, Note: "count"));

        (await ReportAsync(owner)).Adjustments.Should().Be(0);
        (await ReportAsync(member)).Adjustments.Should().Be(-40);
    }

    [Theory]
    [InlineData("2026-02-01", "2026-01-01")]
    [InlineData("2025-01-01", "2026-12-31")]
    public async Task A_backwards_or_huge_period_is_refused(string from, string to)
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        (await me.Client.GetAsync($"/api/v1/reports?from={from}&to={to}")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
