namespace AumoBackend.AuDomain.Domain;

/// <summary>Kelompok buku besar: akun permanen (posisi keuangan) atau akun sementara (laba rugi).</summary>
public enum LedgerBucket
{
    Permanent,
    Temporary,
}

/// <summary>
/// Satu baris jurnal sebagai masukan buku besar. Nilai murni; tidak bergantung pada entitas EF Core.
/// </summary>
public sealed record LedgerSourceLine(
    int LineId,
    int AccountId,
    int JournalEntryId,
    int LineOrder,
    DateTime EntryDate,
    string? TransactionNumber,
    string? LineDescription,
    decimal Debit,
    decimal Credit);

/// <summary>
/// Satu baris buku besar hasil perhitungan, atau satu baris staging yang dibaca dari database.
/// Kesamaan antar-record (nilai) dipakai untuk menentukan apakah staging sudah kedaluwarsa.
/// </summary>
public sealed record LedgerRow(
    LedgerBucket Bucket,
    int AccountId,
    int JournalEntryId,
    int LineId,
    DateTime EntryDate,
    string? TransactionNumber,
    string? LineDescription,
    decimal Debit,
    decimal Credit,
    decimal RunningBalance);

/// <summary>
/// Perhitungan buku besar sebagai fungsi murni: tanpa database, EF Core, ASP.NET, maupun DTO.
/// </summary>
/// <remarks>
/// 1. Baris dikelompokkan per akun; akun diurutkan menurut <c>AccountId</c>.
/// 2. Dalam satu akun, baris diurutkan menurut tanggal, nomor jurnal, urutan baris, lalu <c>LineId</c>.
/// 3. Saldo berjalan bertambah sesuai saldo normal akun: debit normal (debit - kredit), kredit normal (kredit - debit).
/// 4. Baris pada akun yang tidak diketahui jenisnya, atau yang akunnya tidak ada pada daftar jenis, tidak masuk buku besar.
/// 5. Staging kedaluwarsa bila hasil perhitungan berbeda dari isi staging pada satu nilai pun.
/// </remarks>
public static class GeneralLedgerBuilder
{
    /// <summary>
    /// Membangun baris buku besar dari baris jurnal. <paramref name="accountTypes"/> memetakan <c>AccountId</c>
    /// ke jenis akun (nama kanonik atau nama lama; huruf besar/kecil tidak dibedakan).
    /// </summary>
    public static IReadOnlyList<LedgerRow> BuildLedger(
        IEnumerable<LedgerSourceLine> lines,
        IReadOnlyDictionary<int, string?> accountTypes)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(accountTypes);

        var rows = new List<LedgerRow>();

        foreach (var group in lines
            .Where(l => accountTypes.ContainsKey(l.AccountId))
            .GroupBy(l => l.AccountId)
            .OrderBy(g => g.Key))
        {
            var type = AccountType.Normalize(accountTypes[group.Key]);

            LedgerBucket bucket;
            if (AccountType.IsPermanent(type))
            {
                bucket = LedgerBucket.Permanent;
            }
            else if (AccountType.IsTemporary(type))
            {
                bucket = LedgerBucket.Temporary;
            }
            else
            {
                continue;
            }

            var isDebitNormal = AccountType.IsDebitNormal(type);
            decimal running = 0;

            foreach (var line in group
                .OrderBy(l => l.EntryDate)
                .ThenBy(l => l.JournalEntryId)
                .ThenBy(l => l.LineOrder)
                .ThenBy(l => l.LineId))
            {
                running += isDebitNormal ? line.Debit - line.Credit : line.Credit - line.Debit;

                rows.Add(new LedgerRow(
                    bucket,
                    line.AccountId,
                    line.JournalEntryId,
                    line.LineId,
                    line.EntryDate,
                    line.TransactionNumber,
                    line.LineDescription,
                    line.Debit,
                    line.Credit,
                    running));
            }
        }

        return rows;
    }

    /// <summary>
    /// Saldo awal sebuah akun, diturunkan dari baris pertamanya: saldo berjalan baris itu dikurangi pengaruh baris itu sendiri.
    /// </summary>
    public static decimal BeginningBalance(bool isDebitNormal, decimal firstDebit, decimal firstCredit, decimal firstRunningBalance)
    {
        var effect = isDebitNormal ? firstDebit - firstCredit : firstCredit - firstDebit;
        return firstRunningBalance - effect;
    }

    /// <summary>
    /// True bila isi staging berbeda dari hasil perhitungan: jumlah baris, akun, tanggal, keterangan, nominal,
    /// kelompok, atau saldo berjalan. Urutan baris tidak berpengaruh.
    /// </summary>
    public static bool IsStale(IEnumerable<LedgerRow> expected, IEnumerable<LedgerRow> stored)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(stored);

        var left = expected.OrderBy(r => r.LineId).ThenBy(r => r.Bucket).ToList();
        var right = stored.OrderBy(r => r.LineId).ThenBy(r => r.Bucket).ToList();

        return !left.SequenceEqual(right);
    }
}
