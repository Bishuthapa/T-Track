using System.Reflection;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using TTrack.API.Modules.Accounts.Entities;
using TTrack.API.Modules.Budgets.Entities;
using TTrack.API.Modules.Categories.Entities;
using TTrack.API.Modules.Transactions.Entities;
using TTrack.API.Platform.Auth;
using TTrack.API.Platform.Household;
using TTrack.API.Platform.Household.Entities;
using TTrack.API.Platform.Time;

namespace TTrack.API.Platform.Data;

/// <summary>
/// The one EF Core context. Enforces CONVENTIONS Rule 2 in two places:
/// <list type="number">
/// <item>Global query filters: every <see cref="HouseholdEntity"/> is limited to the signed-in member's household and
/// hides soft-deleted rows; every <see cref="IVisibleEntity"/> additionally hides other members' Private rows.</item>
/// <item><see cref="SaveChangesAsync(bool, CancellationToken)"/>: fills HouseholdId / CreatedByUserId / OwnerUserId on
/// insert, refuses to change them afterwards, refuses to write into another household, and turns deletes into soft deletes.</item>
/// </list>
/// Code that must look across households (sign-in, invite redemption) calls <c>IgnoreQueryFilters()</c> explicitly.
/// </summary>
public class AppDbContext : IdentityDbContext<AppUser>
{
    private readonly ICurrentMember _member;
    private readonly IClock _clock;

    public AppDbContext(DbContextOptions<AppDbContext> options, ICurrentMember member, IClock clock)
        : base(options)
    {
        _member = member;
        _clock = clock;
    }

    /// <summary>For subclasses (tests add their own entity types).</summary>
    protected AppDbContext(DbContextOptions options, ICurrentMember member, IClock clock)
        : base(options)
    {
        _member = member;
        _clock = clock;
    }

    // Read by the query filters on every query (EF parameterises them per context instance).
    // No member => 0 / "" => the filters match nothing.
    internal int CurrentHouseholdId => _member.HouseholdId ?? 0;
    internal string CurrentUserId => _member.UserId ?? "";

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Household.Entities.Household> Households => Set<Household.Entities.Household>();
    public DbSet<HouseholdMember> HouseholdMembers => Set<HouseholdMember>();
    public DbSet<HouseholdInvite> HouseholdInvites => Set<HouseholdInvite>();
    public DbSet<HouseholdSettings> HouseholdSettings => Set<HouseholdSettings>();
    public DbSet<UserSettings> UserSettings => Set<UserSettings>();
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<TransactionTag> TransactionTags => Set<TransactionTag>();
    public DbSet<Budget> Budgets => Set<Budget>();

