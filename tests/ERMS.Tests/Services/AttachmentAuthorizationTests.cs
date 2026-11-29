using System.Linq.Expressions;
using ERMS.Application.Abstractions.Authentication;
using ERMS.Application.Abstractions.Persistence;
using ERMS.Application.Abstractions.Storage;
using ERMS.Application.Common.Exceptions;
using ERMS.Application.DTOs.Requests;
using ERMS.Application.Services;
using ERMS.Domain.Entities;
using ERMS.Domain.Enums;
using Moq;

namespace ERMS.Tests.Services;

/// <summary>
/// Decision table testleri — AttachmentService yetkilendirmesi (FR-40, FR-26, FR-22).
/// DT-01..09: DownloadAsync (talep var mı × giriş × sahibi mi × yöneticisi mi × ek var mı).
/// DT-31..38: UploadAsync'in yalnızca yetki kısmı (talep var mı × giriş × sahibi mi × durum).
/// Dosya doğrulama (boyut / uzantı / imza) Ömer'in AttachmentValidationTests.cs dosyasında;
/// burada upload testleri hep geçerli bir PDF ile çağrılır.
/// </summary>
public class AttachmentAuthorizationTests
{
    private const int RequestId = 1;
    private const int OtherRequestId = 2;
    private const int OwnerId = 10;
    private const int ManagerId = 20;
    private const int StrangerId = 30;
    private const int AttachmentId = 100;

    private readonly Mock<IRepository<Request>> _requestRepo = new();
    private readonly Mock<IRepository<RequestAttachment>> _attachmentRepo = new();
    private readonly Mock<IRepository<User>> _userRepo = new();
    private readonly Mock<ICurrentUserService> _currentUser = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<IFileStorageService> _storage = new();
    private readonly List<RequestAttachment> _attachments = [];

