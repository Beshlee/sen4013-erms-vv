using ERMS.Application.Validators;
using ERMS.Domain.Entities;
using ERMS.Domain.Enums;
using ERMS.Tests.TestInfrastructure.Builders;
using ERMS.Tests.TestInfrastructure.Fakes;

namespace ERMS.Tests.TestInfrastructure;

/// <summary>
/// Checks that the shared test infrastructure itself works (fakes, builders, sample DTOs,
/// service wiring). These are NOT V&amp;V test cases of ERMS and do not go into the
/// test tracking sheet; they carry Category=Infrastructure instead of a test ID.
/// </summary>
[Trait("Category", "Infrastructure")]
public class TestInfrastructureSelfTests
{
    // ---- FakeRepository ----

    [Fact]
    public async Task FakeRepository_SeedWithoutId_AssignsNextIdAndFindsByExpression()
    {
        var repo = new FakeRepository<RequestType>();
        repo.Seed(new RequestTypeBuilder().WithId(5).Named("A").Build());
        repo.Seed(new RequestTypeBuilder().Named("B").Build());

        var found = await repo.FirstOrDefaultAsync(t => t.Name == "B");

        Assert.NotNull(found);
        Assert.Equal(6, found.Id);
        Assert.Empty(repo.Added);
    }

    [Fact]
    public async Task FakeRepository_AddAsync_StoresEntityAndRecordsIt()
    {
        var repo = new FakeRepository<Department>();
        var department = new DepartmentBuilder().Build();

        await repo.AddAsync(department);

        Assert.Same(department, await repo.GetByIdAsync(department.Id));
        Assert.Single(repo.Added);
    }

    [Fact]
    public void FakeRepository_SeedTwoEntitiesWithSameId_Throws()
    {
        var repo = new FakeRepository<User>();
        repo.Seed(new UserBuilder().WithId(1).Build());

        Assert.Throws<InvalidOperationException>(() => repo.Seed(new UserBuilder().WithId(1).Build()));
    }

