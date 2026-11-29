using ERMS.Application.Abstractions.Persistence;
using ERMS.Application.Common.Models;
using ERMS.Domain.Entities;
using ERMS.Domain.Enums;

namespace ERMS.Tests.TestInfrastructure.Fakes;

/// <summary>
/// In-memory <see cref="IRequestQueryRepository"/> that reads the fake repositories of an
/// <see cref="ErmsTestContext"/>. It applies the same filters, ordering and paging as
/// ERMS.Infrastructure's RequestQueryRepository and fills the navigation properties the
/// real query includes.
///
/// It is a copy of the query logic, not the real EF query: string search is
/// case-insensitive here (as with SQL Server's default collation) and nothing is
/// translated to SQL. Bugs in the real EF query are out of reach of unit tests.
/// </summary>
public sealed class FakeRequestQueryRepository : IRequestQueryRepository
{
    private readonly ErmsTestContext _context;

    public FakeRequestQueryRepository(ErmsTestContext context)
    {
        _context = context;
    }

    public Task<PagedResult<Request>> GetEmployeeRequestsAsync(
        int employeeId,
        RequestQuery query,
        CancellationToken cancellationToken = default)
    {
        var requests = _context.Requests.Items
            .Select(Link)
            .Where(x => x.RequesterId == employeeId);

        if (query.Status is not null)
        {
            requests = requests.Where(x => x.Status == query.Status);
        }

        if (query.RequestTypeId is not null)
        {
            requests = requests.Where(x => x.RequestTypeId == query.RequestTypeId);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search;
            requests = requests.Where(x =>
                Contains(x.Title, search) ||
                Contains(x.Description, search) ||
                Contains(x.RequestType?.Name, search));
        }

        if (query.Priority is not null)
        {
            requests = requests.Where(x => x.Priority == query.Priority);
        }

        if (query.CreatedFrom is not null)
        {
            requests = requests.Where(x => x.CreatedAt >= query.CreatedFrom);
        }

        if (query.CreatedTo is not null)
        {
            var inclusiveEnd = query.CreatedTo.Value.Date.AddDays(1).AddTicks(-1);
            requests = requests.Where(x => x.CreatedAt <= inclusiveEnd);
        }

        if (query.MinAmount is not null)
        {
            requests = requests.Where(x => x.Amount >= query.MinAmount);
        }

        if (query.MaxAmount is not null)
        {
            requests = requests.Where(x => x.Amount <= query.MaxAmount);
        }

        var filtered = requests.ToList();
        var items = filtered
            .OrderByDescending(x => x.CreatedAt)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToList();

        return Task.FromResult(new PagedResult<Request>
        {
            Items = items,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = filtered.Count
        });
    }

    public Task<List<Request>> GetPendingManagerRequestsAsync(
        int managerId,
        CancellationToken cancellationToken = default)
    {
        var result = _context.Requests.Items
            .Select(Link)
            .Where(x => x.Status == RequestStatus.Pending && x.Requester?.ManagerId == managerId)
            .OrderBy(x => x.CreatedAt)
            .ToList();

        return Task.FromResult(result);
    }

    public Task<Request?> GetDetailAsync(int requestId, CancellationToken cancellationToken = default)
    {
        var request = _context.Requests.Find(requestId);
        if (request is null)
        {
            return Task.FromResult<Request?>(null);
        }

        Link(request);

        request.Approvals = _context.Approvals.Items.Where(a => a.RequestId == requestId).ToList();
        foreach (var approval in request.Approvals)
        {
            approval.Approver ??= _context.Users.Find(approval.ApproverId)!;
        }

        request.Comments = _context.Comments.Items.Where(c => c.RequestId == requestId).ToList();
        foreach (var comment in request.Comments)
        {
            comment.Author ??= _context.Users.Find(comment.AuthorId)!;
        }

        request.History = _context.History.Items
            .Where(h => h.RequestId == requestId)
            .OrderBy(h => h.ChangedAt)
            .ToList();
        foreach (var entry in request.History)
        {
            entry.ChangedBy ??= _context.Users.Find(entry.ChangedById)!;
        }

        request.Attachments = _context.Attachments.Items.Where(a => a.RequestId == requestId).ToList();

        return Task.FromResult<Request?>(request);
    }

    /// <summary>Fills Requester and RequestType from the context, as EF's Include would.</summary>
    private Request Link(Request request)
    {
        request.Requester ??= _context.Users.Find(request.RequesterId)!;
        request.RequestType ??= _context.RequestTypes.Find(request.RequestTypeId)!;
        return request;
    }

    private static bool Contains(string? value, string search) =>
        value is not null && value.Contains(search, StringComparison.OrdinalIgnoreCase);
}
