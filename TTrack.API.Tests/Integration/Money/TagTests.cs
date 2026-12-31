using System.Net.Http.Json;
using FluentAssertions;
using TTrack.API.Modules.Transactions.Dtos;
using TTrack.API.Modules.Transactions.Entities;
using TTrack.API.Platform.Data;
using TTrack.API.Tests.Infrastructure;

namespace TTrack.API.Tests.Integration.Money;

[Collection("api")]
public sealed class TagTests(ApiFixture fx) : IAsyncLifetime
{
    public Task InitializeAsync() => fx.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private static readonly DateOnly Jan1 = new(2026, 1, 1);

    private static Task<HttpResponseMessage> RenameAsync(Session s, string name, string newName) =>
        s.Client.PutAsJsonAsync("/api/v1/tags", new RenameTagRequest(name, newName), Family.Json);
    private static Task<List<string>> ListAsync(Session s) => s.GetOkAsync<List<string>>("/api/v1/tags");

    private static async Task<int> SpendAsync(Session s, int account, params string[] tags) =>
        (await s.AddAsync(new(TransactionType.Expense, Jan1, 10, account, CategoryId: await s.CategoryAsync("Groceries"), Tags: tags))).Id;

    private static async Task<IReadOnlyList<string>> TagsOfAsync(Session s, int id) =>
        (await s.GetOkAsync<TransactionDto>($"/api/v1/transactions/{id}")).Tags;

    [Fact]
    public async Task Renaming_merges_with_the_new_name_and_deleting_keeps_the_entries()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var cash = await me.AddAccountAsync("Cash", opening: 100, visibility: Visibility.Shared);
        var one = await SpendAsync(me, cash.Id, "trip", "food");
        var both = await SpendAsync(me, cash.Id, "Trip", "pokhara");

        (await RenameAsync(me, "#trip", "Pokhara")).EnsureSuccessStatusCode();
        (await TagsOfAsync(me, one)).Should().BeEquivalentTo("food", "Pokhara");
        (await TagsOfAsync(me, both)).Should().BeEquivalentTo("pokhara");

        (await RenameAsync(me, "food", "Food")).EnsureSuccessStatusCode(); // only the capital changes
        (await TagsOfAsync(me, one)).Should().Contain("Food");

        (await me.Client.DeleteAsync("/api/v1/tags?name=POKHARA")).EnsureSuccessStatusCode();
        (await TagsOfAsync(me, one)).Should().BeEquivalentTo("Food");
        (await TagsOfAsync(me, both)).Should().BeEmpty();
        await (await RenameAsync(me, "Food", "two words")).ShouldFailOnAsync("newName");
    }

    [Fact]
    public async Task Another_members_private_entries_keep_their_tags()
    {
        var (owner, member) = await Family.CreateAsync(fx.Factory);
        var shared = await owner.AddAccountAsync("Home", opening: 100, visibility: Visibility.Shared);
        var secret = await member.AddAccountAsync("Secret", opening: 100, visibility: Visibility.Private);
        var open = await SpendAsync(member, shared.Id, "gift");
        var hidden = await SpendAsync(member, secret.Id, "gift");

        (await RenameAsync(owner, "gift", "present")).EnsureSuccessStatusCode();
        (await TagsOfAsync(member, open)).Should().BeEquivalentTo("present");
        (await TagsOfAsync(member, hidden)).Should().BeEquivalentTo("gift");

        (await owner.Client.DeleteAsync("/api/v1/tags?name=gift")).EnsureSuccessStatusCode();
        (await ListAsync(member)).Should().BeEquivalentTo("gift", "present");
    }

    [Fact]
    public async Task A_restored_entry_comes_back_with_the_new_name()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var cash = await me.AddAccountAsync("Cash", opening: 100, visibility: Visibility.Shared);
        var id = await SpendAsync(me, cash.Id, "old");
        (await me.Client.DeleteAsync($"/api/v1/transactions/{id}")).EnsureSuccessStatusCode();

        (await RenameAsync(me, "old", "new")).EnsureSuccessStatusCode();
        (await me.Client.PostAsync($"/api/v1/transactions/{id}/restore", null)).EnsureSuccessStatusCode();
        (await TagsOfAsync(me, id)).Should().BeEquivalentTo("new");
    }
}
