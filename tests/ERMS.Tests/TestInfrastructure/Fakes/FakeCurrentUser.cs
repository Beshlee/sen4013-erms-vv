using ERMS.Application.Abstractions.Authentication;
using ERMS.Domain.Enums;

namespace ERMS.Tests.TestInfrastructure.Fakes;

/// <summary>
/// The logged-in user as the services see it. Prefer <see cref="ErmsTestContext.LoginAs(ERMS.Domain.Entities.User)"/>
/// over setting the properties directly.
/// </summary>
public sealed class FakeCurrentUser : ICurrentUserService
{
    public int? UserId { get; set; }

    public UserRole? Role { get; set; }

    public bool IsAuthenticated => UserId is not null;
}
