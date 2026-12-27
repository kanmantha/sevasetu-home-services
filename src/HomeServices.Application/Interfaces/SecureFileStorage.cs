namespace HomeServices.Application.Interfaces;

public interface ISecureFileStorage
{
    Task<StoredFile> SaveAsync(string category, string fileName, string contentType, Stream stream, CancellationToken ct = default);
    Task<Stream> OpenAsync(string storagePath, CancellationToken ct = default);
    bool IsAllowedContentType(string contentType, string fileName);
}

public record StoredFile(string StoragePath, long SizeBytes);
