using ERMS.Application.Common.Exceptions;
using ERMS.Application.DTOs.Requests;
using ERMS.Tests.TestInfrastructure;
using ERMS.Tests.TestInfrastructure.Builders;

namespace ERMS.Tests.Services;

/// <summary>
/// Boundary value analysis + equivalence partitioning — AttachmentService.UploadAsync dosya
/// doğrulaması (FR-40). BVA-01..BVA-16.
///
/// Servis dosyayı sırayla 4 kontrolden geçiriyor:
///   1) Length &lt;= 0            → "dosya seçilmelidir"
///   2) Length &gt; 5 MB          → "en fazla 5 MB"
///   3) uzantı listede yok      → "İzin verilen dosya türleri"
///   4) ilk byte'lar uzantının imzasıyla uyuşmuyor → "uyuşmuyor"
/// Testler hangi kontrolün devreye girdiğini hata mesajından ayırt eder; böylece örneğin
/// 1 byte'lık dosyanın boyut kontrolünü geçip imza kontrolünde reddedildiği görülür.
///
/// Yetki kuralları (kim yükleyebilir, hangi durumda) Nilsu'nun AttachmentAuthorizationTests.cs
/// dosyasında; burada hep talep sahibi (Employee #10) kendi Pending talebine yükler.
///
/// BVA-08 ve BVA-16 INC adayıdır: gereksinime göre reddedilmeleri gerekir. İlk koşuda (2026-12-01)
/// ikisi de başarısız oldu (exception fırlatılmadı); INC-07 ve INC-08 açıldı. main'i kırmamak için
/// Skip ile işaretlendiler; hata düzeltilince Skip kaldırılır.
/// </summary>
public class AttachmentValidationTests
{
    // Servisin hata mesajlarından ayırt edici parçalar (hangi kontrolün çalıştığını gösterir).
    private const string EmptyFileMessage = "seçilmelidir";
    private const string MaxSizeMessage = "en fazla 5 MB";
    private const string ExtensionMessage = "İzin verilen dosya türleri";
    private const string SignatureMessage = "uyuşmuyor";

    private readonly ErmsTestContext _ctx;
    private readonly int _requestId;

    public AttachmentValidationTests()
    {
        // xUnit her test için yeni bir sınıf örneği oluşturur, yani her testin kendi context'i var.
        _ctx = ErmsTestContext.WithStandardOrganization().LoginAs(TestData.EmployeeId);
        _requestId = _ctx.AddRequest(new RequestBuilder().By(TestData.EmployeeId).Pending()).Id;
    }

    // ---------------------------------------------------------------- Dosya boyutu (BVA)

    [Fact]
    [Trait("ID", "BVA-01")]
    public async Task UploadAsync_LengthZero_ThrowsValidation()
    {
        // Arrange: alt sınırın hemen altı (0 byte = dosya seçilmemiş)
        var file = TestFiles.Upload("receipt.pdf", length: 0);

        // Act + Assert
        await AssertRejectedAsync(file, EmptyFileMessage);
    }

    [Fact]
    [Trait("ID", "BVA-02")]
    public async Task UploadAsync_NegativeLength_ThrowsValidation()
    {
        // Arrange: geçersiz bölüm (negatif boyut)
        var file = TestFiles.Upload("receipt.pdf", length: -1);

        // Act + Assert
        await AssertRejectedAsync(file, EmptyFileMessage);
    }

    [Fact]
    [Trait("ID", "BVA-03")]
    public async Task UploadAsync_LengthOneByte_PassesSizeCheckButThrowsValidationForContent()
    {
        // Arrange: en küçük pozitif boyut; içerik yalnızca '%' (PDF imzasının ilk byte'ı)
        var file = TestFiles.Upload("receipt.pdf", length: 1);

        // Act + Assert: boyut kontrolü geçilir, 4 byte'lık %PDF imzası eksik olduğu için içerik reddedilir
        await AssertRejectedAsync(file, SignatureMessage);
    }

    [Fact]
    [Trait("ID", "BVA-04")]
    public async Task UploadAsync_LengthEqualsPdfSignature_Accepted()
    {
        // Arrange: en küçük geçerli PDF (tam 4 byte: "%PDF")
        var file = TestFiles.Upload("receipt.pdf", length: 4);

        // Act + Assert
        await AssertAcceptedAsync(file);
    }