    [Fact]
    public void FakeRepository_GetUnknownId_ThrowsWithClearMessage()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => new FakeRepository<User>().Get(42));

        Assert.Contains("42", ex.Message);
    }

    // ---- Standard organization ----

    [Fact]
    public void StandardOrganization_HasExpectedReportingLines()
    {
        var ctx = ErmsTestContext.WithStandardOrganization();

        Assert.Equal(TestData.ManagerId, ctx.Employee.ManagerId);
        Assert.Equal(TestData.ManagerId, ctx.Colleague.ManagerId);
        Assert.Equal(TestData.OtherManagerId, ctx.OtherEmployee.ManagerId);
        Assert.Equal(UserRole.Manager, ctx.Manager.Role);
        Assert.Equal(UserRole.Admin, ctx.Admin.Role);
        Assert.False(ctx.Users.Get(TestData.InactiveEmployeeId).IsActive);
        Assert.Equal(TestData.LeaveTypeName, ctx.RequestTypes.Get(TestData.LeaveTypeId).Name);
        Assert.Equal(TestData.ExpenseTypeName, ctx.RequestTypes.Get(TestData.ExpenseTypeId).Name);
    }

    [Fact]
    public void LoginAs_SetsUserIdAndRoleFromSeededUser()
    {
        var ctx = ErmsTestContext.WithStandardOrganization().LoginAs(TestData.ManagerId);

        Assert.Equal(TestData.ManagerId, ctx.CurrentUser.UserId);
        Assert.Equal(UserRole.Manager, ctx.CurrentUser.Role);
        Assert.False(ctx.Logout().CurrentUser.IsAuthenticated);
    }

    // ---- Sample DTOs are valid for the real validators ----

    [Fact]
    public void SampleDtos_PassTheRealValidators()
    {
        Assert.True(new CreateRequestDtoValidator().Validate(Dtos.CreateLeave()).IsValid);
        Assert.True(new CreateRequestDtoValidator().Validate(Dtos.CreateExpense()).IsValid);
        Assert.True(new UpdateRequestDtoValidator().Validate(Dtos.UpdateLeave()).IsValid);
        Assert.True(new UpdateRequestDtoValidator().Validate(Dtos.UpdateExpense()).IsValid);
        Assert.True(new ApproveRequestDtoValidator().Validate(Dtos.Approve()).IsValid);
        Assert.True(new RejectRequestDtoValidator().Validate(Dtos.Reject()).IsValid);
        Assert.True(new CreateCommentDtoValidator().Validate(Dtos.Comment()).IsValid);
        Assert.True(new CreateUserDtoValidator().Validate(Dtos.CreateUser()).IsValid);
        Assert.True(new CreateDepartmentDtoValidator().Validate(Dtos.CreateDepartment()).IsValid);
        Assert.True(new UpdateDepartmentDtoValidator().Validate(Dtos.UpdateDepartment()).IsValid);
        Assert.True(new CreateRequestTypeDtoValidator().Validate(Dtos.CreateRequestType()).IsValid);
        Assert.True(new UpdateRequestTypeDtoValidator().Validate(Dtos.UpdateRequestType()).IsValid);
    }

    [Fact]
    public void TestFiles_Upload_HasRequestedLengthContentTypeAndSignature()
    {
        var file = TestFiles.Upload("scan.PNG", TestFiles.MaxUploadSize);

        Assert.Equal(TestFiles.MaxUploadSize, file.Length);
        Assert.Equal(TestFiles.MaxUploadSize, file.Content.Length);
        Assert.Equal("image/png", file.ContentType);
        Assert.Equal(0x89, file.Content.ReadByte());
    }

    [Theory]
    [InlineData("a.pdf")]
    [InlineData("a.jpg")]
    [InlineData("a.jpeg")]
    [InlineData("a.png")]
    [InlineData("a.doc")]
    [InlineData("a.docx")]
    [InlineData("a.xls")]
    [InlineData("a.xlsx")]
    public async Task TestFiles_UploadForEveryAllowedExtension_IsAcceptedByAttachmentService(string fileName)
    {
        var ctx = ErmsTestContext.WithStandardOrganization().LoginAs(TestData.EmployeeId);
        var request = ctx.AddRequest(new RequestBuilder().Draft());

        await ctx.CreateAttachmentService().UploadAsync(request.Id, TestFiles.Upload(fileName));

        Assert.Single(ctx.Attachments.Added);
    }

    // ---- Services built by the context work end to end with the fakes ----

    [Fact]
    public async Task RequestService_FromContext_CancelsOwnPendingRequest()
    {
        var ctx = ErmsTestContext.WithStandardOrganization().LoginAs(TestData.EmployeeId);
        var request = ctx.AddRequest(new RequestBuilder().Pending());

        await ctx.CreateRequestService().CancelAsync(request.Id);

        Assert.Equal(RequestStatus.Cancelled, request.Status);
        Assert.Single(ctx.History.Added);
        Assert.Equal(1, ctx.UnitOfWork.SaveChangesCalls);
    }

    [Fact]
    public async Task RequestService_FromContext_CreatesDraftForLoggedInUser()
    {
        var ctx = ErmsTestContext.WithStandardOrganization().LoginAs(TestData.EmployeeId);

        await ctx.CreateRequestService().CreateAsync(Dtos.CreateLeave(saveAsDraft: true));

        var created = Assert.Single(ctx.Requests.Items);
        Assert.Equal(TestData.EmployeeId, created.RequesterId);
        Assert.Equal(RequestStatus.Draft, created.Status);
    }

    [Fact]
    public async Task ApprovalService_FromContext_ManagerApprovesSubordinatesPendingRequest()
    {
        var ctx = ErmsTestContext.WithStandardOrganization().LoginAs(TestData.ManagerId);
        var request = ctx.AddRequest(new RequestBuilder().By(TestData.EmployeeId).Pending());

        await ctx.CreateApprovalService().ApproveAsync(request.Id, Dtos.Approve());

        Assert.Equal(RequestStatus.Approved, request.Status);
        Assert.Single(ctx.Approvals.Added);
    }

    [Fact]
    public async Task ApprovalService_FromContext_PendingListContainsOnlyOwnSubordinates()
    {
        var ctx = ErmsTestContext.WithStandardOrganization().LoginAs(TestData.ManagerId);
        ctx.AddRequest(new RequestBuilder().By(TestData.EmployeeId).Pending());
        ctx.AddRequest(new RequestBuilder().By(TestData.ColleagueId).Pending());
        ctx.AddRequest(new RequestBuilder().By(TestData.EmployeeId).Draft());
        ctx.AddRequest(new RequestBuilder().By(TestData.OtherEmployeeId).Pending());

        var pending = await ctx.CreateApprovalService().GetPendingApprovalsAsync();

        Assert.Equal(2, pending.Count);
    }

    [Fact]
    public async Task AttachmentService_FromContext_UploadStoresMetadataAndBytes()
    {
        var ctx = ErmsTestContext.WithStandardOrganization().LoginAs(TestData.EmployeeId);
        var request = ctx.AddRequest(new RequestBuilder().AsExpense().Draft());

        await ctx.CreateAttachmentService().UploadAsync(request.Id, TestFiles.Upload("receipt.pdf", 2 * TestFiles.KB));

        var attachment = Assert.Single(ctx.Attachments.Added);
        Assert.Equal(2 * TestFiles.KB, attachment.FileSize);
        Assert.Equal(2 * TestFiles.KB, ctx.FileStorage.Files[attachment.FilePath].Length);
    }

    [Fact]
    public async Task AttachmentService_FromContext_ManagerDownloadsSeededAttachment()
    {
        var ctx = ErmsTestContext.WithStandardOrganization().LoginAs(TestData.ManagerId);
        var request = ctx.AddRequest(new RequestBuilder().AsExpense().Pending());
        var attachment = ctx.AddAttachment(new AttachmentBuilder().ForRequest(request.Id), [1, 2, 3]);

        var result = await ctx.CreateAttachmentService().DownloadAsync(request.Id, attachment.Id);

        Assert.Equal(3, result.Content.Length);
        Assert.Equal("receipt.pdf", result.FileName);
    }

    [Fact]
    public async Task UserService_FromContext_CreatesUserWithHashedPassword()
    {
        var ctx = ErmsTestContext.WithStandardOrganization().LoginAs(TestData.AdminId);

        await ctx.CreateUserService().CreateAsync(Dtos.CreateUser());

        var created = Assert.Single(ctx.Users.Added);
        Assert.Equal(FakePasswordHasher.HashOf(TestData.DefaultPassword), created.PasswordHash);
    }
}
