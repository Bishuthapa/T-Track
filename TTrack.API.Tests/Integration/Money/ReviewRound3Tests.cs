using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using TTrack.API.Modules.Accounts.Dtos;
using TTrack.API.Modules.Transactions.Dtos;
using TTrack.API.Modules.Transactions.Entities;
using TTrack.API.Platform.Data;
using TTrack.API.Tests.Infrastructure;
using static TTrack.API.Tests.Infrastructure.MoneyClient;

namespace TTrack.API.Tests.Integration.Money;

/// <summary>Regression tests for the FULL review of Phase 1 (Round 3). Each one failed before its fix.</summary>
[Collection("api")]
public sealed class ReviewRound3Tests(ApiFixture fx) : IAsyncLifetime
{
    public Task InitializeAsync() => fx.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private static Task<HttpResponseMessage> PutEntry(Session s, int id, SaveTransactionRequest r) =>
        s.Client.PutAsJsonAsync($"/api/v1/transactions/{id}", r, Family.Json);

    private static Task<HttpResponseMessage> PutAccount(Session s, int id, SaveAccountRequest r) =>
        s.Client.PutAsJsonAsync($"/api/v1/accounts/{id}", r, Family.Json);

    private static Task<HttpResponseMessage> Archive(Session s, int id) =>
        s.Client.PostAsJsonAsync($"/api/v1/accounts/{id}/archive", new ArchiveAccountRequest(false), Family.Json);

    private static SaveTransactionRequest Correction(int account, decimal amount, AdjustmentDirection direction = AdjustmentDirection.Increase) =>
        new(TransactionType.Adjustment, Start, amount, account, AdjustmentDirection: direction);

    [Fact]
    public async Task Negative_amounts_are_refused_however_large()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var cash = await me.AddAccountAsync("Cash", 100);
        var usd = await me.AddAccountAsync("Dollars", 100, currency: "USD");

