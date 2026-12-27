using HomeServices.Application.Interfaces;
using Microsoft.Extensions.Configuration;

namespace HomeServices.Infrastructure.Services;

/// <summary>
/// Stores sensitive files outside wwwroot (private disk path or future Supabase private bucket).
/// Validates content type, extension, and size. Never generates publicly reachable URLs.
/// </summary>
public class LocalSecureFileStorage : ISecureFileStorage
{
    private readonly string _root;
    private const long MaxBytes = 5 * 1024 * 1024; // 5 MB
    private static readonly Dictionary<string, string> Allowed = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png"
    };

    public LocalSecureFileStorage(IConfiguration config)
    {
        var configured = config["Storage:PrivateRoot"];
        _root = string.IsNullOrWhiteSpace(configured)
            ? Path.Combine(AppContext.BaseDirectory, "App_Data", "private-uploads")
            : Path.GetFullPath(configured);
        Directory.CreateDirectory(_root);
    }

    public bool IsAllowedContentType(string contentType, string fileName)
    {
        var ext = Path.GetExtension(fileName);
        return Allowed.TryGetValue(ext, out var expected) &&
               (string.Equals(contentType, expected, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(contentType, "application/octet-stream", StringComparison.OrdinalIgnoreCase));
    }

    public async Task<StoredFile> SaveAsync(string category, string fileName, string contentType, Stream stream, CancellationToken ct = default)
    {
        if (!IsAllowedContentType(contentType, fileName))
            throw new InvalidOperationException("Only PDF, JPG, JPEG and PNG files up to 5 MB are allowed.");

        var safeCategory = new string(category.Where(char.IsLetterOrDigit).ToArray());
        if (string.IsNullOrWhiteSpace(safeCategory)) safeCategory = "misc";
        var dir = Path.Combine(_root, safeCategory);
        Directory.CreateDirectory(dir);

        var relative = Path.Combine(safeCategory, $"{Guid.NewGuid():N}{Path.GetExtension(fileName).ToLowerInvariant()}");
        var full = Path.GetFullPath(Path.Combine(_root, relative));
        if (!full.StartsWith(_root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Invalid file path.");

        long total = 0;
        await using var output = new FileStream(full, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true);
        var buffer = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(buffer, ct)) > 0)
        {
            total += read;
            if (total > MaxBytes) throw new InvalidOperationException("File is too large (max 5 MB).");
            await output.WriteAsync(buffer.AsMemory(0, read), ct);
        }
        return new StoredFile(relative.Replace('\\', '/'), total);
    }

    public Task<Stream> OpenAsync(string storagePath, CancellationToken ct = default)
    {
        var full = Path.GetFullPath(Path.Combine(_root, storagePath));
        if (!full.StartsWith(_root, StringComparison.OrdinalIgnoreCase) || !File.Exists(full))
            throw new FileNotFoundException("File not found.");
        Stream stream = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, true);
        return Task.FromResult(stream);
    }
}
