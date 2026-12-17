using AumoBackend.AuApplication.Interfaces;
using AumoBackend.AuInfrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AumoBackend.AuInfrastructure.Persistence;

/// <summary>
/// Menginvalidasi snapshot kertas kerja (tabel Worksheet) di database agar laporan berikutnya
/// dihitung ulang saat perubahan data tidak meninggalkan jejak waktu.
/// </summary>
public sealed class WorksheetSnapshotInvalidator(AppDbContext db) : IWorksheetSnapshotInvalidator
{
    /// <summary>Membuang seluruh snapshot milik user. Gagal membuang tidak boleh menggagalkan operasi pemanggil.</summary>
    public async Task InvalidateAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        try
        {
            await db.Worksheet
                .Where(x => x.UserId == userId)
                .ExecuteDeleteAsync(cancellationToken);
        }
        catch (Exception)
        {
            // Tabel Worksheet belum dibuat atau koneksi gagal: laporan akan menghitung ulang sendiri
            // saat snapshot tidak ditemukan, jadi aman untuk diabaikan di sini.
        }
    }
}
