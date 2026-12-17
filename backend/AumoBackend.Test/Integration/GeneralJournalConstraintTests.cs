namespace AumoBackend.Test.Integration;

using AumoBackend.AuApplication.Services.JournalEntry;
using AumoBackend.AuDomain.Models;
using Microsoft.EntityFrameworkCore;

/// <summary>Lapis kedua di database (Fase 2.8 butir 2): CHECK nominal tidak negatif dan indeks unik nomor transaksi.</summary>
[Collection(PostgresCollection.Name)]
public class GeneralJournalConstraintTests(PostgresFixture fixture)
{
    private static List<GeneralJournal> Rows(SeededUser u, string number, decimal debit = 100m, decimal credit = 100m, int entryId = 900001) =>
        GeneralJournalWriter.BuildRows(
            entryId,
            u.UserId,
            number,
            "General",
            SeededUser.Utc(2026, 1, 5),
            DateTime.UtcNow,
            null,
            new[]
            {
                new GeneralJournalWriter.Line(u.CashId, null, debit, 0m),
                new GeneralJournalWriter.Line(u.EquityId, null, 0m, credit),
            });

    [Fact]
    public async Task ValidRows_AreAccepted()
    {
        await using var db = fixture.CreateDb();
        var u = await SeededUser.CreateAsync(db);

        db.GeneralJournals.AddRange(Rows(u, "GJ26010001"));
        await db.SaveChangesAsync();

        Assert.Equal(2, await db.GeneralJournals.CountAsync(g => g.UserId == u.UserId));
    }

    [Fact]
    public async Task NegativeDebit_IsRejectedByDatabase()
    {
        await using var db = fixture.CreateDb();
        var u = await SeededUser.CreateAsync(db);

        db.GeneralJournals.AddRange(Rows(u, "GJ26010001", debit: -100m));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task NegativeCredit_IsRejectedByDatabase()
    {
        await using var db = fixture.CreateDb();
        var u = await SeededUser.CreateAsync(db);

        db.GeneralJournals.AddRange(Rows(u, "GJ26010001", credit: -100m));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task SameTransactionNumber_ForSameUser_IsRejectedByDatabase()
    {
        await using var db = fixture.CreateDb();
        var u = await SeededUser.CreateAsync(db);
        db.GeneralJournals.AddRange(Rows(u, "GJ26010001", entryId: 900001));
        await db.SaveChangesAsync();

        await using var second = fixture.CreateDb();
        second.GeneralJournals.AddRange(Rows(u, "GJ26010001", entryId: 900002));

        await Assert.ThrowsAsync<DbUpdateException>(() => second.SaveChangesAsync());
    }

    [Fact]
    public async Task SameTransactionNumber_ForDifferentUsers_IsAllowed()
    {
        await using var db = fixture.CreateDb();
        var first = await SeededUser.CreateAsync(db);
        var other = await SeededUser.CreateAsync(db);

        db.GeneralJournals.AddRange(Rows(first, "GJ26010001", entryId: 900003));
        db.GeneralJournals.AddRange(Rows(other, "GJ26010001", entryId: 900004));
        await db.SaveChangesAsync();

        Assert.Equal(2, await db.GeneralJournals.CountAsync(g => g.UserId == first.UserId));
        Assert.Equal(2, await db.GeneralJournals.CountAsync(g => g.UserId == other.UserId));
    }
}
