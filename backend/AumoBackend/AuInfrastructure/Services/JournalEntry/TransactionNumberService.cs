namespace AumoBackend.AuInfrastructure.Services.JournalEntry;

using System.Data;
using AumoBackend.AuInfrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

public class TransactionNumberService(AppDbContext db) : ITransactionNumberService
{
    public async Task<string> GenerateAsync(Guid userId, string journalType, DateTime entryDate)
    {
        string prefix = GetPrefix(journalType);
        string counterKey = $"{prefix}{entryDate:yyMM}";
        var connection = db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync();
        }

        using var command = connection.CreateCommand();

        // Ikut transaksi yang sedang berjalan: nomor ikut dibatalkan bila posting gagal (tidak ada nomor yang terbuang).
        command.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
        command.CommandText = @"
                INSERT INTO ""TransactionCounters"" (""UserId"", ""CounterKey"", ""LastSequence"")
                VALUES (@userId, @counterKey, 1)
                ON CONFLICT (""UserId"", ""CounterKey"")
                DO UPDATE SET ""LastSequence"" = ""TransactionCounters"".""LastSequence"" + 1
                RETURNING ""LastSequence"";";
        var userIdParam = command.CreateParameter();
        userIdParam.ParameterName = "userId";
        userIdParam.Value = userId;
        command.Parameters.Add(userIdParam);
        var counterKeyParam = command.CreateParameter();
        counterKeyParam.ParameterName = "counterKey";
        counterKeyParam.Value = counterKey;
        command.Parameters.Add(counterKeyParam);
        var rawResult = await command.ExecuteScalarAsync() ?? throw new InvalidOperationException($"Transaction counter upsert for {counterKey} returned no result.");
        int nextSeq = Convert.ToInt32(rawResult, System.Globalization.CultureInfo.InvariantCulture);
        if (nextSeq > 9999)
        {
            throw new InvalidOperationException($"Transaction number sequence for {counterKey} has reached its 9999 capacity.");
        }

        return $"{counterKey}{nextSeq:D4}";
    }

    public async Task<string> PeekNextAsync(Guid userId, string journalType, DateTime entryDate)
    {
        string prefix = GetPrefix(journalType);
        string counterKey = $"{prefix}{entryDate:yyMM}";
        var current = await db.TransactionCounters.Where(c => c.UserId == userId && c.CounterKey == counterKey).Select(c => (int?)c.LastSequence).FirstOrDefaultAsync();
        var previewSeq = (current ?? 0) + 1;
        return $"{counterKey}{previewSeq:D4}";
    }

    private static string GetPrefix(string journalType) => journalType switch
    {
        "Adjusting" => "AJ",
        "Reversing" => "RJ",
        "Correcting" => "CE",
        _ => "GJ",
    };
}
