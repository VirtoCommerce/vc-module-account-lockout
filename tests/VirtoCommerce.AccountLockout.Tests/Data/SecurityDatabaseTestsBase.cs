using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using VirtoCommerce.Platform.Core.Security;
using Xunit;

namespace VirtoCommerce.AccountLockout.Tests.Data;

public abstract class SecurityDatabaseTestsBase : DatabaseTestsBase
{
    private readonly SqliteConnection _securityConnection = new("DataSource=:memory:");
    private readonly SqliteSecurityDbContext _securityDbContext;

    protected SecurityDatabaseTestsBase()
    {
        _securityConnection.Open();
        _securityDbContext = new SqliteSecurityDbContext(new DbContextOptionsBuilder<SqliteSecurityDbContext>().UseSqlite(_securityConnection).Options);
        _securityDbContext.Database.EnsureCreated();
    }

    public override void Dispose()
    {
        _securityDbContext.Dispose();
        _securityConnection.Dispose();
        base.Dispose();
    }

    protected async Task<ApplicationUser> SaveUserAsync(ApplicationUser user)
    {
        var createdDate = user.CreatedDate;
        _securityDbContext.Users.Add(user);
        await _securityDbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        await _securityDbContext.Users
            .Where(x => x.Id == user.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CreatedDate, createdDate), TestContext.Current.CancellationToken);

        return user;
    }

    protected Task SetLockoutEndAsync(string userId, DateTimeOffset? lockoutEnd)
    {
        return _securityDbContext.Users
            .Where(x => x.Id == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.LockoutEnd, lockoutEnd), TestContext.Current.CancellationToken);
    }

    protected Mock<UserManager<ApplicationUser>> CreateUserManager()
    {
        var userManager = new Mock<UserManager<ApplicationUser>>(Mock.Of<IUserStore<ApplicationUser>>(), null, null, null, null, null, null, null, null);
        userManager.Setup(x => x.Users).Returns(_securityDbContext.Users);

        return userManager;
    }
}
