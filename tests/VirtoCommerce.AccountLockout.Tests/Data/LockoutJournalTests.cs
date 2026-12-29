using System;
using System.Linq;
using System.Threading.Tasks;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.AccountLockout.Data.Services;
using Xunit;
using static VirtoCommerce.AccountLockout.Tests.TestData;

namespace VirtoCommerce.AccountLockout.Tests.Data;

[Trait("Category", "Unit")]
public class LockoutJournalTests : DatabaseTestsBase
{
    [Fact]
    public async Task SearchAsync_Should_ReturnEntriesOfUser_When_UserIdIsSet()
    {
        // Arrange
        await AddAsync("user-1", LockoutJournalEventType.WarningSent, 2);
        await AddAsync("user-1", LockoutJournalEventType.Locked, 1);
        await AddAsync("user-2", LockoutJournalEventType.Locked, 1);

        // Act
        var result = await CreateSearchService().SearchAsync(new LockoutJournalSearchCriteria { UserId = "user-1", Take = 10 });

        // Assert
        Assert.Equal(2, result.TotalCount);
        Assert.All(result.Results, x => Assert.Equal("user-1", x.UserId));
    }

    [Fact]
    public async Task SearchAsync_Should_ReturnNewestFirst_When_SortIsNotSet()
    {
        // Arrange
        await AddAsync("user-1", LockoutJournalEventType.WarningSent, 2);
        await AddAsync("user-1", LockoutJournalEventType.Locked, 1);

        // Act
        var result = await CreateSearchService().SearchAsync(new LockoutJournalSearchCriteria { Take = 10 });

        // Assert
        Assert.Equal([LockoutJournalEventType.Locked, LockoutJournalEventType.WarningSent], result.Results.Select(x => x.EventType));
    }

    [Fact]
    public async Task SearchAsync_Should_OrderEntriesOfSameDateById_When_SortIsByDate()
    {
        // Arrange
        await AddAsync("user-1", LockoutJournalEventType.Locked, 1);
        await AddAsync("user-2", LockoutJournalEventType.Locked, 1);
        await AddAsync("user-3", LockoutJournalEventType.Locked, 1);
        var criteria = new LockoutJournalSearchCriteria { Sort = "EventDate:desc", Take = 10 };

        // Act
        var result = await CreateSearchService().SearchAsync(criteria);

        // Assert
        Assert.Equal(result.Results.Select(x => x.Id).Order(StringComparer.Ordinal), result.Results.Select(x => x.Id));
    }

    [Fact]
    public async Task SearchAsync_Should_ReturnPageOfEventType_When_EventTypeAndPagingAreSet()
    {
        // Arrange
        await AddAsync("user-1", LockoutJournalEventType.Locked, 3);
        await AddAsync("user-2", LockoutJournalEventType.Locked, 2);
        await AddAsync("user-3", LockoutJournalEventType.Skipped, 1);

        // Act
        var result = await CreateSearchService().SearchAsync(new LockoutJournalSearchCriteria { EventTypes = [LockoutJournalEventType.Locked], Skip = 1, Take = 1 });

        // Assert
        Assert.Equal(2, result.TotalCount);
        Assert.Equal("user-1", Assert.Single(result.Results).UserId);
    }

    [Fact]
    public async Task AddAsync_Should_CutDetails_When_TheyAreLongerThanColumn()
    {
        // Arrange
        var entry = Entry("user-1", LockoutJournalEventType.Locked, 0);
        entry.Details = new string('x', 2000);

        // Act
        await new LockoutJournalService(CreateRepository).AddAsync(entry);

        // Assert
        var saved = Assert.Single((await CreateSearchService().SearchAsync(new LockoutJournalSearchCriteria { Take = 1 })).Results);
        Assert.Equal(1024, saved.Details.Length);
    }

    [Theory]
    [InlineData(LockoutJournalEventType.Locked, 1, true)]
    [InlineData(LockoutJournalEventType.Locked, 2, false)]
    [InlineData(LockoutJournalEventType.WarningSent, 1, false)]
    public async Task IsLockRecordedAsync_Should_IgnoreOlderLocksAndOtherEvents_When_DateIsSet(LockoutJournalEventType eventType, int daysAgo, bool expected)
    {
        // Arrange
        await AddAsync("user-1", eventType, daysAgo);
        await AddAsync("user-2", LockoutJournalEventType.Locked, 0);

        // Act
        var result = await new LockoutJournalService(CreateRepository).IsLockRecordedAsync("user-1", Now.AddDays(-1));

        // Assert
        Assert.Equal(expected, result);
    }

    [Fact]
    public async Task GetLastLockDatesAsync_Should_ReturnLatestLockOfEachUser_When_UsersHaveSeveralEvents()
    {
        // Arrange
        await AddAsync("user-1", LockoutJournalEventType.Locked, 5);
        await AddAsync("user-1", LockoutJournalEventType.Locked, 2);
        await AddAsync("user-1", LockoutJournalEventType.Unlocked, 1);
        await AddAsync("user-2", LockoutJournalEventType.WarningSent, 1);
        await AddAsync("user-3", LockoutJournalEventType.Locked, 0);

        // Act
        var result = await new LockoutJournalService(CreateRepository).GetLastLockDatesAsync(["user-1", "user-2"]);

        // Assert
        var lastLockDate = Assert.Single(result);
        Assert.Equal("user-1", lastLockDate.Key);
        Assert.Equal(Now.AddDays(-2), lastLockDate.Value);
    }

    private Task AddAsync(string userId, LockoutJournalEventType eventType, int daysAgo)
    {
        return new LockoutJournalService(CreateRepository).AddAsync(Entry(userId, eventType, daysAgo));
    }

    private static LockoutJournalEntry Entry(string userId, LockoutJournalEventType eventType, int daysAgo)
    {
        return new LockoutJournalEntry
        {
            UserId = userId,
            UserType = "Customer",
            EventType = eventType,
            Reason = "Inactivity",
            EventDate = Now.AddDays(-daysAgo),
            Initiator = "system",
        };
    }

    private LockoutJournalSearchService CreateSearchService()
    {
        return new LockoutJournalSearchService(CreateRepository);
    }
}
