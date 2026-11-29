using ERMS.Application.Abstractions.Authentication;

namespace ERMS.Tests.TestInfrastructure.Fakes;

/// <summary>
/// Deterministic, readable stand-in for BCrypt: Hash("x") == "HASH::x".
/// Never use outside tests.
/// </summary>
public sealed class FakePasswordHasher : IPasswordHasher
{
    public const string Prefix = "HASH::";

    public static string HashOf(string plainPassword) => Prefix + plainPassword;

    public string Hash(string plainPassword) => HashOf(plainPassword);

    public bool Verify(string plainPassword, string passwordHash) => passwordHash == HashOf(plainPassword);
}
