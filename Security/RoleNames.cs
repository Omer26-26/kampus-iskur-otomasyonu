namespace IskurOtomasyonu.Security;

public static class RoleNames
{
    public const string Student = "Student";
    public const string Advisor = "Advisor";
    public const string DepartmentHead = "DepartmentHead";
    public const string FacultySecretary = "FacultySecretary";
    public const string DeanOffice = "DeanOffice";
    public const string FacultyAdministration = "FacultyAdministration";

    // Existing development-only administrator account; retained until account migration.
    public const string Coordinator = "Coordinator";
}

public static class PolicyNames
{
    public const string FacultyManagement = "FacultyManagement";
    public const string DepartmentManagement = "DepartmentManagement";
    public const string AdvisorWork = "AdvisorWork";
    public const string TaskAssignment = "TaskAssignment";
}
