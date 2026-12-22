namespace AumoBackend.Test.Integration;

using AumoBackend.AuApplication.ViewModels;
using AumoBackend.AuApplication.ViewModels.Reports;
using AumoBackend.AuDomain.Domain;
using AumoBackend.AuInfrastructure.Data;
using AumoBackend.AuInfrastructure.Services.JournalEntry;
using Microsoft.EntityFrameworkCore;

[Collection(PostgresCollection.Name)]
public class CorrectingEntryTests(PostgresFixture fixture)
{
    private static JournalEntryService Service(AppDbContext db) =>
        new(db, new TransactionNumberService(db), TestPosting.For(db));

    private static Task<GeneralJournalResponseDto> PostSourceAsync(AppDbContext db, SeededUser u, string type, DateTime date, decimal amount) =>
        Service(db).CreateAsync(u.UserId, new CreateGeneralJournalRequest
        {
            JournalType = type,
            EntryDate = date,
            Lines = new()
            {
                new() { AccountId = u.CashId, LineDescription = "Salah catat", Debit = amount },
                new() { AccountId = u.EquityId, LineDescription = "Salah catat", Credit = amount },
            },
        });

    private static CreateCorrectingEntryRequest Correction(SeededUser u, DateTime date, decimal amount, string reason = "Salah nominal") => new()
    {
        EntryDate = date,
        Reason = reason,
        Lines = new()
        {
            new() { AccountId = u.CashId, Debit = amount },
            new() { AccountId = u.EquityId, Credit = amount },
        },
    };

    [Fact]
    public async Task Correct_PostsNewEntryLinkedToSource_AndLeavesSourceUntouched()
    {
        await using var db = fixture.CreateDb();
        var u = await SeededUser.CreateAsync(db);
        var source = await PostSourceAsync(db, u, "General", SeededUser.Utc(2026, 1, 5), 1000m);

        var result = await Service(db).CreateCorrectingAsync(u.UserId, source.Id, Correction(u, SeededUser.Utc(2026, 1, 10), 200m));

        Assert.NotEqual(source.Id, result.Id);
        Assert.Equal("General", result.JournalType);
        Assert.Equal("CE26010001", result.TransactionNumber);
        Assert.Equal(GeneralJournalWriter.PostedStatus, result.Status);

        await using var verify = fixture.CreateDb();
        var sourceRows = await verify.GeneralJournals.AsNoTracking()
            .Where(g => g.UserId == u.UserId && g.JournalEntryId == source.Id)
            .OrderBy(g => g.LineOrder).ToListAsync();

        Assert.Equal(2, sourceRows.Count);
        Assert.All(sourceRows, r => Assert.Null(r.UpdatedAt));
        Assert.Equal(1000m, sourceRows.Sum(r => r.Debit));
        Assert.Equal(1000m, sourceRows.Sum(r => r.Credit));
        Assert.All(sourceRows, r => Assert.Equal("Salah catat", r.LineDescription));

        var correctionRows = await verify.GeneralJournals.AsNoTracking()
            .Where(g => g.UserId == u.UserId && g.JournalEntryId == result.Id).ToListAsync();

        Assert.Equal(2, correctionRows.Count);
        Assert.All(correctionRows, r => Assert.Equal(source.Id, r.SourceJournalEntryId));
        Assert.All(correctionRows, r => Assert.StartsWith($"Correcting {source.TransactionNumber}: Salah nominal", r.LineDescription));
    }

    [Fact]
    public async Task Correct_AdjustingSource_KeepsAdjustingType()
    {
        await using var db = fixture.CreateDb();
        var u = await SeededUser.CreateAsync(db);
        var source = await PostSourceAsync(db, u, "Adjusting", SeededUser.Utc(2026, 1, 20), 500m);

        var result = await Service(db).CreateCorrectingAsync(u.UserId, source.Id, Correction(u, SeededUser.Utc(2026, 1, 25), 50m));

        Assert.Equal("Adjusting", result.JournalType);
        Assert.StartsWith("CE2601", result.TransactionNumber);
    }

    [Fact]
    public async Task Correct_SourceInClosedPeriod_IsAllowedWhenDatedInOpenPeriod()
    {
        await using var db = fixture.CreateDb();
        var u = await SeededUser.CreateAsync(db);

        int sourceId = await GeneralJournalWriter.NextJournalEntryIdAsync(db);
        db.GeneralJournals.AddRange(GeneralJournalWriter.BuildRows(
            sourceId, u.UserId, "GJ25120001", "General", SeededUser.Utc(2025, 12, 15), DateTime.UtcNow, null,
            new[]
            {
                new GeneralJournalWriter.Line(u.CashId, "Setoran", 300m, 0m),
                new GeneralJournalWriter.Line(u.EquityId, "Setoran", 0m, 300m),
            }));
        await db.SaveChangesAsync();

        var result = await Service(db).CreateCorrectingAsync(u.UserId, sourceId, Correction(u, SeededUser.Utc(2026, 1, 12), 30m));

        Assert.Equal(SeededUser.Utc(2026, 1, 12), result.EntryDate);

        await using var verify = fixture.CreateDb();
        Assert.Equal(2, await verify.GeneralJournals.CountAsync(g => g.UserId == u.UserId && g.JournalEntryId == sourceId));
    }

