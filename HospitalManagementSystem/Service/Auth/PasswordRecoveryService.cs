using System.Net.Http;
using Supabase.Gotrue;
using Supabase.Gotrue.Exceptions;
using static Supabase.Gotrue.Constants;

namespace HospitalManagementSystem.Services;

/// <summary>
/// Khôi phục mật khẩu bằng email OTP. API stateless giữ phiên khôi phục tách khỏi phiên đăng nhập chính.
/// </summary>
public sealed class PasswordRecoveryService(Api api, Func<string, Task<bool>> accountExists)
{
    private string? _email;
    private Session? _session;

    // Gửi qua mẫu Reset Password có {{ .Token }}; Supabase dùng Custom SMTP đã cấu hình.
    // Không dùng SignInWithOtp vì đây là khôi phục tài khoản cũ, không phải tạo/đăng nhập tài khoản.
    public async Task SendOtpAsync(string email)
    {
        email = email.Trim();
        if (!AuthValidation.IsEmail(email))
            throw new ArgumentException("Vui lòng nhập địa chỉ email hợp lệ.");
        // Kiểm tra cả lần gửi đầu lẫn gửi lại; không chuyển sang nhập OTP nếu email chưa có trong DB.
        // Không dùng phản hồi /recover để suy ra tồn tại vì Supabase có thể trả thành công cho email lạ.
        if (!await accountExists(email))
            throw new ArgumentException("Email chưa được đăng ký trong hệ thống.");
        if (_session != null) await CancelAsync();
        await api.ResetPasswordForEmail(email);
        _email = email;
    }

    public async Task VerifyOtpAsync(string otp)
    {
        if (_email == null)
            throw new InvalidOperationException("Cần gửi yêu cầu OTP trước khi xác thực.");
        otp = otp.Trim();
        if (!AuthValidation.IsRecoveryOtp(otp))
            throw new ArgumentException("Vui lòng nhập mã OTP gồm 6 chữ số.");

        // Chỉ nhận phiên do Supabase xác thực đúng loại Recovery, không tự kiểm tra mã ở máy người dùng.
        var session = await api.VerifyEmailOTP(_email, otp, EmailOtpType.Recovery);
        if (session?.User == null || string.IsNullOrEmpty(session.AccessToken))
            throw new InvalidOperationException("Không nhận được phiên khôi phục hợp lệ.");
        _session = session;
    }

    public async Task SetNewPasswordAsync(string password)
    {
        // Chặn đổi mật khẩu nếu chưa có phiên OTP hợp lệ, ngay cả khi gọi thẳng dịch vụ.
        var session = _session ?? throw new InvalidOperationException("Cần xác thực OTP trước khi đổi mật khẩu.");
        if (password.Length < 8)
            throw new ArgumentException("Mật khẩu phải có ít nhất 8 ký tự.");
        var user = await api.UpdateUser(session.AccessToken!, new UserAttributes { Password = password });
        if (user == null || user.Id != session.User!.Id)
            throw new InvalidOperationException("Không nhận được phản hồi đổi mật khẩu hợp lệ.");

        // Chỉ báo đổi thành công sau UpdateUser; lỗi thu hồi phiên không được báo thành lỗi đổi mật khẩu.
        await CancelAsync();
    }

    public async Task CancelAsync()
    {
        var session = _session;
        _session = null;
        _email = null;
        if (session == null) return;
        try { await api.SignOut(session.AccessToken!, SignOutScope.Local); }
        // Luôn bỏ token trong bộ nhớ khi hủy/hoàn tất, kể cả lúc mạng mất kết nối.
        // API không có bộ lưu phiên hay tự làm mới token; không ảnh hưởng phiên của thiết bị khác.
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or GotrueException) { }
    }
}
