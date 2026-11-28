using System.Linq.Expressions;
using ERMS.Application.Abstractions.Persistence;
using ERMS.Domain.Common;

namespace ERMS.Tests.TestInfrastructure.Fakes;

/// <summary>
/// In-memory <see cref="IRepository{TEntity}"/> backed by a list. Use it instead of a
/// Moq setup when a test needs real lookups (GetByIdAsync, FirstOrDefaultAsync with an
/// expression, FindAsync, ...).
///
/// Differences from the real EF Core repository, keep them in mind:
/// - No change tracking: entities are the same objects the test seeded, so a service's
///   changes are visible immediately, even without SaveChanges. Assert on
///   <see cref="FakeUnitOfWork.SaveChangesCalls"/> to check that changes were persisted.
/// - Queries run as LINQ-to-Objects, so string comparison is case-sensitive
///   (SQL Server's default collation is not).
/// - Navigation properties are not loaded automatically.
/// </summary>
public sealed class FakeRepository<TEntity> : IRepository<TEntity>
    where TEntity : BaseEntity
{
    private readonly List<TEntity> _items = [];

    /// <summary>Everything currently stored, in insertion order.</summary>
    public IReadOnlyList<TEntity> Items => _items;

    /// <summary>Entities passed to AddAsync / AddRangeAsync by the code under test.</summary>
    public List<TEntity> Added { get; } = [];

    /// <summary>Entities passed to Update by the code under test.</summary>
    public List<TEntity> Updated { get; } = [];

    /// <summary>Entities passed to Remove by the code under test.</summary>
    public List<TEntity> Removed { get; } = [];

    /// <summary>
    /// Puts entities into the store as test data (not recorded in <see cref="Added"/>).
    /// An entity with Id 0 gets the next free Id.
    /// </summary>
    public FakeRepository<TEntity> Seed(params TEntity[] entities)
    {
        foreach (var entity in entities)
        {
            Store(entity);
        }

        return this;
    }

    /// <summary>Returns the stored entity with this Id, or throws if there is none.</summary>
    public TEntity Get(int id) =>
        Find(id) ?? throw new InvalidOperationException(
            $"No {typeof(TEntity).Name} with Id {id} was seeded in this test.");

    /// <summary>Returns the stored entity with this Id, or null.</summary>
    public TEntity? Find(int id) => _items.FirstOrDefault(e => e.Id == id);

    public IQueryable<TEntity> Query() => _items.AsQueryable();

    public Task<TEntity?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Find(id));

    public Task<TEntity?> FirstOrDefaultAsync(
        Expression<Func<TEntity, bool>> predicate,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(_items.AsQueryable().FirstOrDefault(predicate));

    public Task<List<TEntity>> GetAllAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(_items.ToList());

    public Task<List<TEntity>> FindAsync(
        Expression<Func<TEntity, bool>> predicate,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(_items.AsQueryable().Where(predicate).ToList());

    public Task AddAsync(TEntity entity, CancellationToken cancellationToken = default)
    {
        Store(entity);
        Added.Add(entity);
        return Task.CompletedTask;
    }

    public async Task AddRangeAsync(
        IEnumerable<TEntity> entities,
        CancellationToken cancellationToken = default)
    {
        foreach (var entity in entities)
        {
            await AddAsync(entity, cancellationToken);
        }
    }

    public void Update(TEntity entity)
    {
        var index = _items.FindIndex(e => e.Id == entity.Id);
        if (index >= 0)
        {
            _items[index] = entity;
        }
        else
        {
            Store(entity);
        }

        Updated.Add(entity);
    }

    public void Remove(TEntity entity)
    {
        _items.RemoveAll(e => e.Id == entity.Id);
        Removed.Add(entity);
    }

    private void Store(TEntity entity)
    {
        if (entity.Id == 0)
        {
            entity.Id = _items.Count == 0 ? 1 : _items.Max(e => e.Id) + 1;
        }
        else if (_items.Any(e => e.Id == entity.Id && !ReferenceEquals(e, entity)))
        {
            throw new InvalidOperationException(
                $"A different {typeof(TEntity).Name} with Id {entity.Id} is already stored.");
        }

        if (!_items.Contains(entity))
        {
            _items.Add(entity);
        }
    }
}
