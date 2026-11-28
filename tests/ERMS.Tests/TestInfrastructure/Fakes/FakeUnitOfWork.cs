using ERMS.Application.Abstractions.Persistence;

namespace ERMS.Tests.TestInfrastructure.Fakes;

/// <summary>Counts SaveChangesAsync calls so a test can check that a service persisted its changes.</summary>
public sealed class FakeUnitOfWork : IUnitOfWork
{
    public int SaveChangesCalls { get; private set; }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        SaveChangesCalls++;
        return Task.FromResult(1);
    }
}
