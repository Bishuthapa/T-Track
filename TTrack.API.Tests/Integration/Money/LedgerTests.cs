using System.Net.Http.Json;
using Bogus;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using TTrack.API.Modules.Accounts.Dtos;
using TTrack.API.Modules.Transactions.Dtos;
using TTrack.API.Modules.Transactions.Entities;
using TTrack.API.Platform.Data;
using TTrack.API.Tests.Infrastructure;
using static TTrack.API.Tests.Infrastructure.MoneyClient;

namespace TTrack.API.Tests.Integration.Money;

/// <summary>Phase 1 exit criteria: the money is right (CONVENTIONS Rule 3, TESTING.md "money truth").</summary>
[Collection("api")]
public sealed class LedgerTests(ApiFixture fx) : IAsyncLifetime
{
    public Task InitializeAsync() => fx.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task A_thousand_random_entries_give_exactly_the_hand_summed_balances()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var random = new Randomizer(20261229); // fixed seed: a failure is reproducible
        var accounts = new List<AccountDto>();
        for (var i = 0; i < 5; i++) accounts.Add(await me.AddAccountAsync($"Account {i}", random.Decimal(-5_000, 50_000)));
        var (food, salary) = (await me.CategoryAsync("Food"), await me.CategoryAsync("Salary"));

        // The hand sum, kept independently of the code under test.
        var expected = accounts.ToDictionary(a => a.Id, a => a.OpeningBalance);
        var rows = new List<Transaction>();
        for (var i = 0; i < 1000; i++)
        {
            var type = random.Enum<TransactionType>();
            var amount = Math.Round(random.Decimal(0.01m, 99_999m), 2);
            var from = random.ListItem(accounts).Id;
            var row = new Transaction
            {
                HouseholdId = me.Me.HouseholdId, CreatedByUserId = me.Me.UserId, Type = type, Amount = amount, AccountId = from,
                Date = Start.AddDays(random.Int(0, 300)),
            };
            switch (type)
            {
                case TransactionType.Income: row.CategoryId = salary; expected[from] += amount; break;
                case TransactionType.Expense: row.CategoryId = food; expected[from] -= amount; break;
                case TransactionType.Adjustment:
                    row.AdjustmentDirection = random.Enum<AdjustmentDirection>();
                    expected[from] += row.AdjustmentDirection == AdjustmentDirection.Increase ? amount : -amount;
                    break;
                case TransactionType.Transfer:
                    row.ToAccountId = random.ListItem(accounts.Where(a => a.Id != from).ToList()).Id;
                    expected[from] -= amount;
                    expected[row.ToAccountId.Value] += amount;
                    break;
            }
            if (random.Bool(0.05f)) // some are deleted: undo them in the hand sum
            {
                row.IsDeleted = true;
                Undo(expected, row);
            }
            rows.Add(row);
        }
        using (var scope = fx.Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Transactions.AddRange(rows);
            await db.SaveChangesAsync();
        }

        var listed = await me.GetOkAsync<List<AccountDto>>("/api/v1/accounts");
        listed.ToDictionary(a => a.Id, a => a.Balance).Should().BeEquivalentTo(expected);
        (await me.NetWorthAsync()).Total.Should().Be(expected.Values.Sum());

        // The newest ledger row's running balance is the balance; stepping back row by row reaches the opening balance.
        foreach (var account in accounts)
        {
            var all = new List<LedgerEntryDto>();
            for (var page = 1; ; page++)
            {
                var part = await me.LedgerAsync(account.Id, $"&page={page}");
                all.AddRange(part.Items);
                if (part.Items.Count == 0 || all.Count == part.Total) break;
            }
            all[0].Balance.Should().Be(expected[account.Id]);
            for (var i = 0; i < all.Count - 1; i++) (all[i].Balance - all[i].SignedAmount).Should().Be(all[i + 1].Balance);
            (all[^1].Balance - all[^1].SignedAmount).Should().Be(account.OpeningBalance);
        }

