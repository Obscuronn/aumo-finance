## Fase 1 — Susun Lapisan

Tujuan: pemisahan jelas, masih dalam satu proyek.

```
backend/AumoBackend/
├── AuDomain/            aturan dan objek akuntansi (tanpa EF Core, tanpa ASP.NET)
├── AuApplication/       kasus penggunaan, antarmuka layanan, DTO
├── AuInfrastructure/    EF Core (AppDbContext, Migrations), penyimpanan avatar, email, pasar data
├── AuApi/               Controllers, Middlewares, Program, konfigurasi
└── Program.cs
```

- [x] Pindahkan folder satu per satu (Domain dulu, lalu Infrastructure, lalu Application, terakhir Api). Satu pemindahan per commit.
  - Domain: sudah ada, bebas EF Core/ASP.NET (selesai).
  - Infrastructure: `Data/` dan `Migrations/` dipindah ke `Infrastructure/` beserta namespace (selesai; sisa: penyimpanan avatar, email, pasar data).
  - Application dan Api: belum.
- [x] `Models/` dipecah: entitas persistensi ke `Infrastructure`, objek aturan ke `Domain`, model respons ke `Application`.
- [x] `ViewModels/` dan `DTOs/` ditinjau: satu bentuk saja untuk respons.
- [ ] Jaga aturan dependensi dengan tes arsitektur (mis. NetArchTest) atau pemeriksaan namespace di CI.
- [ ] Putuskan proyek terpisah (`.Domain`, `.Application`) hanya jika aturan dependensi sering dilanggar. Bila belum terjadi, tetap satu proyek.

Selesai bila: `Domain` tidak memiliki `using` ke EF Core atau ASP.NET; tes arsitektur hijau.

## Fase 2 — Batas Modul Administrator dan Core Akuntansi

Tujuan: dua modul dengan batas jelas dalam satu solution.

| Modul                | Isi                                                              |
| -------------------- | ---------------------------------------------------------------- |
| Administrator        | Auth, Identity, Settings, Notifications, Avatars/Storage, Health |
| Core Akuntansi       | ChartOfAccounts, JournalEntry, Periods, Reports, Tools (import)  |
| Pembaca lintas modul | Home, Dashboard (hanya membaca, lewat antarmuka Core)            |

- [ ] Susun folder per modul di setiap lapisan (mis. `Application/Administrator/`, `Application/Accounting/`).
- [ ] Core Akuntansi hanya mengenal pengguna lewat `ICurrentUser` (satu `Guid`), tidak memanggil `AuthService` atau `SettingsService`.
- [ ] Administrator tidak membaca tabel akuntansi.
- [ ] Putuskan nasib `NeondbContext`: gabungkan 3 tabel neraca saldo ke `AppDbContext`, atau tetapkan alasan tertulis mengapa harus terpisah.
- [ ] Larang referensi silang lewat tes arsitektur.

Selesai bila: tabel dependensi antar-modul hanya satu arah (Core → antarmuka identitas pengguna). |