    [Fact]
    [Trait("ID", "BVA-05")]
    public async Task UploadAsync_LengthOneByteBelowMax_Accepted()
    {
        // Arrange: üst sınırın hemen altı (5 MB - 1 byte)
        var file = TestFiles.Upload("receipt.pdf", TestFiles.MaxUploadSize - 1);

        // Act + Assert
        await AssertAcceptedAsync(file);
    }

    [Fact]
    [Trait("ID", "BVA-06")]
    public async Task UploadAsync_LengthExactlyMax_Accepted()
    {
        // Arrange: tam üst sınır (5 MB = 5 242 880 byte)
        var file = TestFiles.Upload("receipt.pdf", TestFiles.MaxUploadSize);

        // Act + Assert
        await AssertAcceptedAsync(file);
    }

    [Fact]
    [Trait("ID", "BVA-07")]
    public async Task UploadAsync_LengthOneByteAboveMax_ThrowsValidation()
    {
        // Arrange: üst sınırın hemen üstü (5 MB + 1 byte)
        var file = TestFiles.Upload("receipt.pdf", TestFiles.MaxUploadSize + 1);

        // Act + Assert
        await AssertRejectedAsync(file, MaxSizeMessage);
    }

    [Fact(Skip = "Open defect INC-07: AttachmentService checks the declared FileUploadDto.Length, not the actual stream size")]
    [Trait("ID", "BVA-08")]
    public async Task UploadAsync_DeclaredLengthSmallerThanActualContent_ThrowsValidation()
    {
        // Arrange: Length alanı 10 KB diyor ama akışta 6 MB'lık geçerli bir PDF var
        var content = new byte[(int)(6 * TestFiles.MB)];
        TestFiles.Signatures[".pdf"].CopyTo(content, 0);
        var file = TestFiles.WithContent("receipt.pdf", content, length: 10 * TestFiles.KB);

        // Act + Assert: 5 MB sınırı bildirilen değere değil gerçek içeriğe uygulanmalı (INC adayı)
        await AssertRejectedAsync(file, MaxSizeMessage);
    }

    // ---------------------------------------------------------------- Uzantı (EP)

    [Theory]
    [Trait("ID", "BVA-09")]
    [InlineData(".pdf")]
    [InlineData(".jpg")]
    [InlineData(".jpeg")]
    [InlineData(".png")]
    [InlineData(".doc")]
    [InlineData(".docx")]
    [InlineData(".xls")]
    [InlineData(".xlsx")]
    public async Task UploadAsync_AllowedExtensionWithMatchingContent_Accepted(string extension)
    {
        // Arrange: geçerli bölüm — izin verilen her uzantı, doğru imzayla
        var file = TestFiles.Upload($"document{extension}");

        // Act + Assert
        await AssertAcceptedAsync(file);
    }

    [Theory]
    [Trait("ID", "BVA-10")]
    [InlineData("RECEIPT.PDF")]
    [InlineData("Photo.JpG")]
    [InlineData("Scan.PNG")]
    public async Task UploadAsync_UpperOrMixedCaseExtension_Accepted(string fileName)
    {
        // Arrange: uzantı karşılaştırması büyük/küçük harfe duyarsız olmalı
        var file = TestFiles.Upload(fileName);

        // Act + Assert
        await AssertAcceptedAsync(file);
    }

    [Theory]
    [Trait("ID", "BVA-11")]
    [InlineData("setup.exe")]
    [InlineData("notes.txt")]
    [InlineData("animation.gif")]
    [InlineData("archive.zip")]
    [InlineData("page.html")]
    [InlineData("logo.svg")]
    public async Task UploadAsync_DisallowedExtension_ThrowsValidation(string fileName)
    {
        // Arrange: geçersiz bölüm — listede olmayan uzantılar
        var file = TestFiles.Upload(fileName);

        // Act + Assert
        await AssertRejectedAsync(file, ExtensionMessage);
    }

    [Theory]
    [Trait("ID", "BVA-12")]
    [InlineData("receipt")]
    [InlineData("receipt.")]
    public async Task UploadAsync_NoExtension_ThrowsValidation(string fileName)
    {
        // Arrange: geçersiz bölüm — uzantısız ad ve nokta ile biten ad
        var file = TestFiles.WithContent(fileName, [0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34]);

        // Act + Assert
        await AssertRejectedAsync(file, ExtensionMessage);
    }