        // List totals equal the hand sum too.
        var list = await me.ListAsync();
        list.Total.Should().Be(rows.Count(r => !r.IsDeleted));
        list.SumIncome.Should().Be(rows.Where(r => !r.IsDeleted && r.Type == TransactionType.Income).Sum(r => r.Amount));
        list.SumExpense.Should().Be(rows.Where(r => !r.IsDeleted && r.Type == TransactionType.Expense).Sum(r => r.Amount));
    }

    private static void Undo(Dictionary<int, decimal> expected, Transaction row)
    {
        var up = row.Type == TransactionType.Income || row.AdjustmentDirection == AdjustmentDirection.Increase;
        expected[row.AccountId] += up ? -row.Amount : row.Amount;
        if (row.ToAccountId is { } to) expected[to] -= row.Amount;
    }

    [Fact]
    public async Task A_transfer_moves_money_and_leaves_net_worth_unchanged()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var bank = await me.AddAccountAsync("Bank", 10_000);
        var cash = await me.AddAccountAsync("Cash", 500);

        await me.AddAsync(Transfer(bank.Id, cash.Id, 2_000));

        (await me.BalanceAsync(bank.Id)).Should().Be(8_000);
        (await me.BalanceAsync(cash.Id)).Should().Be(2_500);
        (await me.NetWorthAsync()).Total.Should().Be(10_500);
        (await me.ListAsync()).Should().Match<TransactionListDto>(l => l.Total == 1 && l.SumIncome == 0 && l.SumExpense == 0);
    }

    [Fact]
    public async Task Changing_an_old_entry_changes_every_later_running_balance()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var cash = await me.AddAccountAsync("Cash", 1_000);
        var food = await me.CategoryAsync("Food");
        var ids = new List<int>();
        for (var day = 0; day < 3; day++)
            ids.Add((await me.AddAsync(new(TransactionType.Expense, Start.AddDays(day), 100, cash.Id, CategoryId: food))).Id);
        (await me.LedgerAsync(cash.Id)).Items.Select(i => i.Balance).Should().Equal(700, 800, 900);

        (await me.Client.PutAsJsonAsync($"/api/v1/transactions/{ids[0]}",
            new SaveTransactionRequest(TransactionType.Expense, Start, 250, cash.Id, CategoryId: food), Family.Json)).EnsureSuccessStatusCode();

        (await me.LedgerAsync(cash.Id)).Items.Select(i => i.Balance).Should().Equal(550, 650, 750);
        // A date filter picks rows; it doesn't restart the running balance.
        (await me.LedgerAsync(cash.Id, $"&from={Start.AddDays(2):yyyy-MM-dd}")).Items.Should().ContainSingle().Which.Balance.Should().Be(550);
    }

    [Fact]
    public async Task Balance_as_of_a_day_counts_only_entries_up_to_it()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var cash = await me.AddAccountAsync("Cash", 1_000);
        var salary = await me.CategoryAsync("Salary");
        await me.AddAsync(new(TransactionType.Income, Start.AddDays(10), 500, cash.Id, CategoryId: salary));

        (await me.BalanceAsync(cash.Id, Start.AddDays(-1))).Should().Be(0, "the account hadn't opened yet");
        (await me.BalanceAsync(cash.Id, Start.AddDays(9))).Should().Be(1_000);
        (await me.BalanceAsync(cash.Id, Start.AddDays(10))).Should().Be(1_500);
    }

    [Fact]
    public async Task Money_is_rounded_once_to_two_places_away_from_zero()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var cash = await me.AddAccountAsync("Cash");
        var salary = await me.CategoryAsync("Salary");

        (await me.AddAsync(new(TransactionType.Income, Start, 10.005m, cash.Id, CategoryId: salary))).Amount.Should().Be(10.01m);
        (await me.BalanceAsync(cash.Id)).Should().Be(10.01m);
        await (await me.TryAddAsync(new(TransactionType.Income, Start, 0.004m, cash.Id, CategoryId: salary))).ShouldFailOnAsync("amount");
    }

    [Fact]
    public async Task Net_worth_counts_debt_as_negative_skips_excluded_accounts_and_never_converts_currencies()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        await me.AddAccountAsync("Bank", 10_000);
        await me.AddAccountAsync("Card", -3_000, type: Modules.Accounts.Entities.AccountType.CreditCard);
        await me.AddAccountAsync("Office float", 7_777, inNetWorth: false);
        await me.AddAccountAsync("Dollars", 200, currency: "USD");

        var worth = await me.NetWorthAsync();

        (worth.Total, worth.Owned, worth.Owed).Should().Be((7_000m, 10_000m, 3_000m));
        worth.OtherCurrencies.Should().Equal(new CurrencyTotalDto("USD", 200));
    }

    [Fact]
    public async Task Net_worth_on_a_date_says_what_accounts_opened_later_brought_with_them()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        await me.AddAccountAsync("Bank", 10_000);
        await me.PostOkAsync<AccountDto>("/api/v1/accounts", NewAccount("New wallet", 2_000, from: Today));
        var yesterday = Today.AddDays(-1);

        var before = await me.GetOkAsync<NetWorthDto>($"/api/v1/accounts/net-worth?asOf={yesterday:yyyy-MM-dd}");

        (before.Total, before.OpenedSince).Should().Be((10_000m, 2_000m));
        (await me.NetWorthAsync()).OpenedSince.Should().Be(0);
    }

    [Fact]
    public async Task A_transfer_between_currencies_uses_both_amounts()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var usd = await me.AddAccountAsync("Dollars", 200, currency: "USD");
        var npr = await me.AddAccountAsync("Bank");

        await (await me.TryAddAsync(Transfer(usd.Id, npr.Id, 100))).ShouldFailOnAsync("toAmount");
        await me.AddAsync(Transfer(usd.Id, npr.Id, 100) with { ToAmount = 13_350 });

        (await me.BalanceAsync(usd.Id)).Should().Be(100);
        (await me.BalanceAsync(npr.Id)).Should().Be(13_350);
    }

    [Fact]
    public async Task Month_totals_can_leave_out_accounts_that_do_not_count_in_net_worth()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var salary = await me.CategoryAsync("Salary");
        var mine = await me.AddAccountAsync("Mine");
        var club = await me.AddAccountAsync("Club money", inNetWorth: false);
        await me.AddAsync(new(TransactionType.Income, MoneyClient.Start, 100, mine.Id, CategoryId: salary));
        await me.AddAsync(new(TransactionType.Income, MoneyClient.Start, 40, club.Id, CategoryId: salary));

        (await me.NetWorthAsync()).Total.Should().Be(100);
        (await me.ListAsync("&netWorthOnly=true")).Should().Match<TransactionListDto>(l => l.SumIncome == 100 && l.Total == 1);
        (await me.ListAsync()).SumIncome.Should().Be(140); // the full list still has everything
    }
}
