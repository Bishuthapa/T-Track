using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using TTrack.API.Modules.Categories.Dtos;
using TTrack.API.Modules.Categories.Entities;
using TTrack.API.Modules.Transactions.Dtos;
using TTrack.API.Modules.Transactions.Entities;
using TTrack.API.Platform.Data;
using TTrack.API.Tests.Infrastructure;

namespace TTrack.API.Tests.Integration.Money;

[Collection("api")]
public sealed class CategoryTests(ApiFixture fx) : IAsyncLifetime
{
    public Task InitializeAsync() => fx.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private const string Url = "/api/v1/categories";

    private static Task<List<CategoryDto>> ListAsync(Session s) => s.GetOkAsync<List<CategoryDto>>(Url);
    private static Task<CategoryDto> AddAsync(Session s, string name, CategoryKind kind = CategoryKind.Expense, int? parent = null) =>
        s.PostOkAsync<CategoryDto>(Url, new CreateCategoryRequest(name, kind, parent));
    private static Task<HttpResponseMessage> TryAddAsync(Session s, string name, CategoryKind kind = CategoryKind.Expense, int? parent = null) =>
        s.Client.PostAsJsonAsync(Url, new CreateCategoryRequest(name, kind, parent), Family.Json);
    private static Task<HttpResponseMessage> PostAsync(Session s, string path) => s.Client.PostAsync($"{Url}/{path}", null);

    [Fact]
    public async Task A_new_category_and_subcategory_appear_in_the_list_and_can_be_renamed()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var pets = await AddAsync(me, "  Pets ");
        var food = await AddAsync(me, "Dog food", parent: pets.Id);

        (await me.Client.PutAsJsonAsync($"{Url}/{food.Id}", new UpdateCategoryRequest("Pet food", pets.Id), Family.Json)).EnsureSuccessStatusCode();

