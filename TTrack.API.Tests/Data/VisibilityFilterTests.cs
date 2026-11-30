using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using TTrack.API.Platform.Data;
using TTrack.API.Platform.Household;
using TTrack.API.Platform.Household.Entities;
using TTrack.API.Tests.Infrastructure;
using HouseholdRow = TTrack.API.Platform.Household.Entities.Household;

namespace TTrack.API.Tests.Data;

/// <summary>
/// CONVENTIONS Rule 2 at the database layer, before any real Shared/Private entity exists (Accounts arrive in Phase 1).
/// A test-only <see cref="Wallet"/> implements <see cref="IVisibleEntity"/>; AppDbContext must apply the same household
/// + visibility filters and write rules to it that it will apply to Account, Loan and Goal.
/// </summary>
public sealed class VisibilityFilterTests : IAsyncLifetime
{
    private static readonly string Connection = TestDatabase.ConnectionString("TTrack_Test_Filters");
    private int _home, _neighbours;

    public sealed class Wallet : HouseholdEntity, IVisibleEntity
    {
        public string Name { get; set; } = "";
        public string OwnerUserId { get; set; } = "";
        public Visibility Visibility { get; set; }
    }

    private sealed class FakeMember(string? userId, int? householdId) : ICurrentMember
    {
        public bool IsAuthenticated => userId is not null;
        public string? UserId => userId;
        public int? HouseholdId => householdId;
        public MemberRole? Role => MemberRole.Member;
    }

    private sealed class FilterTestContext(DbContextOptions options, ICurrentMember member)
        : AppDbContext(options, member, new TestClock())
    {
        public DbSet<Wallet> Wallets => Set<Wallet>();

        protected override void OnModelCreating(ModelBuilder b)
        {
            b.Entity<Wallet>().ToTable("Wallet", "test");
            base.OnModelCreating(b);
        }
    }

    private static FilterTestContext As(string? userId, int? householdId) =>
        new(new DbContextOptionsBuilder<FilterTestContext>().UseSqlServer(Connection).Options, new FakeMember(userId, householdId));

    public async Task InitializeAsync()
    {
        await using var db = As(null, null);
        await db.Database.EnsureDeletedAsync();
        await db.Database.EnsureCreatedAsync();

        var home = new HouseholdRow { Name = "Home", CreatedAt = DateTime.UtcNow };
        var neighbours = new HouseholdRow { Name = "Neighbours", CreatedAt = DateTime.UtcNow };
        db.AddRange(home, neighbours);
        await db.SaveChangesAsync();
        (_home, _neighbours) = (home.Id, neighbours.Id);

        await AddWalletAsync("dad", _home, "Family bank", Visibility.Shared);
        await AddWalletAsync("dad", _home, "Dad's pocket cash", Visibility.Private);
        await AddWalletAsync("mum", _home, "Mum's eSewa", Visibility.Private);
        await AddWalletAsync("neighbour", _neighbours, "Neighbour bank", Visibility.Shared);
    }

    private async Task AddWalletAsync(string user, int household, string name, Visibility visibility)
    {
        await using var db = As(user, household);
        db.Wallets.Add(new Wallet { Name = name, Visibility = visibility });
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<string[]> NamesSeenBy(string user, int household)
    {
        await using var db = As(user, household);
        return await db.Wallets.OrderBy(w => w.Name).Select(w => w.Name).ToArrayAsync();
    }

    [Fact]
    public async Task Each_member_sees_shared_items_plus_only_their_own_private_ones()
    {
        (await NamesSeenBy("dad", _home)).Should().Equal("Dad's pocket cash", "Family bank");
        (await NamesSeenBy("mum", _home)).Should().Equal("Family bank", "Mum's eSewa");
    }

    [Fact]
    public async Task Another_household_sees_none_of_it()
    {
        (await NamesSeenBy("neighbour", _neighbours)).Should().Equal("Neighbour bank");
    }

    [Fact]
    public async Task Nobody_signed_in_sees_nothing()
    {
        await using var db = As(null, null);
        (await db.Wallets.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Insert_fills_household_creator_and_owner_from_the_signed_in_member()
    {
        await using var db = As("mum", _home);
        var w = new Wallet { Name = "Mum's cash", Visibility = Visibility.Private };
        db.Wallets.Add(w);
        await db.SaveChangesAsync();

        w.HouseholdId.Should().Be(_home);
        w.CreatedByUserId.Should().Be("mum");
        w.OwnerUserId.Should().Be("mum");
        w.CreatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task Writing_into_another_household_is_refused()
    {
        await using var db = As("neighbour", _neighbours);
        db.Wallets.Add(new Wallet { Name = "Sneaky", HouseholdId = _home });

        var act = () => db.SaveChangesAsync();
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*another household*");
    }

    [Fact]
    public async Task Household_and_owner_are_write_once()
    {
        await using var db = As("dad", _home);
        var bank = await db.Wallets.SingleAsync(w => w.Name == "Family bank");

        bank.HouseholdId = _neighbours;
        await FluentActions.Awaiting(() => db.SaveChangesAsync()).Should().ThrowAsync<InvalidOperationException>();

        db.ChangeTracker.Clear();
        bank = await db.Wallets.SingleAsync(w => w.Name == "Family bank");
        bank.OwnerUserId = "mum";
        await FluentActions.Awaiting(() => db.SaveChangesAsync()).Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Delete_is_a_soft_delete()
    {
        await using (var db = As("dad", _home))
        {
            db.Wallets.Remove(await db.Wallets.SingleAsync(w => w.Name == "Dad's pocket cash"));
            await db.SaveChangesAsync();
        }

        (await NamesSeenBy("dad", _home)).Should().Equal("Family bank");
        await using var raw = As(null, null);
        (await raw.Wallets.IgnoreQueryFilters().SingleAsync(w => w.Name == "Dad's pocket cash")).IsDeleted.Should().BeTrue();
    }
}
