using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using TTrack.API.Modules.Accounts.Dtos;
using TTrack.API.Modules.Transactions.Dtos;
using TTrack.API.Modules.Transactions.Entities;
using TTrack.API.Platform.Data;
using TTrack.API.Tests.Infrastructure;
using static TTrack.API.Tests.Infrastructure.MoneyClient;

namespace TTrack.API.Tests.Integration.Money;

/// <summary>
/// CONVENTIONS Rule 2, probed from every side: a member's Private account must not be reachable or deducible by anyone
/// else — the household Owner included. The member here owns the secret; the household OWNER is the one looking.
/// </summary>
[Collection("api")]
public sealed class PrivateMoneyTests(ApiFixture fx) : IAsyncLifetime
{
    private const string Secret = "zanzibar";
    private Session _snoop = null!, _member = null!;
    private AccountDto _private = null!, _shared = null!;
    private TransactionDto _move = null!, _secretExpense = null!;

    public async Task InitializeAsync()
    {
        await fx.ResetAsync();
        (_snoop, _member) = await Family.CreateAsync(fx.Factory);
        _private = await _member.AddAccountAsync($"{Secret} account", 54_321, Visibility.Private);
        _shared = await _snoop.AddAccountAsync("Family bank", 1_000);
        _move = await _member.AddAsync(Transfer(_private.Id, _shared.Id, 2_000, note: $"{Secret} note", fee: 77));
        _secretExpense = await _member.AddAsync(new(TransactionType.Expense, Start, 111, _private.Id,
            CategoryId: await _member.CategoryAsync("Doctor"), Payee: $"{Secret} clinic"));
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private Task<HttpResponseMessage> Send(HttpMethod method, string url, object? body = null) =>
        _snoop.Client.SendAsync(new HttpRequestMessage(method, url) { Content = body is null ? null : JsonContent.Create(body, options: Family.Json) });

    [Fact]
    public async Task Nothing_the_api_returns_to_others_mentions_the_private_side()
    {
        foreach (var url in new[]
                 {
                     "/api/v1/accounts?includeArchived=true", $"/api/v1/accounts/{_shared.Id}", $"/api/v1/accounts/{_shared.Id}/ledger",
                     "/api/v1/accounts/net-worth", "/api/v1/transactions?pageSize=200", $"/api/v1/transactions/{_move.Id}",
                     "/api/v1/transactions/payees", "/api/v1/transactions/payees?q=zan",
                 })
        {
            var response = await _snoop.Client.GetAsync(url);
            response.StatusCode.Should().Be(HttpStatusCode.OK, url);
            var body = await response.Content.ReadAsStringAsync();
            body.Should().NotContain(Secret, url).And.NotContain("54321", url).And.NotContain("77", url).And.NotContain("111", url);
            body.Should().NotContain($"\"accountId\":{_private.Id},", url);
        }
    }

    [Fact]
    public async Task The_private_account_does_not_exist_for_anyone_else()
    {
        var url = $"/api/v1/accounts/{_private.Id}";
        foreach (var probe in new[] { url, $"{url}/ledger", $"{url}/balance", $"/api/v1/transactions?accountId={_private.Id}", $"/api/v1/transactions/{_secretExpense.Id}" })
            (await Send(HttpMethod.Get, probe)).StatusCode.Should().Be(HttpStatusCode.NotFound, probe);

        (await Send(HttpMethod.Put, url, NewAccount("x"))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Post, $"{url}/archive", new ArchiveAccountRequest(true))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Delete, url)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _snoop.TryAddAsync(Transfer(_shared.Id, _private.Id, 5))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _snoop.TryAddAsync(Transfer(_private.Id, _shared.Id, 5))).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Others_see_a_private_move_as_amount_date_and_person_only()
    {
        var seen = (await _snoop.LedgerAsync(_shared.Id)).Items.Should().ContainSingle().Subject;

        (seen.SignedAmount, seen.Balance).Should().Be((2_000m, 3_000m));
        seen.Entry.Should().Match<TransactionDto>(t => t.IsPartlyHidden && !t.CanEdit && t.AccountId == null && t.AccountName == null
            && t.Note == null && t.FeeAmount == null && t.ToAccountId == _shared.Id && t.Amount == 2_000 && t.AddedBy == _member.Me.DisplayName);
        // The person who made it sees everything.
        (await _member.GetOkAsync<TransactionDto>($"/api/v1/transactions/{_move.Id}"))
            .Should().Match<TransactionDto>(t => !t.IsPartlyHidden && t.CanEdit && t.Note == $"{Secret} note" && t.FeeAmount == 77);
    }

    [Fact]
    public async Task Searching_cannot_reveal_a_hidden_note()
    {
        (await _snoop.ListAsync($"&q={Secret}")).Total.Should().Be(0);
        (await _member.ListAsync($"&q={Secret}")).Total.Should().Be(2);
    }

    [Fact]
    public async Task Others_cannot_change_delete_or_restore_a_private_move()
    {
        var url = $"/api/v1/transactions/{_move.Id}";
        (await Send(HttpMethod.Put, url, Transfer(_shared.Id, _shared.Id, 1) with { Type = TransactionType.Adjustment, AdjustmentDirection = AdjustmentDirection.Increase }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Delete, url)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        (await _member.Client.DeleteAsync(url)).EnsureSuccessStatusCode();
        (await _member.Client.DeleteAsync($"/api/v1/transactions/{_secretExpense.Id}")).EnsureSuccessStatusCode();
        (await Send(HttpMethod.Post, $"{url}/restore")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Post, $"/api/v1/transactions/{_secretExpense.Id}/restore")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_foreign_currency_private_account_hides_its_currency_and_what_left_it()
    {
        var dollars = await _member.AddAccountAsync("Dollars", 900, Visibility.Private, currency: "USD");
        var move = await _member.AddAsync(Transfer(dollars.Id, _shared.Id, 42) with { ToAmount = 5_600 });

        (await _snoop.GetOkAsync<TransactionDto>($"/api/v1/transactions/{move.Id}"))
            .Should().Match<TransactionDto>(t => t.Amount == 5_600 && t.Currency == "NPR" && t.ToAmount == null && t.ToCurrency == null);
    }

    [Fact]
    public async Task Net_worth_and_totals_count_only_what_each_person_may_see()
    {
        (await _snoop.NetWorthAsync()).Total.Should().Be(3_000);
        (await _member.NetWorthAsync()).Total.Should().Be(3_000 + 54_321 - 2_000 - 77 - 111);
        (await _member.NetWorthAsync("Me")).Total.Should().Be(54_321 - 2_000 - 77 - 111);
        (await _snoop.ListAsync()).SumExpense.Should().Be(0);
        (await _member.ListAsync()).SumExpense.Should().Be(188);
    }

    [Fact]
    public async Task Making_a_shared_account_private_hides_what_others_saw_before()
    {
        var pocket = await _member.AddAccountAsync("Pocket", 10);
        (await _snoop.BalanceAsync(pocket.Id)).Should().Be(10);

        (await _member.Client.PutAsJsonAsync($"/api/v1/accounts/{pocket.Id}", NewAccount("Pocket", 10, Visibility.Private), Family.Json)).EnsureSuccessStatusCode();

        (await Send(HttpMethod.Get, $"/api/v1/accounts/{pocket.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