    [Fact]
    public async Task Correct_DateInClosedPeriod_Throws()
    {
        await using var db = fixture.CreateDb();
        var u = await SeededUser.CreateAsync(db);

        int sourceId = await GeneralJournalWriter.NextJournalEntryIdAsync(db);
        db.GeneralJournals.AddRange(GeneralJournalWriter.BuildRows(
            sourceId, u.UserId, "GJ25120001", "General", SeededUser.Utc(2025, 12, 15), DateTime.UtcNow, null,
            new[]
            {
                new GeneralJournalWriter.Line(u.CashId, "Setoran", 300m, 0m),
                new GeneralJournalWriter.Line(u.EquityId, "Setoran", 0m, 300m),
            }));
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<DomainRuleViolation>(() =>
            Service(db).CreateCorrectingAsync(u.UserId, sourceId, Correction(u, SeededUser.Utc(2025, 12, 20), 30m)));

        Assert.Equal(2, await db.GeneralJournals.CountAsync(g => g.UserId == u.UserId));
    }

    [Fact]
    public async Task Correct_DateEarlierThanSource_Throws()
    {
        await using var db = fixture.CreateDb();
        var u = await SeededUser.CreateAsync(db);
        var source = await PostSourceAsync(db, u, "General", SeededUser.Utc(2026, 1, 15), 1000m);

        await Assert.ThrowsAsync<DomainRuleViolation>(() =>
            Service(db).CreateCorrectingAsync(u.UserId, source.Id, Correction(u, SeededUser.Utc(2026, 1, 10), 100m)));

        Assert.Equal(2, await db.GeneralJournals.CountAsync(g => g.UserId == u.UserId));
    }

    [Fact]
    public async Task Correct_ReversingSource_Throws()
    {
        await using var db = fixture.CreateDb();
        var u = await SeededUser.CreateAsync(db);

        int sourceId = await GeneralJournalWriter.NextJournalEntryIdAsync(db);
        db.GeneralJournals.AddRange(GeneralJournalWriter.BuildRows(
            sourceId, u.UserId, "RJ26010001", "Reversing", SeededUser.Utc(2026, 1, 1), DateTime.UtcNow, null,
            new[]
            {
                new GeneralJournalWriter.Line(u.CashId, "Pembalik", 100m, 0m),
                new GeneralJournalWriter.Line(u.EquityId, "Pembalik", 0m, 100m),
            }));
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<DomainRuleViolation>(() =>
            Service(db).CreateCorrectingAsync(u.UserId, sourceId, Correction(u, SeededUser.Utc(2026, 1, 10), 10m)));
    }

    [Fact]
    public async Task Correct_UnbalancedLines_ThrowsAndWritesNothing()
    {
        await using var db = fixture.CreateDb();
        var u = await SeededUser.CreateAsync(db);
        var source = await PostSourceAsync(db, u, "General", SeededUser.Utc(2026, 1, 5), 1000m);

        var request = Correction(u, SeededUser.Utc(2026, 1, 10), 200m);
        request.Lines[1].Credit = 150m;

        await Assert.ThrowsAsync<DomainRuleViolation>(() => Service(db).CreateCorrectingAsync(u.UserId, source.Id, request));

        Assert.Equal(2, await db.GeneralJournals.CountAsync(g => g.UserId == u.UserId));
    }

    [Fact]
    public async Task Correct_BlankReason_Throws()
    {
        await using var db = fixture.CreateDb();
        var u = await SeededUser.CreateAsync(db);
        var source = await PostSourceAsync(db, u, "General", SeededUser.Utc(2026, 1, 5), 1000m);

        await Assert.ThrowsAsync<DomainRuleViolation>(() =>
            Service(db).CreateCorrectingAsync(u.UserId, source.Id, Correction(u, SeededUser.Utc(2026, 1, 10), 100m, reason: "   ")));
    }

    [Fact]
    public async Task Correct_UnknownSource_ThrowsKeyNotFound()
    {
        await using var db = fixture.CreateDb();
        var u = await SeededUser.CreateAsync(db);

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            Service(db).CreateCorrectingAsync(u.UserId, int.MaxValue, Correction(u, SeededUser.Utc(2026, 1, 10), 100m)));
    }

    [Fact]
    public async Task Correct_SourceOfAnotherUser_ThrowsKeyNotFound()
    {
        await using var db = fixture.CreateDb();
        var owner = await SeededUser.CreateAsync(db);
        var other = await SeededUser.CreateAsync(db);
        var source = await PostSourceAsync(db, owner, "General", SeededUser.Utc(2026, 1, 5), 1000m);

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            Service(db).CreateCorrectingAsync(other.UserId, source.Id, Correction(other, SeededUser.Utc(2026, 1, 10), 100m)));
    }
}
