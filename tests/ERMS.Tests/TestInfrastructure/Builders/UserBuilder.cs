using ERMS.Domain.Entities;
using ERMS.Domain.Enums;
using ERMS.Tests.TestInfrastructure.Fakes;

namespace ERMS.Tests.TestInfrastructure.Builders;

/// <summary>
/// Builds a <see cref="User"/>. Defaults: active Employee in the Engineering department,
/// no manager, password <see cref="TestData.DefaultPassword"/> (hashed with <see cref="FakePasswordHasher"/>).
/// </summary>
/// <example><code>
/// var user = new UserBuilder().WithId(50).AsEmployee().ReportingTo(TestData.ManagerId).Build();
/// </code></example>
public sealed class UserBuilder
{
    private int _id;
    private string _firstName = "Test";
    private string _lastName = "User";
    private string? _email;
    private string _passwordHash = FakePasswordHasher.HashOf(TestData.DefaultPassword);
    private UserRole _role = UserRole.Employee;
    private int _departmentId = TestData.EngineeringDepartmentId;
    private int? _managerId;
    private bool _isActive = true;

    public UserBuilder WithId(int id)
    {
        _id = id;
        return this;
    }

    public UserBuilder Named(string firstName, string lastName)
    {
        _firstName = firstName;
        _lastName = lastName;
        return this;
    }

    public UserBuilder WithEmail(string email)
    {
        _email = email;
        return this;
    }

    public UserBuilder WithPassword(string plainPassword)
    {
        _passwordHash = FakePasswordHasher.HashOf(plainPassword);
        return this;
    }

    public UserBuilder WithRole(UserRole role)
    {
        _role = role;
        return this;
    }

    public UserBuilder AsEmployee() => WithRole(UserRole.Employee);

    public UserBuilder AsManager() => WithRole(UserRole.Manager);

    public UserBuilder AsAdmin() => WithRole(UserRole.Admin);

    public UserBuilder InDepartment(int departmentId)
    {
        _departmentId = departmentId;
        return this;
    }

    public UserBuilder ReportingTo(int? managerId)
    {
        _managerId = managerId;
        return this;
    }

    public UserBuilder Inactive()
    {
        _isActive = false;
        return this;
    }

    public User Build() => new()
    {
        Id = _id,
        FirstName = _firstName,
        LastName = _lastName,
        Email = _email ?? $"{_firstName}.{_lastName}{(_id == 0 ? string.Empty : _id.ToString())}@erms.test".ToLowerInvariant(),
        PasswordHash = _passwordHash,
        Role = _role,
        DepartmentId = _departmentId,
        ManagerId = _managerId,
        IsActive = _isActive
    };
}
