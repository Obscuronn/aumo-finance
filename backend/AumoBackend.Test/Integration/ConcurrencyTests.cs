namespace AumoBackend.Test.Integration;

using AumoBackend.AuApplication.Services;
using AumoBackend.AuApplication.Services.JournalEntry;
using AumoBackend.AuDomain.Domain;
using Microsoft.EntityFrameworkCore;

/// <summary>Kontrol konkurensi (Fase 2.8 butir 3): kunci per pengguna dan nomor transaksi yang ikut transaksi.</summary>
[Collection(PostgresCollection.Name)]
public class ConcurrencyTests(PostgresFixture fixture)
{
    private static PostJournalCommand Command(SeededUser u, decimal amount) =>
        new(
            u.UserId,
            "General",
            SeededUser.Utc(2026, 1, 5),
            new[] { new JournalLine(u.CashId, "Kas", amount, 0m), new JournalLine(u.EquityId, "Modal", 0m, amount) },
            null,
            null);

    [Fact]
    public async Task ConcurrentPosts_ForSameUser_GetDistinctNumbersAndIds()
    {
        await using var seed = fixture.CreateDb();
        var u = await SeededUser.CreateAsync(seed);

        var tasks = Enumerable.Range(1, 10).Select(async i =>
        {
            await using var db = fixture.CreateDb();
            return await TestPosting.For(db).PostAsync(Command(u, i * 10m));
        });
        var posted = await Task.WhenAll(tasks);

        Assert.Equal(10, posted.Select(p => p.TransactionNumber).Distinct().Count());
        Assert.Equal(10, posted.Select(p => p.JournalEntryId).Distinct().Count());

        await using var verify = fixture.CreateDb();
        Assert.Equal(20, await verify.GeneralJournals.CountAsync(g => g.UserId == u.UserId));
    }

    [Fact]
    public async Task RolledBackTransaction_DoesNotConsumeTransactionNumber()
    {
        await using var db = fixture.CreateDb();
        var u = await SeededUser.CreateAsync(db);
        var numbers = new TransactionNumberService(db);
        var date = SeededUser.Utc(2026, 1, 5);

        string first;
        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            first = await numbers.GenerateAsync(u.UserId, "General", date);
            await tx.RollbackAsync();
        }

        var second = await numbers.GenerateAsync(u.UserId, "General", date);

        Assert.Equal(first, second);
    }

    [Fact]
    public async Task AcquireLock_OutsideTransaction_Throws()
    {
        await using var db = fixture.CreateDb();

        await Assert.ThrowsAsync<InvalidOperationException>(() => UserPeriodLock.AcquireAsync(db, Guid.NewGuid()));
    }

    [Fact]
    public async Task Lock_BlocksSecondTransaction_OfSameUser_UntilFirstCompletes()
    {
        var userId = Guid.NewGuid();
        await using var first = fixture.CreateDb();
        await using var second = fixture.CreateDb();

        await using var tx1 = await first.Database.BeginTransactionAsync();
        await UserPeriodLock.AcquireAsync(first, userId);

        await using var tx2 = await second.Database.BeginTransactionAsync();
        var waiting = UserPeriodLock.AcquireAsync(second, userId);

        await Task.Delay(500);
        Assert.False(waiting.IsCompleted);

        await tx1.CommitAsync();
        await waiting.WaitAsync(TimeSpan.FromSeconds(10));
        await tx2.CommitAsync();
    }

    [Fact]
    public async Task Lock_DoesNotBlock_DifferentUsers()
    {
        await using var first = fixture.CreateDb();
        await using var second = fixture.CreateDb();

        await using var tx1 = await first.Database.BeginTransactionAsync();
        await UserPeriodLock.AcquireAsync(first, Guid.NewGuid());

        await using var tx2 = await second.Database.BeginTransactionAsync();
        await UserPeriodLock.AcquireAsync(second, Guid.NewGuid()).WaitAsync(TimeSpan.FromSeconds(5));
    }
}
