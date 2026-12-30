using System;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using VirtoCommerce.AccountLockout.Data.Repositories;

namespace VirtoCommerce.AccountLockout.Tests.Data;

public abstract class DatabaseTestsBase : IDisposable
{
    private readonly SqliteConnection _connection;

    protected DatabaseTestsBase()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        using var dbContext = CreateDbContext();
        dbContext.Database.EnsureCreated();
    }

    public virtual void Dispose()
    {
        _connection.Dispose();
        GC.SuppressFinalize(this);
    }

    protected AccountLockoutDbContext CreateDbContext()
    {
        return new AccountLockoutDbContext(new DbContextOptionsBuilder<AccountLockoutDbContext>().UseSqlite(_connection).Options);
    }

    protected IAccountLockoutRepository CreateRepository()
    {
        return new AccountLockoutRepository(CreateDbContext());
    }
}
