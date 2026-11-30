using System.Globalization;
using ERMS.Application.DTOs.Admin;
using ERMS.Application.DTOs.Approvals;
using ERMS.Application.DTOs.Requests;
using ERMS.Application.Validators;
using ERMS.Domain.Enums;
using ERMS.Tests.TestInfrastructure;
using FluentValidation.Results;

namespace ERMS.Tests.Services;

/// <summary>
/// Boundary value analysis + equivalence partitioning — FluentValidation validator'ları
/// (FR-07, FR-09..11, FR-14, FR-17, FR-19, FR-20, FR-34, FR-38, FR-43). BVA-17..BVA-41.
///
/// Her test geçerli bir örnek DTO'dan (TestInfrastructure/Dtos) başlar ve yalnızca tek bir
/// alanı sınır değerlerine çeker. Böylece sonuç sadece o alana bağlıdır:
///   - beklenen geçerliyse   → hiç hata yok (result.IsValid == true)
///   - beklenen geçersizse   → hata tam olarak o alanda (PropertyName) raporlanır.
/// Validator'lar servis kurmadan doğrudan çağrılır; servisler de aynı validator'ları kullanır.
/// </summary>
public class ValidatorBoundaryTests
{
    // ================================================================ CreateRequestDtoValidator

    public static TheoryData<string?, bool> TitleCases => new()
    {
        { null, false },
        { "", false },
        { "   ", false },
        { Text(1), true },
        { Text(199), true },
        { Text(200), true },
        { Text(201), false }
    };

    [Theory]
    [Trait("ID", "BVA-17")]
    [MemberData(nameof(TitleCases))]
    public void CreateRequestValidator_TitleBoundaries_RequiredAndMax200(string? title, bool expectedValid)
    {
        // Arrange
        var dto = Dtos.CreateLeave() with { Title = title! };

        // Act
        var result = new CreateRequestDtoValidator().Validate(dto);

        // Assert
        AssertField(result, nameof(CreateRequestDto.Title), expectedValid);
    }

    public static TheoryData<string?, bool> DescriptionCases => new()
    {
        { null, false },
        { "", false },
        { "   ", false },
        { Text(1), true },
        { Text(5000), true }
    };

    [Theory]
    [Trait("ID", "BVA-18")]
    [MemberData(nameof(DescriptionCases))]
    public void CreateRequestValidator_DescriptionBoundaries_RequiredNoMax(string? description, bool expectedValid)
    {
        var dto = Dtos.CreateLeave() with { Description = description! };

        var result = new CreateRequestDtoValidator().Validate(dto);

        AssertField(result, nameof(CreateRequestDto.Description), expectedValid);
    }

    [Theory]
    [Trait("ID", "BVA-19")]
    [InlineData(-1, false)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void CreateRequestValidator_RequestTypeIdBoundaries_MustBePositive(int requestTypeId, bool expectedValid)
    {
        var dto = Dtos.CreateLeave() with { RequestTypeId = requestTypeId };

        var result = new CreateRequestDtoValidator().Validate(dto);

        AssertField(result, nameof(CreateRequestDto.RequestTypeId), expectedValid);
    }

    [Theory]
    [Trait("ID", "BVA-20")]
    [InlineData(null, true)]
    [InlineData("-0.01", false)]
    [InlineData("0", false)]
    [InlineData("0.01", true)]
    [InlineData("1000000", true)]
    public void CreateRequestValidator_AmountBoundaries_PositiveOrNull(string? amount, bool expectedValid)
    {
        var dto = Dtos.CreateExpense() with { Amount = ParseAmount(amount) };

        var result = new CreateRequestDtoValidator().Validate(dto);

        AssertField(result, nameof(CreateRequestDto.Amount), expectedValid);
    }

    [Theory]
    [Trait("ID", "BVA-21")]
    [InlineData(-86400, false)] // bitiş = başlangıç - 1 gün
    [InlineData(-1, false)]     // bitiş = başlangıç - 1 saniye
    [InlineData(0, true)]       // bitiş = başlangıç (aynı gün)
    [InlineData(1, true)]       // bitiş = başlangıç + 1 saniye
    [InlineData(86400, true)]   // bitiş = başlangıç + 1 gün
    public void CreateRequestValidator_EndDateRelativeToStartDate_NotBeforeStart(int offsetSeconds, bool expectedValid)
    {
        var start = TestData.LeaveStart;
        var dto = Dtos.CreateLeave() with { StartDate = start, EndDate = start.AddSeconds(offsetSeconds) };

        var result = new CreateRequestDtoValidator().Validate(dto);

        AssertField(result, nameof(CreateRequestDto.EndDate), expectedValid);
    }

    [Theory]
    [Trait("ID", "BVA-22")]
    [InlineData(-1, false)]
    [InlineData(0, true)]  // Low
    [InlineData(2, true)]  // High
    [InlineData(3, false)]
    public void CreateRequestValidator_PriorityBoundaries_MustBeDefinedEnum(int priority, bool expectedValid)
    {
        var dto = Dtos.CreateLeave() with { Priority = (RequestPriority)priority };

        var result = new CreateRequestDtoValidator().Validate(dto);

        AssertField(result, nameof(CreateRequestDto.Priority), expectedValid);
    }

    // ================================================================ UpdateRequestDtoValidator

    [Theory]
    [Trait("ID", "BVA-23")]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(200, true)]
    [InlineData(201, false)]
    public void UpdateRequestValidator_TitleBoundaries_RequiredAndMax200(int length, bool expectedValid)
    {
        var dto = Dtos.UpdateLeave() with { Title = Text(length) };

        var result = new UpdateRequestDtoValidator().Validate(dto);

        AssertField(result, nameof(UpdateRequestDto.Title), expectedValid);
    }

