using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TTrack.API.Modules.Accounts.Dtos;
using TTrack.API.Modules.Categories.Dtos;
using TTrack.API.Modules.Categories.Entities;
using TTrack.API.Modules.Transactions.Entities;
using TTrack.API.Platform.Data;
using TTrack.API.Tests.Infrastructure;
using static TTrack.API.Tests.Infrastructure.MoneyClient;

namespace TTrack.API.Tests.Integration.Money;

[Collection("api")]
public sealed class AccountTests(ApiFixture fx) : IAsyncLifetime
{
    public Task InitializeAsync() => fx.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private static Task<HttpResponseMessage> Put(Session s, int id, SaveAccountRequest r) => s.Client.PutAsJsonAsync($"/api/v1/accounts/{id}", r, Family.Json);
    private static Task<HttpResponseMessage> Archive(Session s, int id, bool adjust = false) =>
        s.Client.PostAsJsonAsync($"/api/v1/accounts/{id}/archive", new ArchiveAccountRequest(adjust), Family.Json);

    [Fact]
    public async Task A_new_account_is_private_unless_told_otherwise()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var response = await me.Client.PostAsJsonAsync("/api/v1/accounts",
            new { name = "Salary", type = "Bank", currency = "NPR", openingBalance = 5, openingDate = "2026-01-01" });
        (await response.ReadAsync<AccountDto>()).Visibility.Should().Be(Visibility.Private);
    }

    [Fact]
    public async Task Names_are_unique_per_person_among_active_accounts()
    {
        var (owner, member) = await Family.CreateAsync(fx.Factory);
        var first = await owner.AddAccountAsync("Cash");
        await (await owner.Client.PostAsJsonAsync("/api/v1/accounts", NewAccount(" cash "), Family.Json)).ShouldFailOnAsync("name");
        await member.AddAccountAsync("Cash"); // someone else may

        (await Archive(owner, first.Id)).EnsureSuccessStatusCode();
        await owner.AddAccountAsync("Cash"); // the archived one freed the name
        await (await owner.Client.PostAsync($"/api/v1/accounts/{first.Id}/unarchive", null)).ShouldFailOnAsync("name");
    }

    [Fact]
    public async Task Currency_and_opening_date_are_protected_once_there_are_entries()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var cash = await me.AddAccountAsync("Cash", 100);
        await me.AddAsync(new(TransactionType.Adjustment, Start.AddDays(3), 5, cash.Id, AdjustmentDirection: AdjustmentDirection.Increase));

        await (await Put(me, cash.Id, NewAccount("Cash", 100, currency: "USD"))).ShouldFailOnAsync("currency");
        await (await Put(me, cash.Id, NewAccount("Cash", 100, from: Start.AddDays(4)))).ShouldFailOnAsync("openingDate");
        await (await Put(me, cash.Id, NewAccount("Cash", 100, from: Today.AddDays(1)))).ShouldFailOnAsync("openingDate");
        // A mistyped opening balance can be corrected and the balance follows.
        (await (await Put(me, cash.Id, NewAccount("Cash", 1_000, from: Start.AddDays(3)))).ReadAsync<AccountDto>()).Balance.Should().Be(1_005);
    }

    [Fact]
    public async Task Archiving_needs_a_zero_balance_or_a_correction_and_then_locks_the_account()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var cash = await me.AddAccountAsync("Cash", 100);
        var bank = await me.AddAccountAsync("Bank", 100);
        var entry = await me.AddAsync(Transfer(cash.Id, bank.Id, 30));

        await (await Archive(me, cash.Id)).ShouldFailOnAsync("balance");
        (await (await Archive(me, cash.Id, adjust: true)).ReadAsync<AccountDto>()).Should().Match<AccountDto>(a => a.IsArchived && a.Balance == 0);

        (await me.GetOkAsync<List<AccountDto>>("/api/v1/accounts")).Should().ContainSingle(a => a.Id == bank.Id);
        (await me.LedgerAsync(cash.Id)).Total.Should().Be(2, "history stays readable");
        await (await me.TryAddAsync(Transfer(bank.Id, cash.Id, 5))).ShouldFailOnAsync("toAccountId");
        (await me.Client.DeleteAsync($"/api/v1/transactions/{entry.Id}")).StatusCode.Should().Be(HttpStatusCode.Conflict);

        (await me.Client.PostAsync($"/api/v1/accounts/{cash.Id}/unarchive", null)).EnsureSuccessStatusCode();
        (await me.Client.DeleteAsync($"/api/v1/transactions/{entry.Id}")).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Only_an_account_without_entries_can_be_deleted()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var (cash, bank, typo) = (await me.AddAccountAsync("Cash"), await me.AddAccountAsync("Bank"), await me.AddAccountAsync("Bnak"));
        await me.AddAsync(Transfer(cash.Id, bank.Id, 30));

        (await me.Client.DeleteAsync($"/api/v1/accounts/{bank.Id}")).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await me.Client.DeleteAsync($"/api/v1/accounts/{typo.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await me.GetOkAsync<List<AccountDto>>("/api/v1/accounts?includeArchived=true")).Should().HaveCount(2);
    }

    [Fact]
    public async Task A_member_records_on_a_shared_account_but_cannot_change_its_settings()
    {
        var (owner, member) = await Family.CreateAsync(fx.Factory);
        var ownersBank = await owner.AddAccountAsync("Family bank", 1_000);
        var membersCash = await member.AddAccountAsync("Kitchen cash");

        var entry = await member.AddAsync(Transfer(ownersBank.Id, membersCash.Id, 100));
        entry.AddedBy.Should().Be(member.Me.DisplayName);
        (await owner.Client.DeleteAsync($"/api/v1/transactions/{entry.Id}")).EnsureSuccessStatusCode(); // anyone may fix a shared entry

        (await Put(member, ownersBank.Id, NewAccount("Mine now"))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Archive(member, ownersBank.Id, true)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        // The household owner may rename a member's shared account, but not take it private.
        (await Put(owner, membersCash.Id, NewAccount("Kitchen"))).EnsureSuccessStatusCode();
        (await Put(owner, membersCash.Id, NewAccount("Kitchen", visibility: Visibility.Private))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Sharing_warns_about_the_history_and_unsharing_is_refused_once_others_used_it()
    {
        var (owner, member) = await Family.CreateAsync(fx.Factory);
        var wallet = await owner.AddAccountAsync("Wallet", 100, Visibility.Private);
        await owner.AddAsync(new(TransactionType.Adjustment, Start, 5, wallet.Id, AdjustmentDirection: AdjustmentDirection.Increase));

        await (await Put(owner, wallet.Id, NewAccount("Wallet", 100))).ShouldFailOnAsync("confirmShare");
        (await Put(owner, wallet.Id, NewAccount("Wallet", 100, confirmShare: true))).EnsureSuccessStatusCode();
        (await member.BalanceAsync(wallet.Id)).Should().Be(105);

        (await Put(owner, wallet.Id, NewAccount("Wallet", 100, Visibility.Private))).EnsureSuccessStatusCode();
        (await Put(owner, wallet.Id, NewAccount("Wallet", 100, confirmShare: true))).EnsureSuccessStatusCode();
        await member.AddAsync(new(TransactionType.Adjustment, Start, 5, wallet.Id, AdjustmentDirection: AdjustmentDirection.Increase));
        await (await Put(owner, wallet.Id, NewAccount("Wallet", 100, Visibility.Private))).ShouldFailOnAsync("visibility");
    }

    [Fact]
    public async Task A_household_from_before_phase_1_gets_its_categories_once_even_when_opened_twice_at_once()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var before = await me.GetOkAsync<List<CategoryDto>>("/api/v1/categories");
        before.Should().Contain(c => c.Name == "Dashain" && c.Kind == CategoryKind.Expense && c.ParentId != null);
        using (var scope = fx.Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Categories.IgnoreQueryFilters().Where(c => c.ParentId != null).ExecuteDeleteAsync();
            await db.Categories.IgnoreQueryFilters().ExecuteDeleteAsync();
        }

        var lists = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => me.GetOkAsync<List<CategoryDto>>("/api/v1/categories")));

        lists.Should().OnlyContain(l => l.Count == before.Count);
    }
}