    public AttachmentAuthorizationTests()
    {
        // Ek araması gerçek predicate ile yapılır: servis hem attachmentId hem requestId ile
        // filtreliyor, DT-08 bunu ancak predicate gerçekten çalıştırılırsa test edebilir.
        _attachmentRepo
            .Setup(r => r.FirstOrDefaultAsync(It.IsAny<Expression<Func<RequestAttachment, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Expression<Func<RequestAttachment, bool>> predicate, CancellationToken _) =>
                _attachments.AsQueryable().FirstOrDefault(predicate));

        _userRepo
            .Setup(r => r.GetByIdAsync(OwnerId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new User { Id = OwnerId, FirstName = "Ahmet", LastName = "Yılmaz", Email = "a@b.com", PasswordHash = "h", ManagerId = ManagerId });

        _storage
            .Setup(s => s.OpenReadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new MemoryStream(new byte[] { 1, 2, 3 }));
        _storage
            .Setup(s => s.SaveAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("requests/1/receipt.pdf");

        _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
    }

    private AttachmentService CreateSut() => new(
        _requestRepo.Object,
        _attachmentRepo.Object,
        _userRepo.Object,
        _currentUser.Object,
        _unitOfWork.Object,
        _storage.Object);

    private void GivenRequest(RequestStatus status = RequestStatus.Pending, int id = RequestId)
    {
        var request = new Request { Id = id, RequesterId = OwnerId, Status = status, Title = "x", Description = "y" };
        _requestRepo.Setup(r => r.GetByIdAsync(id, It.IsAny<CancellationToken>())).ReturnsAsync(request);
    }

    private void GivenCaller(int? userId) => _currentUser.SetupGet(c => c.UserId).Returns(userId);

    private void GivenAttachment(int requestId = RequestId, int id = AttachmentId) =>
        _attachments.Add(new RequestAttachment
        {
            Id = id,
            RequestId = requestId,
            FileName = "receipt.pdf",
            FilePath = $"requests/{requestId}/receipt.pdf",
            ContentType = "application/pdf",
            FileSize = 3
        });

    private static FileUploadDto ValidPdf()
    {
        byte[] bytes = [0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34]; // "%PDF-1.4"
        return new FileUploadDto
        {
            FileName = "receipt.pdf",
            ContentType = "application/pdf",
            Length = bytes.Length,
            Content = new MemoryStream(bytes)
        };
    }

    // ---------------------------------------------------------------- DownloadAsync

    [Fact]
    [Trait("ID", "DT-01")]
    public async Task DownloadAsync_RequestNotFound_ThrowsNotFound()
    {
        // Arrange: talep yok; diğer koşullar don't-care.
        GivenCaller(OwnerId);
        var sut = CreateSut();

        // Act + Assert
        await Assert.ThrowsAsync<NotFoundAppException>(() => sut.DownloadAsync(999, AttachmentId));
    }

    [Fact]
    [Trait("ID", "DT-02")]
    public async Task DownloadAsync_Unauthenticated_ThrowsUnauthorized()
    {
        GivenRequest();
        GivenCaller(null);
        var sut = CreateSut();

        await Assert.ThrowsAsync<UnauthorizedAppException>(() => sut.DownloadAsync(RequestId, AttachmentId));
    }

    [Fact]
    [Trait("ID", "DT-03")]
    public async Task DownloadAsync_OwnerExistingAttachment_ReturnsFile()
    {
        GivenRequest();
        GivenCaller(OwnerId);
        GivenAttachment();
        var sut = CreateSut();

        var result = await sut.DownloadAsync(RequestId, AttachmentId);

        Assert.Equal("receipt.pdf", result.FileName);
        Assert.Equal("application/pdf", result.ContentType);
        Assert.NotNull(result.Content);
    }

    [Fact]
    [Trait("ID", "DT-04")]
    public async Task DownloadAsync_OwnerMissingAttachment_ThrowsNotFound()
    {
        GivenRequest();
        GivenCaller(OwnerId);
        var sut = CreateSut();

        await Assert.ThrowsAsync<NotFoundAppException>(() => sut.DownloadAsync(RequestId, 999));
    }

    [Fact]
    [Trait("ID", "DT-05")]
    public async Task DownloadAsync_ManagerOfRequester_ReturnsFile()
    {
        GivenRequest();
        GivenCaller(ManagerId);
        GivenAttachment();
        var sut = CreateSut();

        var result = await sut.DownloadAsync(RequestId, AttachmentId);

        Assert.Equal("receipt.pdf", result.FileName);
    }

    [Fact]
    [Trait("ID", "DT-06")]
    public async Task DownloadAsync_ManagerMissingAttachment_ThrowsNotFound()
    {
        GivenRequest();
        GivenCaller(ManagerId);
        var sut = CreateSut();

        await Assert.ThrowsAsync<NotFoundAppException>(() => sut.DownloadAsync(RequestId, 999));
    }

    [Fact]
    [Trait("ID", "DT-07")]
    public async Task DownloadAsync_NeitherOwnerNorManager_ThrowsForbidden()
    {
        // Ek gerçekten var ama yetki kontrolü ek aramasından ÖNCE yapıldığı için
        // yetkisiz kişi ekin varlığını öğrenemez (Ek sütunu don't-care).
        GivenRequest();
        GivenCaller(StrangerId);
        GivenAttachment();
        var sut = CreateSut();

        await Assert.ThrowsAsync<ForbiddenAppException>(() => sut.DownloadAsync(RequestId, AttachmentId));

        _attachmentRepo.Verify(r => r.FirstOrDefaultAsync(It.IsAny<Expression<Func<RequestAttachment, bool>>>(), It.IsAny<CancellationToken>()), Times.Never);
        _storage.Verify(s => s.OpenReadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    [Trait("ID", "DT-08")]
    public async Task DownloadAsync_AttachmentOfAnotherRequest_ThrowsNotFound()
    {
        // Kullanıcı talep 1'in sahibi; ek 100 var ama talep 2'ye ait.
        GivenRequest();
        GivenCaller(OwnerId);
        GivenAttachment(requestId: OtherRequestId);
        var sut = CreateSut();

        await Assert.ThrowsAsync<NotFoundAppException>(() => sut.DownloadAsync(RequestId, AttachmentId));
        _storage.Verify(s => s.OpenReadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    [Trait("ID", "DT-09")]
    public async Task DownloadAsync_RequesterUserMissing_ThrowsForbidden()
    {
        // Talep sahibinin kullanıcı kaydı yok -> "yöneticisi mi" = hayır sayılır.
        GivenRequest();
        GivenCaller(ManagerId);
        GivenAttachment();
        _userRepo.Setup(r => r.GetByIdAsync(OwnerId, It.IsAny<CancellationToken>())).ReturnsAsync((User?)null);
        var sut = CreateSut();

        await Assert.ThrowsAsync<ForbiddenAppException>(() => sut.DownloadAsync(RequestId, AttachmentId));
    }

    // ---------------------------------------------------------------- UploadAsync (yetki)

    [Fact]
    [Trait("ID", "DT-31")]
    public async Task UploadAsync_RequestNotFound_ThrowsNotFound()
    {
        GivenCaller(OwnerId);
        var sut = CreateSut();

        await Assert.ThrowsAsync<NotFoundAppException>(() => sut.UploadAsync(999, ValidPdf()));
    }

    [Fact]
    [Trait("ID", "DT-32")]
    public async Task UploadAsync_Unauthenticated_ThrowsUnauthorized()
    {
        GivenRequest(RequestStatus.Draft);
        GivenCaller(null);
        var sut = CreateSut();

        await Assert.ThrowsAsync<UnauthorizedAppException>(() => sut.UploadAsync(RequestId, ValidPdf()));
    }

    [Fact]
    [Trait("ID", "DT-33")]
    public async Task UploadAsync_NotOwner_ThrowsForbidden()
    {
        // İndirmeden farkı: yönetici eki indirebilir ama ekleyemez.
        GivenRequest(RequestStatus.Pending);
        GivenCaller(ManagerId);
        var sut = CreateSut();

        await Assert.ThrowsAsync<ForbiddenAppException>(() => sut.UploadAsync(RequestId, ValidPdf()));

        _storage.Verify(s => s.SaveAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<CancellationToken>()), Times.Never);
        _attachmentRepo.Verify(r => r.AddAsync(It.IsAny<RequestAttachment>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    [Trait("ID", "DT-34")]
    public Task UploadAsync_OwnerDraft_SavesAttachment() => AssertOwnerUploadSucceeds(RequestStatus.Draft);

    [Fact]
    [Trait("ID", "DT-35")]
    public Task UploadAsync_OwnerPending_SavesAttachment() => AssertOwnerUploadSucceeds(RequestStatus.Pending);

    [Fact]
    [Trait("ID", "DT-36")]
    public Task UploadAsync_OwnerApproved_ThrowsConflict() => AssertOwnerUploadConflicts(RequestStatus.Approved);

    [Fact]
    [Trait("ID", "DT-37")]
    public Task UploadAsync_OwnerRejected_ThrowsConflict() => AssertOwnerUploadConflicts(RequestStatus.Rejected);

    [Fact]
    [Trait("ID", "DT-38")]
    public Task UploadAsync_OwnerCancelled_ThrowsConflict() => AssertOwnerUploadConflicts(RequestStatus.Cancelled);

    private async Task AssertOwnerUploadSucceeds(RequestStatus status)
    {
        // Arrange
        GivenRequest(status);
        GivenCaller(OwnerId);
        var sut = CreateSut();

        // Act
        var result = await sut.UploadAsync(RequestId, ValidPdf());

        // Assert
        Assert.Equal("receipt.pdf", result.FileName);
        _attachmentRepo.Verify(r => r.AddAsync(It.Is<RequestAttachment>(a => a.RequestId == RequestId), It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    private async Task AssertOwnerUploadConflicts(RequestStatus status)
    {
        // Arrange
        GivenRequest(status);
        GivenCaller(OwnerId);
        var sut = CreateSut();

        // Act + Assert
        await Assert.ThrowsAsync<ConflictAppException>(() => sut.UploadAsync(RequestId, ValidPdf()));

        _storage.Verify(s => s.SaveAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<CancellationToken>()), Times.Never);
        _attachmentRepo.Verify(r => r.AddAsync(It.IsAny<RequestAttachment>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
