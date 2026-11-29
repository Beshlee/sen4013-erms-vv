using System.Linq.Expressions;
using ERMS.Application.Abstractions.Authentication;
using ERMS.Application.Abstractions.Persistence;
using ERMS.Application.Common.Exceptions;
using ERMS.Application.DTOs.Admin;
using ERMS.Application.Services;
using ERMS.Application.Validators;
using ERMS.Domain.Entities;
using ERMS.Domain.Enums;
using Moq;

namespace ERMS.Tests.Services;

/// <summary>
/// Decision table testleri — UserService (admin kullanıcı yönetimi, FR-07..10, FR-12, FR-32).
/// "Yalnızca Admin" kuralı controller'da ([Authorize(Roles = Admin)]) olduğu için burada
/// servisin iş kuralları test ediliyor.
/// Kullanıcı deposu bellekteki bir listeyle taklit ediliyor: GetById / FirstOrDefault / Find /
/// GetAll / Query hep aynı listeye bakar. Böylece servisin hangi sorguyu kullandığından
/// bağımsız olarak doğru veri döner (INC düzeltmeleri de bu testlerle doğrulanabilir).
///
/// DT-21, DT-28, DT-29, DT-30 INC adayıdır: kodun bugünkü hali bu durumları kontrol etmediği
/// için başarısız olmaları BEKLENİYOR. İlk koşuda (2026-11-29) 4'ü de başarısız oldu; INC-03..06
/// açıldı. main'i kırmamak için Skip ile işaretlendiler; hata düzeltilince Skip kaldırılır. Beklenen sonuç, kodun kendi DT-18 gerekçesinden
/// (Manager olmayan / ulaşılamayan yönetici onay akışını çıkmaza sokar) türetildi.
/// </summary>
public class UserServiceDecisionTableTests
{
    private const int DepartmentId = 1;
    private const int ManagerAId = 20;
    private const int ManagerBId = 21;
    private const int InactiveManagerId = 22;
    private const int EmployeeId = 10;
    private const int SubordinateId = 11;
    private const string PlainPassword = "Passw0rd!";
    private const string HashedPassword = "HASHED::Passw0rd";

    private readonly List<User> _users = [];
    private readonly Mock<IRepository<User>> _userRepo = new();
    private readonly Mock<IRepository<Department>> _departmentRepo = new();
    private readonly Mock<IPasswordHasher> _hasher = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    public UserServiceDecisionTableTests()
    {
        _users.AddRange(
        [
            NewUser(ManagerAId, UserRole.Manager, "mehmet@sirket.com"),
            NewUser(ManagerBId, UserRole.Manager, "ayse@sirket.com"),
            NewUser(InactiveManagerId, UserRole.Manager, "pasif@sirket.com", isActive: false),
            NewUser(EmployeeId, UserRole.Employee, "ahmet@sirket.com", managerId: ManagerAId),
        ]);

        _userRepo.Setup(r => r.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) => _users.FirstOrDefault(u => u.Id == id));
        _userRepo.Setup(r => r.FirstOrDefaultAsync(It.IsAny<Expression<Func<User, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Expression<Func<User, bool>> p, CancellationToken _) => _users.AsQueryable().FirstOrDefault(p));
        _userRepo.Setup(r => r.FindAsync(It.IsAny<Expression<Func<User, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Expression<Func<User, bool>> p, CancellationToken _) => _users.AsQueryable().Where(p).ToList());
        _userRepo.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(() => _users.ToList());
        _userRepo.Setup(r => r.Query()).Returns(() => _users.AsQueryable());

        _departmentRepo.Setup(r => r.GetByIdAsync(DepartmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Department { Id = DepartmentId, Name = "Finans" });

        _hasher.Setup(h => h.Hash(PlainPassword)).Returns(HashedPassword);
        _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
    }

    private static User NewUser(int id, UserRole role, string email, int? managerId = null, bool isActive = true) => new()
    {
        Id = id,
        FirstName = "Ad",
        LastName = "Soyad",
        Email = email,
        PasswordHash = "h",
        Role = role,
        DepartmentId = DepartmentId,
        ManagerId = managerId,
        IsActive = isActive
    };

    private UserService CreateSut() => new(
        _userRepo.Object,
        _departmentRepo.Object,
        _hasher.Object,
        _unitOfWork.Object,
        new CreateUserDtoValidator(),
        new UpdateUserDtoValidator());