        var all = await ListAsync(me);
        all.Single(c => c.Id == pets.Id).Name.Should().Be("Pets");
        all.Single(c => c.Id == food.Id).Should().Match<CategoryDto>(c => c.Name == "Pet food" && c.ParentId == pets.Id);
    }

    [Fact]
    public async Task Two_levels_only_same_kind_and_no_duplicate_names()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var groceries = await me.CategoryAsync("Groceries");
        var salary = await me.CategoryAsync("Salary");
        var food = await me.CategoryAsync("Food");

        await (await TryAddAsync(me, "Deeper", parent: groceries)).ShouldFailOnAsync("parentId");
        await (await TryAddAsync(me, "Wrong tree", parent: salary)).ShouldFailOnAsync("parentId");
        await (await TryAddAsync(me, "groceries", parent: food)).ShouldFailOnAsync("name");
        await (await me.Client.PutAsJsonAsync($"{Url}/{food}", new UpdateCategoryRequest("Food", await me.CategoryAsync("Transport")), Family.Json))
            .ShouldFailOnAsync("parentId"); // it has subcategories of its own
    }

    [Fact]
    public async Task Archiving_takes_the_subcategories_along_and_one_of_them_brings_its_parent_back()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var food = await me.CategoryAsync("Food");
        var groceries = await me.CategoryAsync("Groceries");

        (await PostAsync(me, $"{food}/archive")).EnsureSuccessStatusCode();
        (await ListAsync(me)).Where(c => c.Id == food || c.ParentId == food).Should().OnlyContain(c => c.IsArchived);

        (await PostAsync(me, $"{groceries}/unarchive")).EnsureSuccessStatusCode();
        var all = await ListAsync(me);
        all.Single(c => c.Id == food).IsArchived.Should().BeFalse();
        all.Single(c => c.Id == groceries).IsArchived.Should().BeFalse();
    }

    [Fact]
    public async Task Colour_and_icon_are_kept_and_only_safe_shapes_are_accepted()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var pets = await me.PostOkAsync<CategoryDto>(Url, new CreateCategoryRequest("Pets", CategoryKind.Expense, Color: "#3b82f6", Icon: "pi-heart"));
        (await ListAsync(me)).Single(c => c.Id == pets.Id).Should().Match<CategoryDto>(c => c.Color == "#3b82f6" && c.Icon == "pi-heart");

        await (await me.Client.PutAsJsonAsync($"{Url}/{pets.Id}", new UpdateCategoryRequest("Pets", Color: "red;x"), Family.Json)).ShouldFailOnAsync("color");
        await (await me.Client.PutAsJsonAsync($"{Url}/{pets.Id}", new UpdateCategoryRequest("Pets", Color: "#3b82f6\n"), Family.Json)).ShouldFailOnAsync("color");
        await (await me.Client.PutAsJsonAsync($"{Url}/{pets.Id}", new UpdateCategoryRequest("Pets", Icon: "pi-x y"), Family.Json)).ShouldFailOnAsync("icon");
    }

    [Fact]
    public async Task Moving_up_and_down_skips_archived_neighbours_and_stops_at_the_ends()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var top = (await AddAsync(me, "Pets")).Id;
        var a = (await AddAsync(me, "A", parent: top)).Id;
        var b = (await AddAsync(me, "B", parent: top)).Id;
        var c = (await AddAsync(me, "C", parent: top)).Id;
        (await PostAsync(me, $"{b}/archive")).EnsureSuccessStatusCode();
        async Task<List<int>> OrderAsync() => (await ListAsync(me)).Where(x => x.ParentId == top).Select(x => x.Id).ToList();

        (await PostAsync(me, $"{c}/move-up")).EnsureSuccessStatusCode();
        (await OrderAsync()).Should().Equal(c, b, a);
        (await PostAsync(me, $"{c}/move-up")).EnsureSuccessStatusCode(); // already first
        (await OrderAsync()).Should().Equal(c, b, a);
        (await PostAsync(me, $"{c}/move-down")).EnsureSuccessStatusCode();
        (await OrderAsync()).Should().Equal(a, b, c);
    }

    [Fact]
    public async Task The_fee_category_can_be_renamed_but_not_archived_or_merged_away()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var fees = (await ListAsync(me)).Single(c => c.IsProtected);
        var tax = await me.CategoryAsync("Tax");

        (await PostAsync(me, $"{fees.Id}/archive")).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await PostAsync(me, $"{await me.CategoryAsync("Finance")}/archive")).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await PostAsync(me, $"{fees.Id}/merge-into/{tax}")).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await me.Client.PutAsJsonAsync($"{Url}/{fees.Id}", new UpdateCategoryRequest("Charges", fees.ParentId), Family.Json)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Merging_moves_every_members_entries_private_ones_too_and_is_for_the_owner_only()
    {
        var (owner, member) = await Family.CreateAsync(fx.Factory);
        var snacks = await owner.CategoryAsync("Snacks & tea");
        var restaurants = await owner.CategoryAsync("Restaurants");
        var secret = await member.AddAccountAsync("Secret", visibility: Visibility.Private);
        var hidden = await member.AddAsync(new(TransactionType.Expense, MoneyClient.Start, 50, secret.Id, CategoryId: snacks));

        (await PostAsync(member, $"{snacks}/merge-into/{restaurants}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ListAsync(owner)).Single(c => c.Id == snacks).EntryCount.Should().Be(0); // a private entry isn't counted
        (await PostAsync(owner, $"{snacks}/merge-into/{restaurants}")).EnsureSuccessStatusCode();

        (await member.GetOkAsync<TransactionDto>($"/api/v1/transactions/{hidden.Id}")).CategoryId.Should().Be(restaurants);
        (await ListAsync(member)).Single(c => c.Id == snacks).IsArchived.Should().BeTrue();
    }

    [Fact]
    public async Task Merging_takes_the_entries_of_archived_subcategories_too()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var pets = await AddAsync(me, "Pets");
        var vet = await AddAsync(me, "Vet", parent: pets.Id);
        var tax = await me.CategoryAsync("Tax");
        var cash = await me.AddAccountAsync("Cash");
        var entry = await me.AddAsync(new(TransactionType.Expense, MoneyClient.Start, 5, cash.Id, CategoryId: vet.Id));
        (await PostAsync(me, $"{vet.Id}/archive")).EnsureSuccessStatusCode();

        (await PostAsync(me, $"{pets.Id}/merge-into/{tax}")).EnsureSuccessStatusCode();

        (await me.GetOkAsync<TransactionDto>($"/api/v1/transactions/{entry.Id}")).CategoryId.Should().Be(tax);
    }

    [Fact]
    public async Task Nothing_new_goes_under_an_archived_parent_and_different_emoji_are_different_names()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var food = await me.CategoryAsync("Food");
        await AddAsync(me, "\U0001F354");
        await AddAsync(me, "\U0001F355");
        await AddAsync(me, "\u26FD");
        await AddAsync(me, "\u26BD");
        await AddAsync(me, "Gym");
        await (await TryAddAsync(me, "GYM")).ShouldFailOnAsync("name");

        (await PostAsync(me, $"{food}/archive")).EnsureSuccessStatusCode();
        await (await TryAddAsync(me, "Late", parent: food)).ShouldFailOnAsync("parentId");
    }
}
