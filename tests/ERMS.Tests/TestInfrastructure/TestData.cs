using ERMS.Tests.TestInfrastructure.Builders;

namespace ERMS.Tests.TestInfrastructure;

/// <summary>
/// Well-known Ids, names and dates shared by all tests, plus the standard organization
/// that <see cref="ErmsTestContext.WithStandardOrganization"/> seeds.
///
/// Standard organization:
/// <code>
///  Engineering (1)                          Finance (2)
///  ├─ Manager      #20  (Manager)           ├─ OtherManager  #30 (Manager)
///  │  ├─ Employee #10  (Employee)           │  └─ OtherEmployee #31 (Employee)
///  │  ├─ Colleague #11 (Employee)           │
///  │  └─ InactiveEmployee #12 (inactive)    │
///  └─ Admin        #1   (Admin, no manager) │
///
///  Request types: İzin #1 (leave), Masraf #2 (expense), Ekipman #3 (no approval),
///                 Eski Tür #4 (inactive)
/// </code>
/// Employee #10 and Manager #20 match the Ids used by the pre-existing tests.
/// </summary>
public static class TestData
{
    // Users
    public const int AdminId = 1;
    public const int EmployeeId = 10;
    public const int ColleagueId = 11;
    public const int InactiveEmployeeId = 12;
    public const int ManagerId = 20;
    public const int OtherManagerId = 30;
    public const int OtherEmployeeId = 31;

    /// <summary>An Id that no seeded user has.</summary>
    public const int UnknownUserId = 999;

    public const string DefaultPassword = "Passw0rd!";

    // Departments
    public const int EngineeringDepartmentId = 1;
    public const int FinanceDepartmentId = 2;

    // Request types — names must match RequestService's LeaveTypeName / ExpenseTypeName.
    public const int LeaveTypeId = 1;
    public const int ExpenseTypeId = 2;
    public const int EquipmentTypeId = 3;
    public const int InactiveTypeId = 4;
    public const string LeaveTypeName = "İzin";
    public const string ExpenseTypeName = "Masraf";
    public const string EquipmentTypeName = "Ekipman";

    /// <summary>An Id that no seeded request or request type has.</summary>
    public const int UnknownId = 999;

    // Dates (fixed, so tests do not depend on today's date)
    public static readonly DateTime FixedNow = new(2026, 11, 1, 9, 0, 0, DateTimeKind.Utc);
    public static readonly DateTime LeaveStart = new(2026, 12, 21);
    public static readonly DateTime LeaveEnd = new(2026, 12, 24);

    internal static void SeedStandardOrganization(ErmsTestContext context)
    {
        context.Departments.Seed(
            new DepartmentBuilder().WithId(EngineeringDepartmentId).Named("Engineering").Build(),
            new DepartmentBuilder().WithId(FinanceDepartmentId).Named("Finance").Build());

        context.Users.Seed(
            new UserBuilder().WithId(AdminId).Named("Ada", "Admin").AsAdmin().Build(),
            new UserBuilder().WithId(ManagerId).Named("Mehmet", "Manager").AsManager().Build(),
            new UserBuilder().WithId(EmployeeId).Named("Ahmet", "Employee").ReportingTo(ManagerId).Build(),
            new UserBuilder().WithId(ColleagueId).Named("Cem", "Colleague").ReportingTo(ManagerId).Build(),
            new UserBuilder().WithId(InactiveEmployeeId).Named("Irmak", "Inactive").ReportingTo(ManagerId).Inactive().Build(),
            new UserBuilder().WithId(OtherManagerId).Named("Oya", "OtherManager").AsManager()
                .InDepartment(FinanceDepartmentId).Build(),
            new UserBuilder().WithId(OtherEmployeeId).Named("Onur", "OtherEmployee").ReportingTo(OtherManagerId)
                .InDepartment(FinanceDepartmentId).Build());

        context.RequestTypes.Seed(
            new RequestTypeBuilder().WithId(LeaveTypeId).Named(LeaveTypeName).RequiresApproval().Build(),
            new RequestTypeBuilder().WithId(ExpenseTypeId).Named(ExpenseTypeName).RequiresApproval().Build(),
            new RequestTypeBuilder().WithId(EquipmentTypeId).Named(EquipmentTypeName).RequiresApproval(false).Build(),
            new RequestTypeBuilder().WithId(InactiveTypeId).Named("Eski Tür").Inactive().Build());
    }
}
