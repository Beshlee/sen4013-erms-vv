using ERMS.Application.Common.Exceptions;
using ERMS.Application.DTOs.Requests;
using ERMS.Tests.TestInfrastructure;
using ERMS.Tests.TestInfrastructure.Builders;

namespace ERMS.Tests.Services;

/// <summary>
/// Regression testleri — CommentService.AddCommentAsync (FR-38, FR-39).
/// FR-38: yalnızca talep sahibi ve talep sahibinin yöneticisi yorum yazabilir.
/// FR-39: yorum, yazanın adı ve zamanıyla döner.
/// Ortak altyapı kullanılıyor: standart organizasyon (bkz. TestData), sahte repository'ler
/// ve gerçek CreateCommentDtoValidator. İçerik sınırları (boş / 2000 karakter) BVA
/// testlerinde; burada yalnızca validasyonun yetki kontrolünden ÖNCE çalıştığı doğrulanır.
/// </summary>
public class CommentServiceRegressionTests
{
    private const string Text = "Tarihleri netleştirebilir miyiz?";

    private static (ErmsTestContext Ctx, int RequestId) EmployeesPendingRequest()
    {
        var ctx = ErmsTestContext.WithStandardOrganization();
        var request = ctx.AddRequest(new RequestBuilder().By(TestData.EmployeeId).Pending());
        return (ctx, request.Id);
    }

    [Fact]
    [Trait("ID", "REG-28")]
    public async Task AddComment_ByRequestOwner_IsSavedAndReturnsAuthorAndTime()
    {
        var (ctx, requestId) = EmployeesPendingRequest();
        ctx.LoginAs(TestData.EmployeeId);
        var before = DateTime.UtcNow;

        var result = await ctx.CreateCommentService().AddCommentAsync(requestId, new CreateCommentDto(Text));

        var saved = Assert.Single(ctx.Comments.Added);
        Assert.Equal(requestId, saved.RequestId);
        Assert.Equal(TestData.EmployeeId, saved.AuthorId);
        Assert.Equal(Text, saved.Content);
        Assert.Equal(1, ctx.UnitOfWork.SaveChangesCalls);

        // FR-39: yanıt yazanın adını ve oluşturma zamanını taşır.
        Assert.Equal(saved.Id, result.Id);
        Assert.Equal(Text, result.Content);
        Assert.Equal("Ahmet Employee", result.AuthorName);
        Assert.InRange(result.CreatedAt, before, DateTime.UtcNow);
    }

    [Fact]
    [Trait("ID", "REG-29")]
    public async Task AddComment_ByRequestersManager_IsSaved()
    {
        var (ctx, requestId) = EmployeesPendingRequest();
        ctx.LoginAs(TestData.ManagerId);

        var result = await ctx.CreateCommentService().AddCommentAsync(requestId, new CreateCommentDto(Text));

        var saved = Assert.Single(ctx.Comments.Added);
        Assert.Equal(TestData.ManagerId, saved.AuthorId);
        Assert.Equal("Mehmet Manager", result.AuthorName);
    }

    [Theory]
    [Trait("ID", "REG-30")]
    [InlineData(TestData.ColleagueId)]     // aynı yöneticiye bağlı başka çalışan
    [InlineData(TestData.OtherManagerId)]  // başka departmanın yöneticisi
    [InlineData(TestData.AdminId)]         // admin de sahip/yönetici değilse yazamaz
    public async Task AddComment_ByUserWhoIsNeitherOwnerNorManager_ThrowsForbiddenAndSavesNothing(int callerId)
    {
        var (ctx, requestId) = EmployeesPendingRequest();
        ctx.LoginAs(callerId);

        await Assert.ThrowsAsync<ForbiddenAppException>(
            () => ctx.CreateCommentService().AddCommentAsync(requestId, new CreateCommentDto(Text)));

        Assert.Empty(ctx.Comments.Added);
        Assert.Equal(0, ctx.UnitOfWork.SaveChangesCalls);
    }

