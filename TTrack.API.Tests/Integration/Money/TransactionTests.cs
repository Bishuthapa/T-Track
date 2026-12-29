using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using TTrack.API.Modules.Transactions.Dtos;
using TTrack.API.Modules.Transactions.Entities;
using TTrack.API.Tests.Infrastructure;
using static TTrack.API.Tests.Infrastructure.MoneyClient;

namespace TTrack.API.Tests.Integration.Money;

[Collection("api")]
public sealed class TransactionTests(ApiFixture fx) : IAsyncLifetime
{
    private Session _me = null!;
    private int _bank, _cash, _food, _salary;

    public async Task InitializeAsync()
    {
        await fx.ResetAsync();
        _me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        _bank = (await _me.AddAccountAsync("Bank", 10_000)).Id;
        _cash = (await _me.AddAccountAsync("Cash", 1_000)).Id;
        (_food, _salary) = (await _me.CategoryAsync("Food"), await _me.CategoryAsync("Salary"));
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private SaveTransactionRequest Expense(decimal amount = 100) => new(TransactionType.Expense, Start, amount, _cash, CategoryId: _food);
    private Task<HttpResponseMessage> Put(int id, SaveTransactionRequest r) => _me.Client.PutAsJsonAsync($"/api/v1/transactions/{id}", r, Family.Json);

    [Fact]
    public async Task Each_rule_reports_its_own_field()
    {
        await (await _me.TryAddAsync(Expense(0))).ShouldFailOnAsync("amount");
        await (await _me.TryAddAsync(Expense(-5))).ShouldFailOnAsync("amount");
        await (await _me.TryAddAsync(Expense(10_000_000_000_000m))).ShouldFailOnAsync("amount");
        await (await _me.TryAddAsync(Expense() with { CategoryId = null })).ShouldFailOnAsync("categoryId");
        await (await _me.TryAddAsync(Expense() with { CategoryId = _salary })).ShouldFailOnAsync("categoryId");
        await (await _me.TryAddAsync(Expense() with { Date = Start.AddDays(-1) })).ShouldFailOnAsync("date");
        await (await _me.TryAddAsync(Expense() with { Date = Today.AddDays(2) })).ShouldFailOnAsync("date");
        await (await _me.TryAddAsync(Expense() with { Note = new string('x', 501) })).ShouldFailOnAsync("note");
        await (await _me.TryAddAsync(Transfer(_cash, _cash, 5))).ShouldFailOnAsync("toAccountId");
        await (await _me.TryAddAsync(Transfer(_cash, _bank, 5) with { ToAccountId = null })).ShouldFailOnAsync("toAccountId");
        await (await _me.TryAddAsync(Transfer(_cash, _bank, 5, fee: -1))).ShouldFailOnAsync("feeAmount");
        await (await _me.TryAddAsync(new(TransactionType.Adjustment, Start, 5, _cash))).ShouldFailOnAsync("adjustmentDirection");
        (await _me.TryAddAsync(Expense() with { AccountId = 999_999 })).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _me.ListAsync()).Total.Should().Be(0);
    }

    [Fact]
    public async Task Tomorrow_is_allowed_because_time_zones_differ()
    {
        (await _me.TryAddAsync(Expense() with { Date = Today.AddDays(1) })).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Sending_the_same_add_again_records_the_money_once()
    {
        var request = Expense() with { ClientRequestId = Guid.NewGuid() };

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => _me.TryAddAsync(request)));

