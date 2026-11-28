using ERMS.Domain.Entities;
using ERMS.Domain.Enums;

namespace ERMS.Tests.TestInfrastructure.Builders;

/// <summary>
/// Builds a <see cref="Request"/>. Defaults: a valid Draft leave request ("İzin", with
/// start and end dates) by <see cref="TestData.EmployeeId"/>, Normal priority.
/// </summary>
/// <example><code>
/// var request = new RequestBuilder().AsExpense(amount: 120m).Pending().Build();
/// </code></example>
public sealed class RequestBuilder
{
    private int _id;
    private int _requestTypeId = TestData.LeaveTypeId;
    private RequestType? _requestType;
    private int _requesterId = TestData.EmployeeId;
    private User? _requester;
    private string _title = "Annual leave";
    private string _description = "Family visit";
    private RequestStatus _status = RequestStatus.Draft;
    private RequestPriority _priority = RequestPriority.Normal;
    private DateTime? _startDate = TestData.LeaveStart;
    private DateTime? _endDate = TestData.LeaveEnd;
    private decimal? _amount;
    private DateTime _createdAt = TestData.FixedNow;
    private DateTime _updatedAt = TestData.FixedNow;

    public RequestBuilder WithId(int id)
    {
        _id = id;
        return this;
    }

    /// <summary>Leave request ("İzin"): sets dates, clears the amount.</summary>
    public RequestBuilder AsLeave(DateTime? start = null, DateTime? end = null)
    {
        _requestTypeId = TestData.LeaveTypeId;
        _requestType = null;
        _title = "Annual leave";
        _description = "Family visit";
        _startDate = start ?? TestData.LeaveStart;
        _endDate = end ?? TestData.LeaveEnd;
        _amount = null;
        return this;
    }

    /// <summary>Expense request ("Masraf"): sets the amount, clears the dates.</summary>
    public RequestBuilder AsExpense(decimal? amount = 250m)
    {
        _requestTypeId = TestData.ExpenseTypeId;
        _requestType = null;
        _title = "Taxi receipt";
        _description = "Client visit";
        _startDate = null;
        _endDate = null;
        _amount = amount;
        return this;
    }

    /// <summary>Any request type by Id (e.g. <see cref="TestData.EquipmentTypeId"/>).</summary>
    public RequestBuilder OfType(int requestTypeId)
    {
        _requestTypeId = requestTypeId;
        _requestType = null;
        return this;
    }

    /// <summary>A request type object; also sets the RequestType navigation property.</summary>
    public RequestBuilder OfType(RequestType requestType)
    {
        _requestTypeId = requestType.Id;
        _requestType = requestType;
        return this;
    }

    public RequestBuilder By(int requesterId)
    {
        _requesterId = requesterId;
        _requester = null;
        return this;
    }

    /// <summary>A requester object; also sets the Requester navigation property.</summary>
    public RequestBuilder By(User requester)
    {
        _requesterId = requester.Id;
        _requester = requester;
        return this;
    }

    public RequestBuilder WithStatus(RequestStatus status)
    {
        _status = status;
        return this;
    }

    public RequestBuilder Draft() => WithStatus(RequestStatus.Draft);

    public RequestBuilder Pending() => WithStatus(RequestStatus.Pending);

    public RequestBuilder Approved() => WithStatus(RequestStatus.Approved);

    public RequestBuilder Rejected() => WithStatus(RequestStatus.Rejected);

    public RequestBuilder Cancelled() => WithStatus(RequestStatus.Cancelled);

    public RequestBuilder WithTitle(string title)
    {
        _title = title;
        return this;
    }

    public RequestBuilder WithDescription(string description)
    {
        _description = description;
        return this;
    }

    public RequestBuilder WithPriority(RequestPriority priority)
    {
        _priority = priority;
        return this;
    }

    public RequestBuilder WithDates(DateTime? start, DateTime? end)
    {
        _startDate = start;
        _endDate = end;
        return this;
    }

    public RequestBuilder WithAmount(decimal? amount)
    {
        _amount = amount;
        return this;
    }

    public RequestBuilder CreatedAt(DateTime createdAt)
    {
        _createdAt = createdAt;
        _updatedAt = createdAt;
        return this;
    }

    public Request Build()
    {
        var request = new Request
        {
            Id = _id,
            RequestTypeId = _requestTypeId,
            RequesterId = _requesterId,
            Title = _title,
            Description = _description,
            Status = _status,
            Priority = _priority,
            StartDate = _startDate,
            EndDate = _endDate,
            Amount = _amount,
            CreatedAt = _createdAt,
            UpdatedAt = _updatedAt
        };

        if (_requestType is not null)
        {
            request.RequestType = _requestType;
        }

        if (_requester is not null)
        {
            request.Requester = _requester;
        }

        return request;
    }
}
