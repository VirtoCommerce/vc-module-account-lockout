using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using VirtoCommerce.AccountLockout.Data.Repositories;

namespace VirtoCommerce.AccountLockout.Data.PostgreSql;

public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AccountLockoutDbContext>
{
    public AccountLockoutDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<AccountLockoutDbContext>();
        var connectionString = args.Length != 0 ? args[0] : "Server=localhost;Username=virto;Password=virto;Database=VirtoCommerce3;";

        builder.UseNpgsql(
            connectionString,
            options => options.MigrationsAssembly(typeof(PostgreSqlDataAssemblyMarker).Assembly.GetName().Name));

        return new AccountLockoutDbContext(builder.Options);
    }
}