        responses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Created);
        (await Task.WhenAll(responses.Select(r => r.ReadAsync<TransactionDto>()))).Select(t => t.Id).Distinct().Should().ContainSingle();
        (await _me.BalanceAsync(_cash)).Should().Be(900);
    }

    [Fact]
    public async Task A_transfer_fee_is_an_expense_that_lives_and_dies_with_its_transfer()
    {
        var t = await _me.AddAsync(Transfer(_bank, _cash, 1_000, fee: 10));
        t.FeeAmount.Should().Be(10);
        (await _me.BalanceAsync(_bank)).Should().Be(8_990);
        var fee = (await _me.ListAsync("&type=Expense")).Items.Should().ContainSingle().Subject;
        (fee.FeeForTransactionId, fee.CategoryName, fee.CanEdit).Should().Be((t.Id, "Bank & wallet fees", false));
        (await Put(fee.Id, Expense())).StatusCode.Should().Be(HttpStatusCode.Conflict);

        (await Put(t.Id, Transfer(_bank, _cash, 1_000, fee: 25))).EnsureSuccessStatusCode();
        (await _me.BalanceAsync(_bank)).Should().Be(8_975);

        (await _me.Client.DeleteAsync($"/api/v1/transactions/{t.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _me.BalanceAsync(_bank)).Should().Be(10_000);
        (await _me.Client.PostAsync($"/api/v1/transactions/{t.Id}/restore", null)).EnsureSuccessStatusCode();
        (await _me.BalanceAsync(_bank)).Should().Be(8_975);

        // A fee removed by an edit stays removed after delete + undo.
        (await Put(t.Id, Transfer(_bank, _cash, 1_000))).EnsureSuccessStatusCode();
        await _me.Client.DeleteAsync($"/api/v1/transactions/{t.Id}");
        await _me.Client.PostAsync($"/api/v1/transactions/{t.Id}/restore", null);
        (await _me.BalanceAsync(_bank)).Should().Be(9_000);
    }

    [Fact]
    public async Task Turning_a_transfer_into_an_expense_clears_what_no_longer_applies()
    {
        var t = await _me.AddAsync(Transfer(_bank, _cash, 1_000, fee: 10));

        var changed = await (await Put(t.Id, new(TransactionType.Expense, Start, 400, _bank, ToAccountId: _cash, CategoryId: _food, Payee: " Bhatbhateni ", FeeAmount: 10)))
            .ReadAsync<TransactionDto>();

        (changed.ToAccountId, changed.FeeAmount, changed.Payee).Should().Be((null, null, "Bhatbhateni"));
        (await _me.BalanceAsync(_bank)).Should().Be(9_600);
        (await _me.BalanceAsync(_cash)).Should().Be(1_000);
    }

    [Fact]
    public async Task Deleted_entries_leave_every_total_and_undo_brings_them_back()
    {
        var t = await _me.AddAsync(Expense(300));

        (await _me.Client.DeleteAsync($"/api/v1/transactions/{t.Id}")).EnsureSuccessStatusCode();
        (await _me.BalanceAsync(_cash)).Should().Be(1_000);
        (await _me.ListAsync()).Should().Match<TransactionListDto>(l => l.Total == 0 && l.SumExpense == 0);
        (await _me.LedgerAsync(_cash)).Total.Should().Be(0);
        (await _me.Client.GetAsync($"/api/v1/transactions/{t.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        (await _me.Client.PostAsync($"/api/v1/transactions/{t.Id}/restore", null)).EnsureSuccessStatusCode();
        (await _me.BalanceAsync(_cash)).Should().Be(700);
    }

    [Fact]
    public async Task Filters_narrow_the_list_and_its_totals_together()
    {
        var groceries = await _me.CategoryAsync("Groceries");
        await _me.AddAsync(Expense(100) with { Note = "Momo with friends" });
        await _me.AddAsync(Expense(200) with { CategoryId = groceries, Payee = "Bhatbhateni", Date = Start.AddDays(5) });
        await _me.AddAsync(new(TransactionType.Income, Start.AddDays(5), 5_000, _bank, CategoryId: _salary));

        (await _me.ListAsync()).Should().Match<TransactionListDto>(l => l.Total == 3 && l.SumExpense == 300 && l.SumIncome == 5_000);
        (await _me.ListAsync($"&categoryId={_food}")).SumExpense.Should().Be(300, "a parent category includes its children");
        (await _me.ListAsync($"&categoryId={groceries}")).SumExpense.Should().Be(200);
        (await _me.ListAsync($"&accountId={_bank}")).Total.Should().Be(1);
        (await _me.ListAsync("&type=Expense&from=2026-01-02")).SumExpense.Should().Be(200);
        (await _me.ListAsync("&q=momo")).Total.Should().Be(1);
        (await _me.ListAsync("&q=bhat")).Total.Should().Be(1);
        var page = await _me.GetOkAsync<TransactionListDto>("/api/v1/transactions?pageSize=2&page=2");
        (page.Items.Count, page.Total, page.SumExpense).Should().Be((1, 3, 300m));
    }

    [Fact]
    public async Task Payee_suggestions_remember_the_last_category()
    {
        await _me.AddAsync(Expense() with { Payee = "Bhatbhateni" });
        var groceries = await _me.CategoryAsync("Groceries");
        await _me.AddAsync(Expense() with { Payee = "Bhatbhateni", CategoryId = groceries });

        (await _me.GetOkAsync<List<PayeeSuggestionDto>>("/api/v1/transactions/payees?q=bhat"))
            .Should().Equal(new PayeeSuggestionDto("Bhatbhateni", TransactionType.Expense, groceries));
    }
}