    /// <summary>
    /// For names people type. Linguistic collations call many symbols equal (two emoji, ✅ and ❌), so these columns
    /// compare byte for byte, and every query that should ignore case says so with ToUpper / UPPER.
    /// </summary>
    private const string NameCollation = "Latin1_General_100_BIN2";

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        // CONVENTIONS Rule 1: money is decimal(19,4) everywhere.
        builder.Properties<decimal>().HavePrecision(19, 4);
        // Timestamps are stored UTC and read back as Kind=Utc so JSON carries the trailing Z.
        builder.Properties<DateTime>().HaveConversion<UtcConverter>();
        builder.Properties<DateTime?>().HaveConversion<NullableUtcConverter>();
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        b.Entity<RefreshToken>(e =>
        {
            e.ToTable("RefreshToken", "auth");
            e.Property(x => x.UserId).HasMaxLength(450);
            e.Property(x => x.TokenHash).HasMaxLength(64).IsFixedLength();
            e.Property(x => x.ReplacedByTokenHash).HasMaxLength(64).IsFixedLength();
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => new { x.UserId, x.FamilyId });
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Household.Entities.Household>(e =>
        {
            e.ToTable("Household", "auth");
            e.Property(x => x.Name).HasMaxLength(100);
        });

        b.Entity<HouseholdMember>(e =>
        {
            e.ToTable("HouseholdMember", "auth");
            e.Property(x => x.UserId).HasMaxLength(450);
            e.Property(x => x.DisplayName).HasMaxLength(60);
            e.HasIndex(x => x.UserId).IsUnique(); // one household per user (v1)
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<HouseholdInvite>(e =>
        {
            e.ToTable("HouseholdInvite", "auth");
            e.Property(x => x.CodeHash).HasMaxLength(64).IsFixedLength();
            e.Property(x => x.UsedByUserId).HasMaxLength(450);
            e.HasIndex(x => x.CodeHash).IsUnique();
        });

        b.Entity<HouseholdSettings>(e =>
        {
            e.ToTable("HouseholdSettings", "auth");
            e.Property(x => x.HomeCurrency).HasMaxLength(3).IsFixedLength();
            e.Property(x => x.TimeZone).HasMaxLength(64);
            e.HasIndex(x => x.HouseholdId).IsUnique();
        });

        b.Entity<UserSettings>(e =>
        {
            e.ToTable("UserSettings", "auth");
            e.HasKey(x => x.UserId);
            e.Property(x => x.UserId).HasMaxLength(450);
            e.HasOne<AppUser>().WithOne().HasForeignKey<UserSettings>(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        ConfigureMoney(b);
        ConfigureHouseholdEntities(b);

        // A transaction has no visibility of its own: it is visible when at least one of its accounts is. Accounts here
        // is itself filtered, so this follows the household + Shared/Private rules above. A transfer between someone
        // else's Private account and a Shared one therefore IS returned; TransactionMapper hides the private side.
        b.Entity<Transaction>().HasQueryFilter(t =>
            t.HouseholdId == CurrentHouseholdId
            && !t.IsDeleted
            && Accounts.Any(a => a.Id == t.AccountId || a.Id == t.ToAccountId));
    }

    private static void ConfigureMoney(ModelBuilder b)
    {
        b.Entity<Account>(e =>
        {
            e.ToTable("Account", "money");
            e.Property(x => x.Name).HasMaxLength(100);
            e.Property(x => x.Institution).HasMaxLength(100);
            e.Property(x => x.Currency).HasMaxLength(3).IsFixedLength();
            // Visibility is part of it: the household owner may rename a member's Shared account, and must never run into
            // (and so learn about) a Private account of that member with the same name.
            e.HasIndex(x => new { x.HouseholdId, x.OwnerUserId, x.Visibility, x.Name }).IsUnique().HasFilter("[IsArchived] = 0 AND [IsDeleted] = 0");
        });

        b.Entity<Category>(e =>
        {
            e.ToTable("Category", "money");
            e.Property(x => x.Name).HasMaxLength(60).UseCollation(NameCollation);
            e.Property(x => x.SystemKey).HasMaxLength(40);
            e.Property(x => x.Color).HasMaxLength(7);
            e.Property(x => x.Icon).HasMaxLength(30);
            e.HasOne<Category>().WithMany().HasForeignKey(x => x.ParentId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.HouseholdId, x.Kind, x.ParentId, x.Name }).IsUnique().HasFilter("[IsDeleted] = 0");
        });

        b.Entity<Budget>(e =>
        {
            e.ToTable("Budget", "money");
            // One household budget a month, and one personal budget a month per person.
            e.HasIndex(x => new { x.HouseholdId, x.PeriodStart }, "UX_Budget_Household").IsUnique()
                .HasFilter("[Visibility] = 0 AND [IsDeleted] = 0");
            e.HasIndex(x => new { x.HouseholdId, x.OwnerUserId, x.PeriodStart }, "UX_Budget_Personal").IsUnique()
                .HasFilter("[Visibility] = 1 AND [IsDeleted] = 0");
            e.OwnsMany(x => x.Lines, l =>
            {
                l.ToTable("BudgetLine", "money");
                l.WithOwner().HasForeignKey(x => x.BudgetId);
                l.HasKey(x => new { x.BudgetId, x.CategoryId });
                l.HasOne<Category>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            });
        });

        b.Entity<TransactionTag>(e =>
        {
            e.ToTable("TransactionTag", "money");
            e.HasKey(x => new { x.TransactionId, x.Name });
            e.Property(x => x.Name).HasMaxLength(TransactionTag.MaxLength).UseCollation(NameCollation);
            // Deleting an entry is a soft delete, so its tags stay for when it is restored.
            e.HasOne<Transaction>().WithMany().HasForeignKey(x => x.TransactionId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.Name);
        });

        b.Entity<Transaction>(e =>
        {
            e.ToTable("Transactions", "money");
            e.Property(x => x.Payee).HasMaxLength(100);
            e.Property(x => x.Note).HasMaxLength(500);
            e.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Account>().WithMany().HasForeignKey(x => x.ToAccountId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Category>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Transaction>().WithMany().HasForeignKey(x => x.FeeForTransactionId).OnDelete(DeleteBehavior.Restrict);
            // One live fee per transfer. A second one would break every list that shows the transfer.
            e.HasIndex(x => x.FeeForTransactionId).IsUnique().HasFilter("[FeeForTransactionId] IS NOT NULL AND [IsDeleted] = 0");
            e.HasIndex(x => new { x.HouseholdId, x.Date });
            e.HasIndex(x => new { x.HouseholdId, x.AccountId, x.Date });
            e.HasIndex(x => new { x.HouseholdId, x.ToAccountId, x.Date }).HasFilter("[ToAccountId] IS NOT NULL");
            e.HasIndex(x => new { x.HouseholdId, x.CategoryId, x.Date });
            e.HasIndex(x => new { x.HouseholdId, x.CreatedByUserId, x.ClientRequestId }).IsUnique().HasFilter("[ClientRequestId] IS NOT NULL");
        });
    }

    /// <summary>Common columns, household FK and the Rule 2 query filters for every <see cref="HouseholdEntity"/>.</summary>
    private void ConfigureHouseholdEntities(ModelBuilder b)
    {
        var configure = typeof(AppDbContext).GetMethod(nameof(ConfigureHouseholdEntity), BindingFlags.NonPublic | BindingFlags.Instance)!;
        foreach (var type in b.Model.GetEntityTypes()
                     .Where(t => t.BaseType == null && typeof(HouseholdEntity).IsAssignableFrom(t.ClrType))
                     .Select(t => t.ClrType)
                     .ToList())
        {
            configure.MakeGenericMethod(type).Invoke(this, [b]);
        }
    }

    private void ConfigureHouseholdEntity<T>(ModelBuilder b) where T : HouseholdEntity
    {
        var e = b.Entity<T>();
        e.Property(x => x.CreatedByUserId).HasMaxLength(450);
        e.HasOne<Household.Entities.Household>().WithMany().HasForeignKey(x => x.HouseholdId).OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => x.HouseholdId);

        if (typeof(IVisibleEntity).IsAssignableFrom(typeof(T)))
        {
            e.Property(nameof(IVisibleEntity.OwnerUserId)).HasMaxLength(450);
            e.HasQueryFilter(x => x.HouseholdId == CurrentHouseholdId
                                  && !x.IsDeleted
                                  && (((IVisibleEntity)x).Visibility == Visibility.Shared
                                      || ((IVisibleEntity)x).OwnerUserId == CurrentUserId));
        }
        else
        {
            e.HasQueryFilter(x => x.HouseholdId == CurrentHouseholdId && !x.IsDeleted);
        }
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyRules();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ApplyRules();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void ApplyRules()
    {
        var now = _clock.UtcNow;
        foreach (var entry in ChangeTracker.Entries<HouseholdEntity>().ToList())
        {
            var entity = entry.Entity;
            switch (entry.State)
            {
                case EntityState.Added:
                    if (entity.HouseholdId == 0)
                        entity.HouseholdId = _member.HouseholdId
                            ?? throw new InvalidOperationException($"{entry.Metadata.ClrType.Name}: no household to save into.");
                    else if (_member.HouseholdId is { } hid && entity.HouseholdId != hid)
                        throw new InvalidOperationException($"{entry.Metadata.ClrType.Name}: cannot write into another household.");

                    if (entity.CreatedByUserId == "")
                        entity.CreatedByUserId = _member.UserId
                            ?? throw new InvalidOperationException($"{entry.Metadata.ClrType.Name}: no member to record as creator.");

                    if (entity is IVisibleEntity visible && visible.OwnerUserId == "")
                        visible.OwnerUserId = entity.CreatedByUserId;

                    entity.CreatedAt = now;
                    entity.UpdatedAt = now;
                    break;

                case EntityState.Modified:
                    if (entry.Property(x => x.HouseholdId).IsModified || entry.Property(x => x.CreatedByUserId).IsModified)
                        throw new InvalidOperationException($"{entry.Metadata.ClrType.Name}: HouseholdId and CreatedByUserId are write-once.");
                    if (entity is IVisibleEntity && entry.Property(nameof(IVisibleEntity.OwnerUserId)).IsModified)
                        throw new InvalidOperationException($"{entry.Metadata.ClrType.Name}: OwnerUserId is write-once.");
                    entity.UpdatedAt = now;
                    break;

                case EntityState.Deleted:
                    // CONVENTIONS Rule 5: soft delete.
                    entry.State = EntityState.Modified;
                    entity.IsDeleted = true;
                    entity.UpdatedAt = now;
                    break;
            }
        }
    }

    private sealed class UtcConverter() : ValueConverter<DateTime, DateTime>(
        v => v.Kind == DateTimeKind.Utc ? v : v.ToUniversalTime(),
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    private sealed class NullableUtcConverter() : ValueConverter<DateTime?, DateTime?>(
        v => v == null ? v : v.Value.Kind == DateTimeKind.Utc ? v : v.Value.ToUniversalTime(),
        v => v == null ? v : DateTime.SpecifyKind(v.Value, DateTimeKind.Utc));
}
