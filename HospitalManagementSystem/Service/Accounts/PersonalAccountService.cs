using System.Net.Http;

namespace HospitalManagementSystem.Services;

/// <summary>Thông tin phiên đăng nhập và thao tác bảo mật dùng chung cho nhân viên.</summary>
public static class PersonalAccountService
{
    public static async Task<(Guid Id, string Email)> GetCurrentAsync()
    {
        await SupabaseService.InitializeAsync();
        var user = SupabaseService.Client.Auth.CurrentUser;
        if (!Guid.TryParse(user?.Id, out var id) || string.IsNullOrWhiteSpace(user?.Email))
            throw new InvalidOperationException("Phiên đăng nhập đã hết. Vui lòng đăng nhập lại.");
        return (id, user.Email);
    }

    public static async Task ChangePasswordAsync(string currentPassword, string password, string confirmation)
    {
        if (string.IsNullOrEmpty(currentPassword)) throw new ArgumentException("Vui lòng nhập mật khẩu hiện tại.");
        if (password.Length < 8) throw new ArgumentException("Mật khẩu mới phải có ít nhất 8 ký tự.");
        if (password != confirmation) throw new ArgumentException("Mật khẩu xác nhận không khớp.");
        if (password == currentPassword) throw new ArgumentException("Mật khẩu mới phải khác mật khẩu hiện tại.");

        var (userId, email) = await GetCurrentAsync();
        var client = SupabaseService.Client;
        var api = SupabaseService.CreateRecoveryApi();
        var verified = await api.SignInWithEmail(email, currentPassword);
        if (string.IsNullOrEmpty(verified?.AccessToken) || verified.User?.Id != userId.ToString())
            throw new InvalidOperationException("Không xác minh được tài khoản. Hãy kiểm tra mật khẩu hiện tại.");
        try
        {
            var accessToken = client.Auth.CurrentSession?.AccessToken;
            if (client.Auth.CurrentUser?.Id != userId.ToString() || string.IsNullOrEmpty(accessToken))
                throw new InvalidOperationException("Phiên đăng nhập đã thay đổi. Vui lòng đăng nhập lại.");
            var updated = await api.UpdateUser(accessToken,
                new Supabase.Gotrue.UserAttributes { Password = password });
            if (updated?.Id != userId.ToString())
                throw new InvalidOperationException("Không nhận được xác nhận đổi mật khẩu.");
        }
        finally
        {
            try { await api.SignOut(verified.AccessToken, Supabase.Gotrue.Constants.SignOutScope.Local); }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or Supabase.Gotrue.Exceptions.GotrueException) { }
        }
    }
}