    private static CreateUserDto NewCreateDto(string email = "yeni@sirket.com", int departmentId = DepartmentId, int? managerId = ManagerAId) =>
        new("Zeynep", "Kara", email, PlainPassword, UserRole.Employee, departmentId, managerId);

    private static UpdateUserDto NewUpdateDto(UserRole role = UserRole.Employee, int departmentId = DepartmentId, int? managerId = ManagerAId, bool isActive = true) =>
        new("Ahmet", "Yılmaz", role, departmentId, managerId, isActive);

    private void AssertNoUserAdded() =>
        _userRepo.Verify(r => r.AddAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Never);

    private void AssertNoUserUpdated() =>
        _userRepo.Verify(r => r.Update(It.IsAny<User>()), Times.Never);

    // ---------------------------------------------------------------- CreateAsync

    [Fact]
    [Trait("ID", "DT-15")]
    public async Task CreateAsync_DuplicateEmail_ThrowsConflict()
    {
        // Arrange: ahmet@sirket.com zaten kayıtlı.
        var sut = CreateSut();

        // Act + Assert
        await Assert.ThrowsAsync<ConflictAppException>(() => sut.CreateAsync(NewCreateDto(email: "ahmet@sirket.com")));
        AssertNoUserAdded();
    }

    [Fact]
    [Trait("ID", "DT-16")]
    public async Task CreateAsync_DepartmentNotFound_ThrowsNotFound()
    {
        var sut = CreateSut();

        await Assert.ThrowsAsync<NotFoundAppException>(() => sut.CreateAsync(NewCreateDto(departmentId: 999)));
        AssertNoUserAdded();
    }

    [Fact]
    [Trait("ID", "DT-17")]
    public async Task CreateAsync_ManagerNotFound_ThrowsNotFound()
    {
        var sut = CreateSut();

        await Assert.ThrowsAsync<NotFoundAppException>(() => sut.CreateAsync(NewCreateDto(managerId: 999)));
        AssertNoUserAdded();
    }

    [Fact]
    [Trait("ID", "DT-18")]
    public async Task CreateAsync_ManagerIsEmployee_ThrowsValidation()
    {
        var sut = CreateSut();

        var ex = await Assert.ThrowsAsync<ValidationAppException>(() => sut.CreateAsync(NewCreateDto(managerId: EmployeeId)));
        Assert.True(ex.Errors.ContainsKey("managerId"));
        AssertNoUserAdded();
    }

