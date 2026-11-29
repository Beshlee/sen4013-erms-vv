using ERMS.Application.Abstractions.Storage;

namespace ERMS.Tests.TestInfrastructure.Fakes;

/// <summary>In-memory <see cref="IFileStorageService"/>: keeps uploaded bytes in a dictionary.</summary>
public sealed class FakeFileStorage : IFileStorageService
{
    private int _counter;

    /// <summary>Stored files by storage key.</summary>
    public Dictionary<string, byte[]> Files { get; } = [];

    /// <summary>Puts a file into storage as test data, e.g. for download tests.</summary>
    public FakeFileStorage Put(string storageKey, byte[] content)
    {
        Files[storageKey] = content;
        return this;
    }

    public async Task<string> SaveAsync(
        int requestId,
        string fileName,
        Stream content,
        CancellationToken cancellationToken = default)
    {
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);

        var key = $"req-{requestId}/{++_counter}-{fileName}";
        Files[key] = buffer.ToArray();
        return key;
    }

    public Task<Stream> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default) =>
        Files.TryGetValue(storageKey, out var bytes)
            ? Task.FromResult<Stream>(new MemoryStream(bytes, writable: false))
            : throw new FileNotFoundException($"No file stored under '{storageKey}'.", storageKey);
}