    [Theory]
    [Trait("ID", "BVA-24")]
    [InlineData(null, true)]
    [InlineData("0", false)]
    [InlineData("0.01", true)]
    public void UpdateRequestValidator_AmountBoundaries_PositiveOrNull(string? amount, bool expectedValid)
    {
        var dto = Dtos.UpdateExpense() with { Amount = ParseAmount(amount) };

        var result = new UpdateRequestDtoValidator().Validate(dto);

        AssertField(result, nameof(UpdateRequestDto.Amount), expectedValid);
    }

    // ================================================================ CreateUserDtoValidator

    [Theory]
    [Trait("ID", "BVA-25")]
    [InlineData(0, false)]
    [InlineData(7, false)]
    [InlineData(8, true)]
    [InlineData(9, true)]
    public void CreateUserValidator_PasswordLengthBoundaries_Min8(int length, bool expectedValid)
    {
        var dto = Dtos.CreateUser() with { Password = Text(length) };

        var result = new CreateUserDtoValidator().Validate(dto);

        AssertField(result, nameof(CreateUserDto.Password), expectedValid);
    }

    [Theory]
    [Trait("ID", "BVA-26")]
    [InlineData(255, true)]
    [InlineData(256, true)]
    [InlineData(257, false)]
    public void CreateUserValidator_EmailLengthBoundaries_Max256(int totalLength, bool expectedValid)
    {
        // "@erms.test" = 10 karakter; geri kalanı yerel kısım
        var email = Text(totalLength - 10) + "@erms.test";
        var dto = Dtos.CreateUser(email: email);

        var result = new CreateUserDtoValidator().Validate(dto);

        Assert.Equal(totalLength, email.Length);
        AssertField(result, nameof(CreateUserDto.Email), expectedValid);
    }

    [Theory]
    [Trait("ID", "BVA-27")]
    [InlineData("", false)]
    [InlineData("ayse.erms.test", false)]   // @ yok
    [InlineData("@erms.test", false)]       // @ başta
    [InlineData("ayse@", false)]            // @ sonda
    [InlineData("ayse@x@erms.test", false)] // birden fazla @
    [InlineData("a@b", true)]               // en kısa kabul edilen biçim
    [InlineData("ayse.yilmaz@erms.test", true)]
    public void CreateUserValidator_EmailFormatPartitions(string email, bool expectedValid)
    {
        var dto = Dtos.CreateUser(email: email);

        var result = new CreateUserDtoValidator().Validate(dto);

        AssertField(result, nameof(CreateUserDto.Email), expectedValid);
    }