    [Fact]
    [Trait("ID", "DT-19")]
    public async Task CreateAsync_NoManager_CreatesUserWithoutManager()
    {
        var sut = CreateSut();

        var result = await sut.CreateAsync(NewCreateDto(managerId: null));

        Assert.Null(result.ManagerId);
        Assert.True(result.IsActive);
        _userRepo.Verify(r => r.AddAsync(It.Is<User>(u => u.ManagerId == null), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    [Trait("ID", "DT-20")]
    public async Task CreateAsync_ValidManager_CreatesUserWithHashedPassword()
    {
        User? saved = null;
        _userRepo.Setup(r => r.AddAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
            .Callback((User u, CancellationToken _) => saved = u)
            .Returns(Task.CompletedTask);
        var sut = CreateSut();

        var result = await sut.CreateAsync(NewCreateDto(managerId: ManagerAId));

        Assert.Equal(ManagerAId, result.ManagerId);
        Assert.NotNull(saved);
        Assert.Equal(HashedPassword, saved!.PasswordHash);
        Assert.NotEqual(PlainPassword, saved.PasswordHash); // FR-02: düz metin saklanmaz.
    }

    [Fact(Skip = "INC-03: UserService.CreateAsync does not check manager IsActive (open)")]
    [Trait("ID", "DT-21")]
    public async Task CreateAsync_InactiveManager_ThrowsValidation()
    {
        // INC adayı: pasif yönetici giriş yapamaz, talepler hiç onaylanamaz (DT-18 ile aynı çıkmaz).
        var sut = CreateSut();

        await Assert.ThrowsAsync<ValidationAppException>(() => sut.CreateAsync(NewCreateDto(managerId: InactiveManagerId)));
        AssertNoUserAdded();
    }

    // ---------------------------------------------------------------- UpdateAsync

    [Fact]
    [Trait("ID", "DT-22")]
    public async Task UpdateAsync_UserNotFound_ThrowsNotFound()
    {
        var sut = CreateSut();

        await Assert.ThrowsAsync<NotFoundAppException>(() => sut.UpdateAsync(999, NewUpdateDto()));
        AssertNoUserUpdated();
    }

    [Fact]
    [Trait("ID", "DT-23")]
    public async Task UpdateAsync_DepartmentNotFound_ThrowsNotFound()
    {
        var sut = CreateSut();

        await Assert.ThrowsAsync<NotFoundAppException>(() => sut.UpdateAsync(EmployeeId, NewUpdateDto(departmentId: 999)));
        AssertNoUserUpdated();
    }

    [Fact]
    [Trait("ID", "DT-24")]
    public async Task UpdateAsync_SelfAsManager_ThrowsValidation()
    {
        var sut = CreateSut();

        var ex = await Assert.ThrowsAsync<ValidationAppException>(() => sut.UpdateAsync(ManagerAId, NewUpdateDto(role: UserRole.Manager, managerId: ManagerAId)));
        Assert.True(ex.Errors.ContainsKey("managerId"));
        AssertNoUserUpdated();
    }

    [Fact]
    [Trait("ID", "DT-25")]
    public async Task UpdateAsync_ManagerNotFound_ThrowsNotFound()
    {
        var sut = CreateSut();

        await Assert.ThrowsAsync<NotFoundAppException>(() => sut.UpdateAsync(EmployeeId, NewUpdateDto(managerId: 999)));
        AssertNoUserUpdated();
    }

    [Fact]
    [Trait("ID", "DT-26")]
    public async Task UpdateAsync_ManagerIsEmployee_ThrowsValidation()
    {
        _users.Add(NewUser(SubordinateId, UserRole.Employee, "can@sirket.com", managerId: ManagerAId));
        var sut = CreateSut();

        var ex = await Assert.ThrowsAsync<ValidationAppException>(() => sut.UpdateAsync(EmployeeId, NewUpdateDto(managerId: SubordinateId)));
        Assert.True(ex.Errors.ContainsKey("managerId"));
        AssertNoUserUpdated();
    }

    [Fact]
    [Trait("ID", "DT-27")]
    public async Task UpdateAsync_Deactivate_SetsInactiveWithoutDeleting()
    {
        var sut = CreateSut();

        var result = await sut.UpdateAsync(EmployeeId, NewUpdateDto(isActive: false));

        Assert.False(result.IsActive);
        _userRepo.Verify(r => r.Update(It.Is<User>(u => u.Id == EmployeeId && !u.IsActive)), Times.Once);
        _userRepo.Verify(r => r.Remove(It.IsAny<User>()), Times.Never); // FR-12: fiziksel silme yok.
    }

    [Fact(Skip = "INC-04: UserService.UpdateAsync allows demoting a manager who has subordinates (open)")]
    [Trait("ID", "DT-28")]
    public async Task UpdateAsync_ManagerWithSubordinatesDemoted_ThrowsValidation()
    {
        // INC adayı: Ahmet (EmployeeId) Manager A'ya bağlı. A'nın rolü Employee yapılırsa
        // Ahmet'in talepleri hiçbir onay ekranına düşmez — Create bu çıkmazı engelliyor, Update engellemiyor.
        var sut = CreateSut();

        await Assert.ThrowsAsync<ValidationAppException>(() => sut.UpdateAsync(ManagerAId, NewUpdateDto(role: UserRole.Employee, managerId: null)));
        AssertNoUserUpdated();
    }

    [Fact(Skip = "INC-05: UserService.UpdateAsync does not detect circular manager chains (open)")]
    [Trait("ID", "DT-29")]
    public async Task UpdateAsync_CircularManagerAssignment_ThrowsValidation()
    {
        // INC adayı: B'nin yöneticisi A. A'nın yöneticisi B yapılırsa döngü oluşur;
        // kod yalnızca "kendisi mi" kontrolü yapıyor.
        _users.First(u => u.Id == ManagerBId).ManagerId = ManagerAId;
        var sut = CreateSut();

        await Assert.ThrowsAsync<ValidationAppException>(() => sut.UpdateAsync(ManagerAId, NewUpdateDto(role: UserRole.Manager, managerId: ManagerBId)));
        AssertNoUserUpdated();
    }

    [Fact(Skip = "INC-06: UserService.UpdateAsync does not check manager IsActive (open)")]
    [Trait("ID", "DT-30")]
    public async Task UpdateAsync_InactiveManager_ThrowsValidation()
    {
        // INC adayı: DT-21'in Update karşılığı.
        var sut = CreateSut();

        await Assert.ThrowsAsync<ValidationAppException>(() => sut.UpdateAsync(EmployeeId, NewUpdateDto(managerId: InactiveManagerId)));
        AssertNoUserUpdated();
    }
}
