using ERMS.Application.DTOs.Requests;

namespace ERMS.Tests.TestInfrastructure;

/// <summary>Creates upload DTOs for attachment tests.</summary>
public static class TestFiles
{
    public const long KB = 1024;
    public const long MB = 1024 * KB;

    /// <summary>AttachmentService's upload limit (5 MB).</summary>
    public const long MaxUploadSize = 5 * MB;

    /// <summary>
    /// File signatures ("magic numbers") per extension, copied from AttachmentService.
    /// The service rejects a file whose first bytes do not match its extension.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, byte[]> Signatures =
        new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase)
        {
            [".pdf"] = [0x25, 0x50, 0x44, 0x46],
            [".jpg"] = [0xFF, 0xD8, 0xFF],
            [".jpeg"] = [0xFF, 0xD8, 0xFF],
            [".png"] = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A],
            [".doc"] = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1],
            [".xls"] = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1],
            [".docx"] = [0x50, 0x4B, 0x03, 0x04],
            [".xlsx"] = [0x50, 0x4B, 0x03, 0x04]
        };

    /// <summary>
    /// An upload of <paramref name="length"/> bytes whose content starts with the correct
    /// signature for the file's extension (so a valid file passes the content check).
    /// AttachmentService's size checks use <see cref="FileUploadDto.Length"/>; the stream
    /// holds that many bytes, capped at 6 MB to keep tests fast (a length of 0 or less gives
    /// an empty stream).
    /// Pass <paramref name="validSignature"/> = false to get content that does NOT match
    /// the extension (all zero bytes).
    /// </summary>
    public static FileUploadDto Upload(
        string fileName = "receipt.pdf",
        long length = 10 * KB,
        string? contentType = null,
        bool validSignature = true)
    {
        var bytes = new byte[(int)Math.Clamp(length, 0, 6 * MB)];

        if (validSignature && Signatures.TryGetValue(Path.GetExtension(fileName), out var signature))
        {
            signature.AsSpan(0, Math.Min(signature.Length, bytes.Length)).CopyTo(bytes);
        }

        return WithContent(fileName, bytes, length, contentType);
    }

    /// <summary>
    /// An upload with exactly the given content, e.g. an executable header in a ".pdf".
    /// <paramref name="length"/> defaults to the content's length.
    /// </summary>
    public static FileUploadDto WithContent(
        string fileName,
        byte[] content,
        long? length = null,
        string? contentType = null) => new()
        {
            FileName = fileName,
            ContentType = contentType ?? ContentTypeFor(fileName),
            Length = length ?? content.Length,
            Content = new MemoryStream(content)
        };

    public static string ContentTypeFor(string fileName) =>
        Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".doc" => "application/msword",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".xls" => "application/vnd.ms-excel",
            ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            _ => "application/octet-stream"
        };
}
