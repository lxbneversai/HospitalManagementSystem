namespace HospitalManagementSystem.Services;

/// <summary>Small auth contract so password and OTP flows can be tested without network access.</summary>
public sealed record PasswordAuthSession(string AccessToken, string UserId);

public interface IPasswordAuthApi
{
    Task ResetPasswordForEmailAsync(string email);
    Task<PasswordAuthSession?> VerifyRecoveryOtpAsync(string email, string otp);
    Task<PasswordAuthSession?> SignInWithEmailAsync(string email, string password);
    Task<string?> UpdatePasswordAsync(string accessToken, string password);
    Task SignOutLocalAsync(string accessToken);
}

public sealed class SupabasePasswordAuthApi(Supabase.Gotrue.Api api) : IPasswordAuthApi
{
    public Task ResetPasswordForEmailAsync(string email) => api.ResetPasswordForEmail(email);

    public async Task<PasswordAuthSession?> VerifyRecoveryOtpAsync(string email, string otp)
    {
        var session = await api.VerifyEmailOTP(email, otp, Supabase.Gotrue.Constants.EmailOtpType.Recovery);
        return session?.User is null || string.IsNullOrEmpty(session.AccessToken)
            ? null
            : new PasswordAuthSession(session.AccessToken, session.User.Id!);
    }

    public async Task<PasswordAuthSession?> SignInWithEmailAsync(string email, string password)
    {
        Supabase.Gotrue.Session? session;
        try
        {
            session = await api.SignInWithEmail(email, password);
        }
        catch (Supabase.Gotrue.Exceptions.GotrueException ex) when (ex.ErrorCode == "invalid_credentials")
        {
            return null;
        }
        return session?.User is null || string.IsNullOrEmpty(session.AccessToken)
            ? null
            : new PasswordAuthSession(session.AccessToken, session.User.Id!);
    }

    public async Task<string?> UpdatePasswordAsync(string accessToken, string password)
    {
        var user = await api.UpdateUser(accessToken, new Supabase.Gotrue.UserAttributes { Password = password });
        return user?.Id;
    }

    public Task SignOutLocalAsync(string accessToken) =>
        api.SignOut(accessToken, Supabase.Gotrue.Constants.SignOutScope.Local);
}