    [Theory]
    [Trait("ID", "BVA-28")]
    [InlineData(nameof(CreateUserDto.FirstName), 0, false)]
    [InlineData(nameof(CreateUserDto.FirstName), 1, true)]
    [InlineData(nameof(CreateUserDto.FirstName), 100, true)]
    [InlineData(nameof(CreateUserDto.FirstName), 101, false)]
    [InlineData(nameof(CreateUserDto.LastName), 0, false)]
    [InlineData(nameof(CreateUserDto.LastName), 1, true)]
    [InlineData(nameof(CreateUserDto.LastName), 100, true)]
    [InlineData(nameof(CreateUserDto.LastName), 101, false)]
    public void CreateUserValidator_NameLengthBoundaries_RequiredAndMax100(string field, int length, bool expectedValid)
    {
        var dto = field == nameof(CreateUserDto.FirstName)
            ? Dtos.CreateUser() with { FirstName = Text(length) }
            : Dtos.CreateUser() with { LastName = Text(length) };

        var result = new CreateUserDtoValidator().Validate(dto);

        AssertField(result, field, expectedValid);
    }

    [Theory]
    [Trait("ID", "BVA-29")]
    [InlineData(-1, false)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void CreateUserValidator_DepartmentIdBoundaries_MustBePositive(int departmentId, bool expectedValid)
    {
        var dto = Dtos.CreateUser(departmentId: departmentId);

        var result = new CreateUserDtoValidator().Validate(dto);

        AssertField(result, nameof(CreateUserDto.DepartmentId), expectedValid);
    }

    [Theory]
    [Trait("ID", "BVA-30")]
    [InlineData(-1, false)]
    [InlineData(0, true)]  // Employee
    [InlineData(2, true)]  // Admin
    [InlineData(3, false)]
    public void CreateUserValidator_RoleBoundaries_MustBeDefinedEnum(int role, bool expectedValid)
    {
        var dto = Dtos.CreateUser() with { Role = (UserRole)role };

        var result = new CreateUserDtoValidator().Validate(dto);

        AssertField(result, nameof(CreateUserDto.Role), expectedValid);
    }

    // ================================================================ UpdateUserDtoValidator

    [Theory]
    [Trait("ID", "BVA-31")]
    [InlineData(0, false)]
    [InlineData(100, true)]
    [InlineData(101, false)]
    public void UpdateUserValidator_FirstNameLengthBoundaries_RequiredAndMax100(int length, bool expectedValid)
    {
        var dto = ValidUpdateUser() with { FirstName = Text(length) };

        var result = new UpdateUserDtoValidator().Validate(dto);

        AssertField(result, nameof(UpdateUserDto.FirstName), expectedValid);
    }

    [Theory]
    [Trait("ID", "BVA-32")]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void UpdateUserValidator_DepartmentIdBoundaries_MustBePositive(int departmentId, bool expectedValid)
    {
        var dto = ValidUpdateUser() with { DepartmentId = departmentId };

        var result = new UpdateUserDtoValidator().Validate(dto);

        AssertField(result, nameof(UpdateUserDto.DepartmentId), expectedValid);
    }

    // ================================================================ Yorum / onay / red

    public static TheoryData<string?, bool> CommentCases => new()
    {
        { null, false },
        { "", false },
        { "   ", false },
        { Text(1), true },
        { Text(2000), true },
        { Text(2001), false }
    };

    [Theory]
    [Trait("ID", "BVA-33")]
    [MemberData(nameof(CommentCases))]
    public void CreateCommentValidator_ContentBoundaries_RequiredAndMax2000(string? content, bool expectedValid)
    {
        var dto = new CreateCommentDto(content!);

        var result = new CreateCommentDtoValidator().Validate(dto);

        AssertField(result, nameof(CreateCommentDto.Content), expectedValid);
    }

    public static TheoryData<string?, bool> ApproveCommentCases => new()
    {
        { null, true },
        { "", true },
        { Text(1000), true },
        { Text(1001), false }
    };

    [Theory]
    [Trait("ID", "BVA-34")]
    [MemberData(nameof(ApproveCommentCases))]
    public void ApproveRequestValidator_CommentBoundaries_OptionalMax1000(string? comment, bool expectedValid)
    {
        var dto = new ApproveRequestDto(comment);

        var result = new ApproveRequestDtoValidator().Validate(dto);

        AssertField(result, nameof(ApproveRequestDto.Comment), expectedValid);
    }

    public static TheoryData<string?, bool> RejectCommentCases => new()
    {
        { null, false },
        { "", false },
        { "   ", false },
        { Text(1), true },
        { Text(1000), true },
        { Text(1001), false }
    };

    [Theory]
    [Trait("ID", "BVA-35")]
    [MemberData(nameof(RejectCommentCases))]
    public void RejectRequestValidator_CommentBoundaries_RequiredAndMax1000(string? comment, bool expectedValid)
    {
        var dto = new RejectRequestDto(comment!);

        var result = new RejectRequestDtoValidator().Validate(dto);

        AssertField(result, nameof(RejectRequestDto.Comment), expectedValid);
    }

    // ================================================================ Departman

    [Theory]
    [Trait("ID", "BVA-36")]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(150, true)]
    [InlineData(151, false)]
    public void CreateDepartmentValidator_NameBoundaries_RequiredAndMax150(int length, bool expectedValid)
    {
        var dto = new CreateDepartmentDto(Text(length));

        var result = new CreateDepartmentDtoValidator().Validate(dto);

        AssertField(result, nameof(CreateDepartmentDto.Name), expectedValid);
    }

