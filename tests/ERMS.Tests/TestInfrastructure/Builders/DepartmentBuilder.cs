using ERMS.Domain.Entities;

namespace ERMS.Tests.TestInfrastructure.Builders;

/// <summary>Builds a <see cref="Department"/>. Defaults: active "Engineering".</summary>
public sealed class DepartmentBuilder
{
    private int _id;
    private string _name = "Engineering";
    private bool _isActive = true;

    public DepartmentBuilder WithId(int id)
    {
        _id = id;
        return this;
    }

    public DepartmentBuilder Named(string name)
    {
        _name = name;
        return this;
    }

    public DepartmentBuilder Inactive()
    {
        _isActive = false;
        return this;
    }

    public Department Build() => new()
    {
        Id = _id,
        Name = _name,
        IsActive = _isActive,
        CreatedAt = TestData.FixedNow
    };
}
