namespace AumoBackend.AuInfrastructure.Services;

using AumoBackend.AuInfrastructure.Data;
using Microsoft.EntityFrameworkCore;

/// <summary>
/// Kunci per pengguna untuk semua operasi yang mengubah jurnal atau status periode (posting, ubah, hapus,
/// tutup periode, buat periode, jurnal pembalik, hitung ulang buku besar). Operasi milik pengguna yang sama
/// berjalan bergantian, sehingga:
/// 1. jurnal tidak dapat masuk ke periode yang sedang ditutup oleh permintaan lain,
/// 2. dua permintaan tidak dapat membuat periode atau buku besar ganda,
/// 3. nomor transaksi dan <c>JournalEntryId</c> dialokasikan dan disimpan dalam satu transaksi.
/// Pengguna berbeda tidak saling menunggu. Kunci dilepas otomatis saat transaksi selesai.
/// </summary>
public static class UserPeriodLock
{
    /// <summary>
    /// Mengambil kunci untuk <paramref name="userId"/>. Wajib dipanggil di dalam transaksi
    /// (kunci tingkat transaksi dilepas saat commit atau rollback). Aman dipanggil berulang pada transaksi yang sama.
    /// </summary>
    public static async Task AcquireAsync(AppDbContext db, Guid userId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(db);

        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("UserPeriodLock must be acquired inside a database transaction.");
        }

        string key = $"aumo_user_period:{userId:N}";
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", ct);
    }

    /// <summary>
    /// Menjalankan <paramref name="work"/> dengan kunci pengguna. Bila sudah ada transaksi (dibuka pemanggil),
    /// kunci diambil di transaksi itu dan transaksi dibiarkan dikelola pemanggil. Bila belum, dibuka satu transaksi
    /// (dibungkus execution strategy karena retry-on-failure aktif) dan di-commit setelah <paramref name="work"/> selesai.
    /// </summary>
    public static async Task<T> RunAsync<T>(AppDbContext db, Guid userId, Func<Task<T>> work, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(work);

        if (db.Database.CurrentTransaction is not null)
        {
            await AcquireAsync(db, userId, ct);
            return await work();
        }

        var strategy = db.Database.CreateExecutionStrategy();
        int attempt = 0;

        return await strategy.ExecuteAsync(async () =>
        {
            // Percobaan ulang setelah gagal sementara: buang entitas setengah tersimpan dari percobaan sebelumnya.
            if (attempt++ > 0)
            {
                db.ChangeTracker.Clear();
            }

            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await AcquireAsync(db, userId, ct);
            var result = await work();
            await tx.CommitAsync(ct);
            return result;
        });
    }
}
