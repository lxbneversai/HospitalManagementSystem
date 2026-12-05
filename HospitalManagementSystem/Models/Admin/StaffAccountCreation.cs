namespace HospitalManagementSystem.Models.Admin;

public sealed class StaffAccountCreation
{
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
    public string Role { get; set; } = "";
    // Kept for callers built against the old request shape; the server ignores it.
    public string Code { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Specialty { get; set; } = "";
    public string WorkShift { get; set; } = "";
}
