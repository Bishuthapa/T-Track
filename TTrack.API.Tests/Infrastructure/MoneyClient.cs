using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using TTrack.API.Modules.Accounts.Dtos;
using TTrack.API.Modules.Accounts.Entities;
using TTrack.API.Modules.Categories.Dtos;
using TTrack.API.Modules.Transactions.Dtos;
using TTrack.API.Modules.Transactions.Entities;
using TTrack.API.Platform;
using TTrack.API.Platform.Data;

namespace TTrack.API.Tests.Infrastructure;

/// <summary>Short, typed calls to the money endpoints for tests. Everything goes through the real API.</summary>
public static class MoneyClient
{
    public static readonly DateOnly Start = new(2026, 1, 1);

    public static DateOnly Today => DateOnly.FromDateTime(
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Asia/Kathmandu")));

    public static SaveAccountRequest NewAccount(string name, decimal opening = 0, Visibility visibility = Visibility.Shared,
        AccountType type = AccountType.Cash, string currency = "NPR", bool confirmShare = false, bool inNetWorth = true, DateOnly? from = null) =>
        new(name, type, null, currency, opening, from ?? Start, inNetWorth, visibility, confirmShare);

    public static Task<AccountDto> AddAccountAsync(this Session s, string name, decimal opening = 0, Visibility visibility = Visibility.Shared,
        AccountType type = AccountType.Cash, string currency = "NPR", bool inNetWorth = true) =>
        s.PostOkAsync<AccountDto>("/api/v1/accounts", NewAccount(name, opening, visibility, type, currency, inNetWorth: inNetWorth));

    public static Task<HttpResponseMessage> TryAddAsync(this Session s, SaveTransactionRequest r) =>
        s.Client.PostAsJsonAsync("/api/v1/transactions", r, Family.Json);

    public static Task<TransactionDto> AddAsync(this Session s, SaveTransactionRequest r) => s.PostOkAsync<TransactionDto>("/api/v1/transactions", r);

    public static SaveTransactionRequest Transfer(int from, int to, decimal amount, string? note = null, decimal? fee = null, DateOnly? date = null) =>
        new(TransactionType.Transfer, date ?? Start, amount, from, to, Note: note, FeeAmount: fee);

    public static async Task<decimal> BalanceAsync(this Session s, int accountId, DateOnly? asOf = null) =>
        (await s.GetOkAsync<BalanceDto>($"/api/v1/accounts/{accountId}/balance{(asOf is { } d ? $"?asOf={d:yyyy-MM-dd}" : "")}")).Balance;

    public static Task<NetWorthDto> NetWorthAsync(this Session s, string scope = "Household") => s.GetOkAsync<NetWorthDto>($"/api/v1/accounts/net-worth?scope={scope}");

    public static Task<Paged<LedgerEntryDto>> LedgerAsync(this Session s, int accountId, string query = "") =>
        s.GetOkAsync<Paged<LedgerEntryDto>>($"/api/v1/accounts/{accountId}/ledger?pageSize=200{query}");

    public static Task<TransactionListDto> ListAsync(this Session s, string query = "") => s.GetOkAsync<TransactionListDto>($"/api/v1/transactions?pageSize=200{query}");

    public static async Task<int> CategoryAsync(this Session s, string name) =>
        (await s.GetOkAsync<List<CategoryDto>>("/api/v1/categories")).Single(c => c.Name == name).Id;

    public static async Task<T> GetOkAsync<T>(this Session s, string url)
    {
        var response = await s.Client.GetAsync(url);
        response.IsSuccessStatusCode.Should().BeTrue($"GET {url}: {await response.Content.ReadAsStringAsync()}");
        return await response.ReadAsync<T>();
    }

    public static async Task<T> PostOkAsync<T>(this Session s, string url, object body)
    {
        var response = await s.Client.PostAsJsonAsync(url, body, Family.Json);
        response.IsSuccessStatusCode.Should().BeTrue($"POST {url}: {await response.Content.ReadAsStringAsync()}");
        return await response.ReadAsync<T>();
    }

    public static async Task ShouldFailOnAsync(this HttpResponseMessage response, string field)
    {
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest, await response.Content.ReadAsStringAsync());
        (await response.ReadAsync<ValidationProblemDetails>()).Errors.Keys.Should().BeEquivalentTo([field]);
    }
}
