using ERMS.Domain.Entities;

namespace ERMS.Tests.TestInfrastructure.Builders;

/// <summary>
/// Builds a stored <see cref="RequestAttachment"/> (an already uploaded file), e.g. for
/// download tests. Remember to also put the bytes into
/// <see cref="Fakes.FakeFileStorage"/> under the same <c>FilePath</c>, or use
/// <see cref="ErmsTestContext.AddAttachment"/>, which does both.
/// </summary>
public sealed class AttachmentBuilder
{
    private int _id;
    private int _requestId;
    private string _fileName = "receipt.pdf";
    private string? _filePath;
    private long _fileSize = 10 * TestFiles.KB;

    public AttachmentBuilder WithId(int id)
    {
        _id = id;
        return this;
    }

    public AttachmentBuilder ForRequest(int requestId)
    {
        _requestId = requestId;
        return this;
    }

    public AttachmentBuilder Named(string fileName)
    {
        _fileName = fileName;
        return this;
    }

    public AttachmentBuilder StoredAt(string storageKey)
    {
        _filePath = storageKey;
        return this;
    }

    public AttachmentBuilder WithSize(long bytes)
    {
        _fileSize = bytes;
        return this;
    }

    public RequestAttachment Build() => new()
    {
        Id = _id,
        RequestId = _requestId,
        FileName = _fileName,
        FilePath = _filePath ?? $"req-{_requestId}/{_fileName}",
        ContentType = TestFiles.ContentTypeFor(_fileName),
        FileSize = _fileSize,
        UploadedAt = TestData.FixedNow
    };
}
