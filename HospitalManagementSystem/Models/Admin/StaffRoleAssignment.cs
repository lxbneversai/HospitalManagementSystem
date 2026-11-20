namespace HospitalManagementSystem.Models.Admin;

public sealed class StaffRoleAssignment
{
    public Guid AccountId { get; set; }
    public string Role { get; set; } = "";
    public Guid? ProfileId { get; set; }
    public string Code { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Specialty { get; set; } = "";
    public string WorkShift { get; set; } = "";
}