        await (await me.TryAddAsync(Correction(cash.Id, -10_000_000_000_000m))).ShouldFailOnAsync("amount");
        await (await me.TryAddAsync(Transfer(usd.Id, cash.Id, 1) with { ToAmount = -10_000_000_000_000m })).ShouldFailOnAsync("toAmount");
    }

    [Fact]
    public async Task Adding_a_fee_from_two_places_at_once_leaves_one_fee_and_a_working_list()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var bank = await me.AddAccountAsync("Bank", 10_000);
        var cash = await me.AddAccountAsync("Cash");
        for (var round = 0; round < 5; round++)
        {
            var t = await me.AddAsync(Transfer(bank.Id, cash.Id, 100));

            var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => PutEntry(me, t.Id, Transfer(bank.Id, cash.Id, 100, fee: 10))));

            responses.Should().OnlyContain(r => r.IsSuccessStatusCode);
            (await me.ListAsync("&type=Expense")).Total.Should().Be(round + 1);
        }
        (await me.BalanceAsync(bank.Id)).Should().Be(10_000 - 5 * 110);
    }

    [Fact]
    public async Task Renaming_a_members_shared_account_never_collides_with_their_private_one()
    {
        var (owner, member) = await Family.CreateAsync(fx.Factory);
        await member.AddAccountAsync("Savings", 5, Visibility.Private);
        var kitchen = await member.AddAccountAsync("Kitchen");

        (await PutAccount(owner, kitchen.Id, NewAccount("Savings"))).StatusCode.Should().Be(HttpStatusCode.OK, "an error would reveal the private account");

        // The member sees both, and can still change the shared one's other settings without having to rename it.
        (await PutAccount(member, kitchen.Id, NewAccount("Savings", inNetWorth: false))).StatusCode.Should().Be(HttpStatusCode.OK);
        // But they can't make two of their own private accounts share a name.
        await (await PutAccount(member, kitchen.Id, NewAccount("Savings", visibility: Visibility.Private))).ShouldFailOnAsync("name");
    }

    [Fact]
    public async Task The_account_page_says_whether_the_account_can_be_deleted()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var cash = await me.AddAccountAsync("Cash");
        async Task<bool> CanDelete() => (await me.GetOkAsync<JsonElement>($"/api/v1/accounts/{cash.Id}")).TryGetProperty("canDelete", out var v) && v.GetBoolean();
        (await CanDelete()).Should().BeTrue();

        var entry = await me.AddAsync(Correction(cash.Id, 5));
        (await me.Client.DeleteAsync($"/api/v1/transactions/{entry.Id}")).EnsureSuccessStatusCode();

        (await CanDelete()).Should().BeFalse("the deleted entry can still be restored");
        (await me.Client.DeleteAsync($"/api/v1/accounts/{cash.Id}")).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await Archive(me, cash.Id)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task An_account_is_never_archived_with_money_in_it_even_while_entries_arrive()
    {
        var (owner, member) = await Family.CreateAsync(fx.Factory);
        var archived = 0;
        for (var round = 0; round < 12; round++)
        {
            var account = await owner.AddAccountAsync($"Account {round}");
            var adds = Enumerable.Range(0, 4).Select(_ => member.TryAddAsync(Correction(account.Id, 100)));

            await Task.WhenAll(adds.Append(Archive(owner, account.Id)));

            var after = (await owner.GetOkAsync<AccountDetailDto>($"/api/v1/accounts/{account.Id}")).Account;
            if (after.IsArchived) archived++;
            (after.IsArchived && after.Balance != 0).Should().BeFalse($"round {round}: archived with {after.Balance}");
        }
        archived.Should().BeGreaterThan(0, "otherwise the race was never exercised");
    }

    [Fact]
    public async Task An_account_never_turns_private_with_someone_elses_entry_in_it()
    {
        var (owner, member) = await Family.CreateAsync(fx.Factory);
        var hidden = 0;
        for (var round = 0; round < 12; round++)
        {
            var account = await owner.AddAccountAsync($"Account {round}");
            var add = Enumerable.Range(0, 3).Select(_ => member.TryAddAsync(Correction(account.Id, 100)));

            var results = await Task.WhenAll(add.Append(PutAccount(owner, account.Id, NewAccount(account.Name, visibility: Visibility.Private))));

            results.Should().OnlyContain(r => (int)r.StatusCode < 500);
            if (!results[^1].IsSuccessStatusCode) continue;
            hidden++;
            (await owner.LedgerAsync(account.Id)).Total.Should().Be(0, $"round {round}: it became private, so no member entry may be inside");
        }
        hidden.Should().BeGreaterThan(0, "otherwise the race was never exercised");
    }

    [Fact]
    public async Task Transfers_in_opposite_directions_while_people_look_and_edit_never_deadlock()
    {
        var (owner, member) = await Family.CreateAsync(fx.Factory);
        var a = await owner.AddAccountAsync("A", 10_000);
        var b = await owner.AddAccountAsync("B", 10_000);
        var edited = await owner.AddAsync(Transfer(a.Id, b.Id, 1));

        var work = Enumerable.Range(0, 10).SelectMany(_ => new[]
        {
            owner.TryAddAsync(Transfer(a.Id, b.Id, 10)),
            member.TryAddAsync(Transfer(b.Id, a.Id, 10)),
            PutEntry(member, edited.Id, Transfer(b.Id, a.Id, 1)),
            PutEntry(owner, edited.Id, Transfer(a.Id, b.Id, 1)),
            owner.Client.GetAsync("/api/v1/accounts"),
        });
        var responses = await Task.WhenAll(work);

        // 409 = "someone changed this entry a moment ago", the honest answer when two people swap it at once.
        responses.Should().OnlyContain(r => r.IsSuccessStatusCode || r.StatusCode == HttpStatusCode.Conflict);
        (await owner.NetWorthAsync()).Total.Should().Be(20_000);
    }

    [Fact]
    public async Task The_list_can_be_limited_to_accounts_i_own()
    {
        var (owner, member) = await Family.CreateAsync(fx.Factory);
        var family = await owner.AddAccountAsync("Family bank");
        var mine = await member.AddAccountAsync("My cash", 0, Visibility.Private);
        var salary = await owner.CategoryAsync("Salary");
        await owner.AddAsync(new(TransactionType.Income, Start, 95_000, family.Id, CategoryId: salary));
        await member.AddAsync(new(TransactionType.Income, Start, 500, mine.Id, CategoryId: salary));
        await member.AddAsync(Transfer(family.Id, mine.Id, 50));

        (await member.ListAsync()).Should().Match<TransactionListDto>(l => l.Total == 3 && l.SumIncome == 95_500);
        (await member.ListAsync("&scope=Me")).Should().Match<TransactionListDto>(l => l.Total == 2 && l.SumIncome == 500);
    }
}
