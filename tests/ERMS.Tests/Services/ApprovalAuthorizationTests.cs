using ERMS.Application.Abstractions.Authentication;
using ERMS.Application.Abstractions.Persistence;
using ERMS.Application.Common.Exceptions;
using ERMS.Application.DTOs.Approvals;
using ERMS.Application.Services;
using ERMS.Application.Validators;
using ERMS.Domain.Entities;
using ERMS.Domain.Enums;
using Moq;

namespace ERMS.Tests.Services;

/// <summary>
/// Decision table testleri — ApprovalService yetkilendirmesi (FR-32, FR-36).
/// Koşullar: işlem (Approve/Reject) × talep var mı × giriş × kendi talebi mi × yöneticisi mi.
/// REG-01/02 bu kuralları yalnızca Approve için test ediyordu; burada eksik hücreler var.
/// Durum boyutu (Pending dışı × Approve/Reject) Hasan'ın ST-23/ST-24 testlerinde kapsanıyor.
/// </summary>
public class ApprovalAuthorizationTests
{
    private const int RequestId = 1;
    private const int EmployeeId = 10;
    private const int ManagerId = 20;
    private const int OtherManagerId = 99;

    private readonly Mock<IRepository<Request>> _requestRepo = new();
    private readonly Mock<IRepository<User>> _userRepo = new();
    private readonly Mock<IRepository<Approval>> _approvalRepo = new();
    private readonly Mock<IRepository<RequestHistory>> _historyRepo = new();
    private readonly Mock<ICurrentUserService> _currentUser = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    public ApprovalAuthorizationTests()
    {
        _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
    }

    private ApprovalService CreateSut() => new(
        _requestRepo.Object,
        _approvalRepo.Object,
        _historyRepo.Object,
        _userRepo.Object,
        Mock.Of<IRequestQueryRepository>(),
        _currentUser.Object,
        _unitOfWork.Object,
        new ApproveRequestDtoValidator(),
        new RejectRequestDtoValidator());

    private void GivenPendingRequest(int requesterId = EmployeeId) =>
        _requestRepo
            .Setup(r => r.GetByIdAsync(RequestId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Request { Id = RequestId, RequesterId = requesterId, Status = RequestStatus.Pending, Title = "x", Description = "y" });

    private void GivenRequester(int? managerId) =>
        _userRepo
            .Setup(r => r.GetByIdAsync(EmployeeId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new User { Id = EmployeeId, FirstName = "Ahmet", LastName = "Yılmaz", Email = "a@b.com", PasswordHash = "h", ManagerId = managerId });

    private void GivenCaller(int? userId) => _currentUser.SetupGet(c => c.UserId).Returns(userId);

    private void AssertNothingRecorded()
    {
        _approvalRepo.Verify(r => r.AddAsync(It.IsAny<Approval>(), It.IsAny<CancellationToken>()), Times.Never);
        _historyRepo.Verify(r => r.AddAsync(It.IsAny<RequestHistory>(), It.IsAny<CancellationToken>()), Times.Never);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    [Trait("ID", "DT-10")]
    public async Task ApproveAsync_RequestNotFound_ThrowsNotFound()
    {
        // Arrange: talep yok; ortak DecideAsync başlangıcı Approve üzerinden.
        GivenCaller(ManagerId);
        var sut = CreateSut();

        // Act + Assert
        await Assert.ThrowsAsync<NotFoundAppException>(() => sut.ApproveAsync(999, new ApproveRequestDto(null)));
        AssertNothingRecorded();
    }

    [Fact]
    [Trait("ID", "DT-11")]
    public async Task RejectAsync_Unauthenticated_ThrowsUnauthorized()
    {
        // Ortak başlangıç bu kez Reject üzerinden; gerekçe geçerli ki validator'a takılmasın.
        GivenPendingRequest();
        GivenCaller(null);
        var sut = CreateSut();

        await Assert.ThrowsAsync<UnauthorizedAppException>(() => sut.RejectAsync(RequestId, new RejectRequestDto("Eksik belge")));
        AssertNothingRecorded();
    }

    [Fact]
    [Trait("ID", "DT-12")]
    public async Task RejectAsync_OwnRequest_ThrowsForbidden()
    {
        // FR-36: yönetici kendi talebini reddedemez.
        GivenPendingRequest(requesterId: ManagerId);
        GivenCaller(ManagerId);
        var sut = CreateSut();

        await Assert.ThrowsAsync<ForbiddenAppException>(() => sut.RejectAsync(RequestId, new RejectRequestDto("Eksik belge")));
        AssertNothingRecorded();
    }

    [Fact]
    [Trait("ID", "DT-13")]
    public async Task RejectAsync_NotManagerOfRequester_ThrowsForbidden()
    {
        // FR-32: talep sahibinin yöneticisi başka biri.
        GivenPendingRequest();
        GivenRequester(managerId: OtherManagerId);
        GivenCaller(ManagerId);
        var sut = CreateSut();

        await Assert.ThrowsAsync<ForbiddenAppException>(() => sut.RejectAsync(RequestId, new RejectRequestDto("Eksik belge")));
        AssertNothingRecorded();
    }

    [Fact]
    [Trait("ID", "DT-14")]
    public async Task ApproveAsync_RequesterUserMissing_ThrowsForbidden()
    {
        // Talep sahibinin kullanıcı kaydı bulunamıyor (requester null dalı).
        GivenPendingRequest();
        _userRepo.Setup(r => r.GetByIdAsync(EmployeeId, It.IsAny<CancellationToken>())).ReturnsAsync((User?)null);
        GivenCaller(ManagerId);
        var sut = CreateSut();

        await Assert.ThrowsAsync<ForbiddenAppException>(() => sut.ApproveAsync(RequestId, new ApproveRequestDto(null)));
        AssertNothingRecorded();
    }
}
