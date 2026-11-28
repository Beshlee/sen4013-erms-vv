using ERMS.Application.DTOs.Admin;
using ERMS.Application.DTOs.Approvals;
using ERMS.Application.DTOs.Requests;
using ERMS.Domain.Entities;
using ERMS.Domain.Enums;

namespace ERMS.Tests.TestInfrastructure;

/// <summary>
/// Valid example DTOs. They are records, so change one field with <c>with</c>:
/// <code>var dto = Dtos.CreateLeave() with { Title = new string('a', 201) };</code>
/// </summary>
public static class Dtos
{
    public static CreateRequestDto CreateLeave(bool saveAsDraft = false) => new(
        TestData.LeaveTypeId, "Annual leave", "Family visit",
        TestData.LeaveStart, TestData.LeaveEnd, null, RequestPriority.Normal, saveAsDraft);

    public static CreateRequestDto CreateExpense(decimal? amount = 250m, bool saveAsDraft = false) => new(
        TestData.ExpenseTypeId, "Taxi receipt", "Client visit",
        null, null, amount, RequestPriority.Normal, saveAsDraft);

    public static UpdateRequestDto UpdateLeave() => new(
        TestData.LeaveTypeId, "Annual leave (updated)", "Family visit",
        TestData.LeaveStart, TestData.LeaveEnd, null, RequestPriority.Normal);

    public static UpdateRequestDto UpdateExpense(decimal? amount = 250m) => new(
        TestData.ExpenseTypeId, "Taxi receipt (updated)", "Client visit",
        null, null, amount, RequestPriority.Normal);

    /// <summary>An update that keeps every field of <paramref name="request"/> as it is.</summary>
    public static UpdateRequestDto UpdateFrom(Request request) => new(
        request.RequestTypeId, request.Title, request.Description,
        request.StartDate, request.EndDate, request.Amount, request.Priority);

    public static ApproveRequestDto Approve(string? comment = null) => new(comment);

    public static RejectRequestDto Reject(string comment = "Insufficient leave balance") => new(comment);

    public static CreateCommentDto Comment(string content = "Please attach the receipt.") => new(content);

    public static CreateUserDto CreateUser(
        string email = "ayse.yilmaz@erms.test",
        UserRole role = UserRole.Employee,
        int departmentId = TestData.EngineeringDepartmentId,
        int? managerId = TestData.ManagerId) => new(
        "Ayşe", "Yılmaz", email, TestData.DefaultPassword, role, departmentId, managerId);

    /// <summary>An update that keeps every field of <paramref name="user"/> as it is.</summary>
    public static UpdateUserDto UpdateUserFrom(User user) => new(
        user.FirstName, user.LastName, user.Role, user.DepartmentId, user.ManagerId, user.IsActive);

    public static CreateDepartmentDto CreateDepartment(string name = "Marketing") => new(name);

    public static UpdateDepartmentDto UpdateDepartment(string name = "Marketing", bool isActive = true) => new(name, isActive);

    public static CreateRequestTypeDto CreateRequestType(
        string name = "Eğitim", string? description = "Training budget", bool requiresApproval = true) =>
        new(name, description, requiresApproval);

    public static UpdateRequestTypeDto UpdateRequestType(
        string name = "Eğitim", string? description = "Training budget", bool requiresApproval = true, bool isActive = true) =>
        new(name, description, requiresApproval, isActive);
}