    [Fact]
    [Trait("ID", "REG-31")]
    public async Task AddComment_RequesterNoLongerExists_ThrowsForbiddenForNonOwner()
    {
        // Talep sahibinin kaydı yoksa "yöneticisi mi" sorusu cevaplanamaz — erişim reddedilmeli.
        var ctx = ErmsTestContext.WithStandardOrganization();
        var request = ctx.AddRequest(new RequestBuilder().By(TestData.UnknownUserId).Pending());
        ctx.LoginAs(TestData.ManagerId);

        await Assert.ThrowsAsync<ForbiddenAppException>(
            () => ctx.CreateCommentService().AddCommentAsync(request.Id, new CreateCommentDto(Text)));

        Assert.Empty(ctx.Comments.Added);
    }

    [Fact]
    [Trait("ID", "REG-32")]
    public async Task AddComment_UnknownRequest_ThrowsNotFound()
    {
        var ctx = ErmsTestContext.WithStandardOrganization().LoginAs(TestData.EmployeeId);

        await Assert.ThrowsAsync<NotFoundAppException>(
            () => ctx.CreateCommentService().AddCommentAsync(TestData.UnknownId, new CreateCommentDto(Text)));

        Assert.Empty(ctx.Comments.Added);
    }

    [Fact]
    [Trait("ID", "REG-33")]
    public async Task AddComment_NotLoggedIn_ThrowsUnauthorized()
    {
        var (ctx, requestId) = EmployeesPendingRequest();
        ctx.Logout();

        await Assert.ThrowsAsync<UnauthorizedAppException>(
            () => ctx.CreateCommentService().AddCommentAsync(requestId, new CreateCommentDto(Text)));

        Assert.Empty(ctx.Comments.Added);
    }

    [Fact]
    [Trait("ID", "REG-34")]
    public async Task AddComment_EmptyContent_ThrowsValidationBeforeAuthorizationCheck()
    {
        // Yetkisi olmayan biri boş yorum gönderse bile önce validasyon hatası alır:
        // içerik kontrolü, talep/kullanıcı kontrollerinden önce çalışır.
        var (ctx, requestId) = EmployeesPendingRequest();
        ctx.LoginAs(TestData.OtherManagerId);

        var ex = await Assert.ThrowsAsync<ValidationAppException>(
            () => ctx.CreateCommentService().AddCommentAsync(requestId, new CreateCommentDto("")));

        Assert.Contains("content", ex.Errors.Keys);
        Assert.Empty(ctx.Comments.Added);
    }

    [Fact]
    [Trait("ID", "REG-35")]
    public async Task AddComment_AuthorRecordMissing_ReturnsUnknownAuthorName()
    {
        // Sahibi kendi talebine yazıyor ama kullanıcı kaydı yok (ör. silinmiş) —
        // yorum yine kaydedilir, yazar adı "Bilinmiyor" döner.
        var ctx = ErmsTestContext.WithStandardOrganization();
        var request = ctx.AddRequest(new RequestBuilder().By(TestData.UnknownUserId).Pending());
        ctx.CurrentUser.UserId = TestData.UnknownUserId;

        var result = await ctx.CreateCommentService().AddCommentAsync(request.Id, new CreateCommentDto(Text));

        Assert.Single(ctx.Comments.Added);
        Assert.Equal("Bilinmiyor", result.AuthorName);
    }

    [Theory]
    [Trait("ID", "REG-36")]
    [InlineData(Domain.Enums.RequestStatus.Draft)]
    [InlineData(Domain.Enums.RequestStatus.Approved)]
    [InlineData(Domain.Enums.RequestStatus.Rejected)]
    [InlineData(Domain.Enums.RequestStatus.Cancelled)]
    public async Task AddComment_RequestStatusIsNotChecked_CommentAcceptedInAnyStatus(Domain.Enums.RequestStatus status)
    {
        // Karakterizasyon testi: servis talebin durumuna bakmıyor, sonuçlanmış veya iptal
        // edilmiş taleplere de yorum yazılabiliyor. Gereksinim dokümanı olmadığı için bunun
        // hata mı tasarım mı olduğu belirsiz — raporda "gözlem" olarak geçiyor. Davranış
        // değişirse bu test bunu haber verir.
        var ctx = ErmsTestContext.WithStandardOrganization();
        var request = ctx.AddRequest(new RequestBuilder().By(TestData.EmployeeId).WithStatus(status));
        ctx.LoginAs(TestData.EmployeeId);

        await ctx.CreateCommentService().AddCommentAsync(request.Id, new CreateCommentDto(Text));

        Assert.Single(ctx.Comments.Added);
    }
}
