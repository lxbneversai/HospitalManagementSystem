namespace HospitalManagementSystem.Services;

public enum UserWorkspace
{
    Locked,
    Patient,
    Doctor,
    Receptionist,
    Admin,
    AccountSummary
}

/// <summary>Maps the server-owned account role to the workspace shown after login.</summary>
public static class UserWorkspaceRouter
{
    public static UserWorkspace Resolve(string? role, bool isLocked)
    {
        if (isLocked) return UserWorkspace.Locked;
        return role switch
        {
            "patient" => UserWorkspace.Patient,
            "doctor" => UserWorkspace.Doctor,
            "receptionist" => UserWorkspace.Receptionist,
            "admin" => UserWorkspace.Admin,
            _ => UserWorkspace.AccountSummary
        };
    }
}