    [Fact]
    [Trait("ID", "BVA-13")]
    public async Task UploadAsync_DoubleExtensionEndingInExe_ThrowsValidation()
    {
        // Arrange: "invoice.pdf.exe" — gerçek uzantı son noktadan sonraki kısımdır (.exe)
        var file = TestFiles.WithContent("invoice.pdf.exe", [0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00]);

        // Act + Assert
        await AssertRejectedAsync(file, ExtensionMessage);
    }

    [Fact]
    [Trait("ID", "BVA-14")]
    public async Task UploadAsync_DoubleExtensionEndingInPdf_Accepted()
    {
        // Arrange: "scan.exe.pdf" — son uzantı .pdf ve içerik gerçekten PDF
        var file = TestFiles.Upload("scan.exe.pdf");

        // Act + Assert
        await AssertAcceptedAsync(file);
    }

    // ---------------------------------------------------------------- İçerik / tür (EP)

    [Theory]
    [Trait("ID", "BVA-15")]
    [InlineData("receipt.pdf", new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 })] // boş içerik
    [InlineData("receipt.pdf", new byte[] { 0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00 })] // Windows .exe (MZ)
    [InlineData("photo.png", new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46 })]  // JPEG içerik
    [InlineData("photo.jpg", new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34 })]  // PDF içerik
    [InlineData("report.docx", new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1 })] // eski .doc (OLE) içerik
    public async Task UploadAsync_ContentDoesNotMatchExtension_ThrowsValidation(string fileName, byte[] content)
    {
        // Arrange: geçersiz bölüm — uzantı izinli ama ilk byte'lar o türün imzası değil
        var file = TestFiles.WithContent(fileName, content);

        // Act + Assert
        await AssertRejectedAsync(file, SignatureMessage);
    }

    [Fact(Skip = "Open defect INC-08: AttachmentService stores the client-supplied ContentType without validating it against the extension")]
    [Trait("ID", "BVA-16")]
    public async Task UploadAsync_ContentTypeDoesNotMatchExtension_ThrowsValidation()
    {
        // Arrange: geçerli bir PDF ama istemci ContentType'ı "text/html" gönderiyor;
        // servis bu değeri saklıyor ve indirmede aynen geri veriyor
        var file = TestFiles.Upload("receipt.pdf", contentType: "text/html");

        // Act + Assert: tür doğrulaması (FR-40) ContentType'ı da kapsamalı (INC adayı)
        await AssertRejectedAsync(file);
    }

    // ---------------------------------------------------------------- Yardımcılar

    private Task<AttachmentResponseDto> UploadAsync(FileUploadDto file) =>
        _ctx.CreateAttachmentService().UploadAsync(_requestId, file);

    /// <summary>ValidationAppException ("file" alanında) beklenir ve hiçbir şey kaydedilmemelidir.</summary>
    private async Task AssertRejectedAsync(FileUploadDto file, string? expectedMessagePart = null)
    {
        var ex = await Assert.ThrowsAsync<ValidationAppException>(() => UploadAsync(file));

        Assert.True(ex.Errors.ContainsKey("file"), "Hata 'file' alanında olmalı.");
        if (expectedMessagePart is not null)
        {
            var message = Assert.Single(ex.Errors["file"]);
            Assert.Contains(expectedMessagePart, message);
        }

        Assert.Empty(_ctx.Attachments.Added);
        Assert.Empty(_ctx.FileStorage.Files);
        Assert.Equal(0, _ctx.UnitOfWork.SaveChangesCalls);
    }

    /// <summary>Dosya kabul edilir: bir ek kaydı, bir depolanan dosya ve bir SaveChanges.</summary>
    private async Task AssertAcceptedAsync(FileUploadDto file)
    {
        var result = await UploadAsync(file);

        var saved = Assert.Single(_ctx.Attachments.Added);
        Assert.Equal(_requestId, saved.RequestId);
        Assert.Equal(file.FileName, saved.FileName);
        Assert.Equal(file.Length, saved.FileSize);
        Assert.Equal(file.Length, result.FileSize);
        Assert.Single(_ctx.FileStorage.Files);
        Assert.Equal(1, _ctx.UnitOfWork.SaveChangesCalls);
    }
}