    [Theory]
    [Trait("ID", "BVA-37")]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(150, true)]
    [InlineData(151, false)]
    public void UpdateDepartmentValidator_NameBoundaries_RequiredAndMax150(int length, bool expectedValid)
    {
        var dto = new UpdateDepartmentDto(Text(length), IsActive: true);

        var result = new UpdateDepartmentDtoValidator().Validate(dto);

        AssertField(result, nameof(UpdateDepartmentDto.Name), expectedValid);
    }

    // ================================================================ Talep türü

    [Theory]
    [Trait("ID", "BVA-38")]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(100, true)]
    [InlineData(101, false)]
    public void CreateRequestTypeValidator_NameBoundaries_RequiredAndMax100(int length, bool expectedValid)
    {
        var dto = Dtos.CreateRequestType(name: Text(length));

        var result = new CreateRequestTypeDtoValidator().Validate(dto);

        AssertField(result, nameof(CreateRequestTypeDto.Name), expectedValid);
    }

    public static TheoryData<string?, bool> RequestTypeDescriptionCases => new()
    {
        { null, true },
        { "", true },
        { Text(500), true },
        { Text(501), false }
    };

    [Theory]
    [Trait("ID", "BVA-39")]
    [MemberData(nameof(RequestTypeDescriptionCases))]
    public void CreateRequestTypeValidator_DescriptionBoundaries_OptionalMax500(string? description, bool expectedValid)
    {
        var dto = Dtos.CreateRequestType(description: description);

        var result = new CreateRequestTypeDtoValidator().Validate(dto);

        AssertField(result, nameof(CreateRequestTypeDto.Description), expectedValid);
    }

    [Theory]
    [Trait("ID", "BVA-40")]
    [InlineData(0, false)]
    [InlineData(100, true)]
    [InlineData(101, false)]
    public void UpdateRequestTypeValidator_NameBoundaries_RequiredAndMax100(int length, bool expectedValid)
    {
        var dto = Dtos.UpdateRequestType(name: Text(length));

        var result = new UpdateRequestTypeDtoValidator().Validate(dto);

        AssertField(result, nameof(UpdateRequestTypeDto.Name), expectedValid);
    }

    [Theory]
    [Trait("ID", "BVA-41")]
    [MemberData(nameof(RequestTypeDescriptionCases))]
    public void UpdateRequestTypeValidator_DescriptionBoundaries_OptionalMax500(string? description, bool expectedValid)
    {
        var dto = Dtos.UpdateRequestType(description: description);

        var result = new UpdateRequestTypeDtoValidator().Validate(dto);

        AssertField(result, nameof(UpdateRequestTypeDto.Description), expectedValid);
    }

    // ================================================================ Yardımcılar

    private static string Text(int length) => new('a', length);

    private static decimal? ParseAmount(string? amount) =>
        amount is null ? null : decimal.Parse(amount, CultureInfo.InvariantCulture);

    private static UpdateUserDto ValidUpdateUser() =>
        new("Ayşe", "Yılmaz", UserRole.Employee, TestData.EngineeringDepartmentId, TestData.ManagerId, IsActive: true);

    /// <summary>
    /// Örnek DTO'nun geri kalanı geçerli olduğu için: geçerli beklenen durumda hiç hata yok,
    /// geçersiz beklenen durumda ise en az bir hata tam olarak <paramref name="property"/> alanında.
    /// </summary>
    private static void AssertField(ValidationResult result, string property, bool expectedValid)
    {
        if (expectedValid)
        {
            Assert.True(result.IsValid,
                $"Hata beklenmiyordu: {string.Join("; ", result.Errors.Select(e => $"{e.PropertyName}: {e.ErrorMessage}"))}");
        }
        else
        {
            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, e => e.PropertyName == property);
        }
    }
}
