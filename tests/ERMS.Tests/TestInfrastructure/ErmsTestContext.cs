using ERMS.Application.Services;
using ERMS.Application.Validators;
using ERMS.Domain.Entities;
using ERMS.Tests.TestInfrastructure.Builders;
using ERMS.Tests.TestInfrastructure.Fakes;

namespace ERMS.Tests.TestInfrastructure;

/// <summary>
/// One test's in-memory world: fake repositories, unit of work, logged-in user and file
/// storage, plus factory methods that build each service with these fakes and the real
/// FluentValidation validators. Create a new context in every test.
/// </summary>
/// <example><code>
/// var ctx = ErmsTestContext.WithStandardOrganization().LoginAs(TestData.EmployeeId);
/// var request = ctx.AddRequest(new RequestBuilder().Pending());
///
/// await ctx.CreateRequestService().CancelAsync(request.Id);
///
/// Assert.Equal(RequestStatus.Cancelled, request.Status);
/// Assert.Equal(1, ctx.UnitOfWork.SaveChangesCalls);
/// </code></example>
public sealed class ErmsTestContext
{
    public ErmsTestContext()
    {
        RequestQueries = new FakeRequestQueryRepository(this);
    }

    public FakeRepository<Department> Departments { get; } = new();
    public FakeRepository<User> Users { get; } = new();
    public FakeRepository<RequestType> RequestTypes { get; } = new();
    public FakeRepository<Request> Requests { get; } = new();
    public FakeRepository<RequestHistory> History { get; } = new();
    public FakeRepository<Approval> Approvals { get; } = new();
    public FakeRepository<RequestComment> Comments { get; } = new();
    public FakeRepository<RequestAttachment> Attachments { get; } = new();

    public FakeRequestQueryRepository RequestQueries { get; }
    public FakeUnitOfWork UnitOfWork { get; } = new();
    public FakeCurrentUser CurrentUser { get; } = new();
    public FakeFileStorage FileStorage { get; } = new();
    public FakePasswordHasher PasswordHasher { get; } = new();

    /// <summary>A context with the departments, users and request types described in <see cref="TestData"/>.</summary>
    public static ErmsTestContext WithStandardOrganization()
    {
        var context = new ErmsTestContext();
        TestData.SeedStandardOrganization(context);
        return context;
    }

    // ---- Standard organization shortcuts (throw if the standard organization was not seeded) ----
    public User Admin => Users.Get(TestData.AdminId);
    public User Employee => Users.Get(TestData.EmployeeId);
    public User Colleague => Users.Get(TestData.ColleagueId);
    public User Manager => Users.Get(TestData.ManagerId);
    public User OtherManager => Users.Get(TestData.OtherManagerId);
    public User OtherEmployee => Users.Get(TestData.OtherEmployeeId);

    // ---- Logged-in user ----
    public ErmsTestContext LoginAs(User user)
    {
        CurrentUser.UserId = user.Id;
        CurrentUser.Role = user.Role;
        return this;
    }

    /// <summary>Logs in as a seeded user (role taken from the user).</summary>
    public ErmsTestContext LoginAs(int userId) => LoginAs(Users.Get(userId));

    public ErmsTestContext Logout()
    {
        CurrentUser.UserId = null;
        CurrentUser.Role = null;
        return this;
    }

    // ---- Test data ----
    public Request AddRequest(RequestBuilder builder) => AddRequest(builder.Build());

    public Request AddRequest(Request request)
    {
        Requests.Seed(request);
        return request;
    }

    /// <summary>Stores an already uploaded attachment and puts <paramref name="content"/> into file storage.</summary>
    public RequestAttachment AddAttachment(AttachmentBuilder builder, byte[]? content = null)
    {
        var attachment = builder.Build();
        Attachments.Seed(attachment);
        FileStorage.Put(attachment.FilePath, content ?? new byte[attachment.FileSize]);
        return attachment;
    }

    // ---- Services under test (real validators, fake infrastructure) ----
    public RequestService CreateRequestService() => new(
        Requests,
        RequestTypes,
        History,
        RequestQueries,
        CurrentUser,
        UnitOfWork,
        new CreateRequestDtoValidator(),
        new UpdateRequestDtoValidator());

    public ApprovalService CreateApprovalService() => new(
        Requests,
        Approvals,
        History,
        Users,
        RequestQueries,
        CurrentUser,
        UnitOfWork,
        new ApproveRequestDtoValidator(),
        new RejectRequestDtoValidator());

    public AttachmentService CreateAttachmentService() => new(
        Requests,
        Attachments,
        Users,
        CurrentUser,
        UnitOfWork,
        FileStorage);

    public CommentService CreateCommentService() => new(
        Requests,
        Users,
        Comments,
        CurrentUser,
        UnitOfWork,
        new CreateCommentDtoValidator());

    public UserService CreateUserService() => new(
        Users,
        Departments,
        PasswordHasher,
        UnitOfWork,
        new CreateUserDtoValidator(),
        new UpdateUserDtoValidator());

    public DepartmentService CreateDepartmentService() => new(
        Departments,
        UnitOfWork,
        new CreateDepartmentDtoValidator(),
        new UpdateDepartmentDtoValidator());

    public RequestTypeService CreateRequestTypeService() => new(
        RequestTypes,
        UnitOfWork,
        new CreateRequestTypeDtoValidator(),
        new UpdateRequestTypeDtoValidator());
}
