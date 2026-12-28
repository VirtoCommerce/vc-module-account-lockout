using System.Reflection;
using Microsoft.EntityFrameworkCore;
using VirtoCommerce.AccountLockout.Data.Models;
using VirtoCommerce.Platform.Data.Infrastructure;

namespace VirtoCommerce.AccountLockout.Data.Repositories;

public class AccountLockoutDbContext : DbContextBase
{
    public AccountLockoutDbContext(DbContextOptions<AccountLockoutDbContext> options)
        : base(options)
    {
    }

    protected AccountLockoutDbContext(DbContextOptions options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<UserInactivityStateEntity>().ToTable("UserInactivityState").HasKey(x => x.UserId);
        modelBuilder.Entity<UserInactivityStateEntity>().HasIndex(x => x.LockedDate);
        modelBuilder.Entity<UserInactivityStateEntity>().HasIndex(x => x.WarningDay);

        modelBuilder.Entity<LockoutJournalEntryEntity>().ToTable("LockoutJournalEntry").HasKey(x => x.Id);
        modelBuilder.Entity<LockoutJournalEntryEntity>().Property(x => x.Id).HasMaxLength(IdLength).ValueGeneratedOnAdd();
        modelBuilder.Entity<LockoutJournalEntryEntity>().HasIndex(x => new { x.UserId, x.EventDate });
        modelBuilder.Entity<LockoutJournalEntryEntity>().HasIndex(x => x.EventDate);

        switch (Database.ProviderName)
        {
            case "Pomelo.EntityFrameworkCore.MySql":
                modelBuilder.ApplyConfigurationsFromAssembly(Assembly.Load("VirtoCommerce.AccountLockout.Data.MySql"));
                break;
            case "Npgsql.EntityFrameworkCore.PostgreSQL":
                modelBuilder.ApplyConfigurationsFromAssembly(Assembly.Load("VirtoCommerce.AccountLockout.Data.PostgreSql"));
                break;
            case "Microsoft.EntityFrameworkCore.SqlServer":
                modelBuilder.ApplyConfigurationsFromAssembly(Assembly.Load("VirtoCommerce.AccountLockout.Data.SqlServer"));
                break;
        }
    }
}
