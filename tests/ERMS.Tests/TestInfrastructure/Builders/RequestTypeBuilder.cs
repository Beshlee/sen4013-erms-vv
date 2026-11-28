using ERMS.Domain.Entities;

namespace ERMS.Tests.TestInfrastructure.Builders;

/// <summary>Builds a <see cref="RequestType"/>. Defaults: active, requires approval.</summary>
public sealed class RequestTypeBuilder
{
    private int _id;
    private string _name = "Eğitim";
    private string? _description;
    private bool _requiresApproval = true;
    private bool _isActive = true;

    public RequestTypeBuilder WithId(int id)
    {
        _id = id;
        return this;
    }

    public RequestTypeBuilder Named(string name)
    {
        _name = name;
        return this;
    }

    public RequestTypeBuilder WithDescription(string? description)
    {
        _description = description;
        return this;
    }

    public RequestTypeBuilder RequiresApproval(bool requiresApproval = true)
    {
        _requiresApproval = requiresApproval;
        return this;
    }

    public RequestTypeBuilder Inactive()
    {
        _isActive = false;
        return this;
    }

    public RequestType Build() => new()
    {
        Id = _id,
        Name = _name,
        Description = _description,
        RequiresApproval = _requiresApproval,
        IsActive = _isActive
    };
}
