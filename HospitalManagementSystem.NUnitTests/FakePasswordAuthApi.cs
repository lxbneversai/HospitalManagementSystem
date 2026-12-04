using HospitalManagementSystem.Services;

namespace HospitalManagementSystem.NUnitTests;

internal sealed class FakePasswordAuthApi : IPasswordAuthApi
{
    public string ValidOtp { get; set; } = "123456";
    public string UserId { get; set; } = "44444444-4444-4444-8444-444444444444";
    public bool SignInFails { get; set; }
    public bool OtpExpired { get; set; }
    public string CurrentPassword { get; set; } = "TestPass#123";
    public List<string> Calls { get; } = [];

    public Task ResetPasswordForEmailAsync(string email)
    {
        Calls.Add($"reset:{email}");
        return Task.CompletedTask;
    }

    public Task<PasswordAuthSession?> VerifyRecoveryOtpAsync(string email, string otp)
    {
        Calls.Add($"verify:{otp}");
        return Task.FromResult<PasswordAuthSession?>(!OtpExpired && otp == ValidOtp
            ? new PasswordAuthSession("recovery-token", UserId)
            : null);
    }

    public Task<PasswordAuthSession?> SignInWithEmailAsync(string email, string password)
    {
        Calls.Add($"signin:{email}");
        if (SignInFails) return Task.FromResult<PasswordAuthSession?>(null);
        if (password != CurrentPassword) return Task.FromResult<PasswordAuthSession?>(null);
        return Task.FromResult<PasswordAuthSession?>(new PasswordAuthSession("temporary-token", UserId));
    }

    public Task<string?> UpdatePasswordAsync(string accessToken, string password)
    {
        Calls.Add("update-password");
        CurrentPassword = password;
        return Task.FromResult<string?>(UserId);
    }

    public Task SignOutLocalAsync(string accessToken)
    {
        Calls.Add("signout-local");
        return Task.CompletedTask;
    }
}
