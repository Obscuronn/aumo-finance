namespace AumoBackend.AuDomain.Helpers;

public static class AllowedOrigins
{
    private static readonly string[] DefaultOrigins =
    {
        "http://localhost:3000",
        "http://localhost:5173",
        "app://aumo-finance",
    };

    public static readonly string[] All = LoadOrigins();

    private static string[] LoadOrigins()
    {
        var rawEnv =
            Environment.GetEnvironmentVariable("CORS_ALLOWED_ORIGINS")
            ?? Environment.GetEnvironmentVariable("ALLOWED_ORIGINS");

        if (string.IsNullOrWhiteSpace(rawEnv))
        {
            return DefaultOrigins;
        }

        var fromEnv = rawEnv
            .Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(o => o.Trim().TrimEnd('/'))
            .Where(o => !string.IsNullOrWhiteSpace(o));

        return DefaultOrigins
            .Concat(fromEnv)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public static bool IsAllowed(Uri? uri)
    {
        if (uri is null)
        {
            return false;
        }

        // Izinkan aplikasi desktop Electron yang memuat file lokal (file://...)
        if (uri.Scheme.Equals("file", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var authorityPart = string.IsNullOrEmpty(uri.Authority) ? uri.Host : uri.Authority;
        var origin = $"{uri.Scheme}://{authorityPart}".TrimEnd('/');

        return All.Contains(origin, StringComparer.OrdinalIgnoreCase);
    }

    // Overload string untuk dipakai langsung di SetIsOriginAllowed(AllowedOrigins.IsAllowed)
    public static bool IsAllowed(string? origin)
    {
        if (string.IsNullOrWhiteSpace(origin))
        {
            return false;
        }

        // Electron loadFile() sering mengirim header "Origin: null"
        if (origin.Equals("null", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var normalized = origin.Trim().TrimEnd('/');

        // Cek langsung dulu (membantu jika custom scheme seperti app://aumo-finance punya perilaku Uri unik)
        if (All.Contains(normalized, StringComparer.OrdinalIgnoreCase))
        {
            return true;
        }

        if (Uri.TryCreate(normalized, UriKind.Absolute, out var uri))
        {
            return IsAllowed(uri);
        }

        return false;
    }
}
