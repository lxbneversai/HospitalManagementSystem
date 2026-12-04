using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using Supabase.Gotrue;
using Supabase.Gotrue.Exceptions;

namespace HospitalManagementSystem.Services;

/// <summary>
/// Tập trung các lời gọi Supabase Auth để màn hình chỉ xử lý nhập liệu và hiển thị kết quả.
/// </summary>
public static class AuthenticationService
{
    /// <summary>
    /// Đăng nhập bằng email/mật khẩu và chỉ trả về người dùng khi có access token hợp lệ.
    /// </summary>
    public static async Task<User> SignInAsync(string email, string password)
    {
        await SupabaseService.InitializeAsync();
        var session = await SupabaseService.Client.Auth.SignIn(email, password);
        if (session?.User == null || string.IsNullOrEmpty(session.AccessToken))
            throw new InvalidOperationException("Không nhận được phiên đăng nhập. Vui lòng thử lại.");
        return session.User;
    }

    /// <summary>
    /// Gửi yêu cầu tạo tài khoản Auth kèm thông tin cá nhân.
    /// Confirm email đã tắt; kết thúc phiên tự tạo bởi SignUp để người dùng đăng nhập riêng.
    /// </summary>
    public static async Task RegisterAsync(string fullName, DateTime birthDate, string gender,
        string phone, string email, string password)
    {
        if (!AuthValidation.IsGender(gender))
            throw new ArgumentException("Giới tính chỉ được chọn Nam hoặc Nữ.", nameof(gender));
        await SupabaseService.InitializeAsync();
        // Trigger trong database/003_patient_module.sql dùng metadata để tạo hồ sơ patients.
        // Không nhận role từ form/metadata. Trigger tạo user_accounts với role='patient'.
        var session = await SupabaseService.Client.Auth.SignUp(email, password, new SignUpOptions
        {
            Data = new Dictionary<string, object>
            {
                ["full_name"] = fullName,
                // Dùng định dạng cố định khi gửi dữ liệu, độc lập với định dạng ngày trên máy.
                ["date_of_birth"] = birthDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                ["gender"] = gender,
                ["phone"] = phone
            }
        });
        // Với Confirm email tắt, đăng ký thành công phải trả về người dùng và access token.
        if (session?.User == null || string.IsNullOrEmpty(session.AccessToken))
            throw new InvalidOperationException("Không nhận được phản hồi đăng ký hợp lệ. Vui lòng thử lại.");

        // Supabase tự đăng nhập khi SignUp. Chỉ kết thúc phiên vừa tạo, không ảnh hưởng thiết bị khác.
        // Hoàn tất bước này trước khi chuyển về đăng nhập để ứng dụng không giữ phiên tự động.
        await SupabaseService.Client.Auth.SignOut(Supabase.Gotrue.Constants.SignOutScope.Local);
    }

    // Giao việc kết thúc phiên đăng nhập cho Supabase Auth.
    public static async Task SignOutAsync() => await SupabaseService.Client.Auth.SignOut();

    // Chuyển mã lỗi thành thông báo tiếng Việt, tránh đưa phản hồi kỹ thuật thô lên giao diện.
    public static string GetErrorMessage(Exception exception) => exception switch
    {
        GotrueException auth => auth.ErrorCode switch
        {
            "invalid_credentials" => "Email hoặc mật khẩu không chính xác. Vui lòng thử lại",
            "email_not_confirmed" => "Email chưa được xác nhận. Vui lòng mở email xác nhận, bấm liên kết rồi đăng nhập lại.",
            "user_already_exists" or "email_exists" => "Email đã được đăng ký. Vui lòng đăng nhập hoặc đặt lại mật khẩu.",
            "weak_password" => "Mật khẩu chưa đáp ứng yêu cầu bảo mật. Hãy dùng mật khẩu mạnh hơn.",
            "same_password" => "Mật khẩu mới phải khác mật khẩu hiện tại.",
            "otp_expired" or "otp_disabled" => "Mã OTP không đúng hoặc đã hết hạn. Vui lòng kiểm tra mã hoặc gửi lại mã mới.",
            "session_expired" or "session_not_found" or "refresh_token_not_found" => "Phiên đặt lại mật khẩu đã hết hạn. Vui lòng yêu cầu mã OTP mới.",
            "email_address_not_authorized" => "Hệ thống chưa thể gửi email đến địa chỉ này. Vui lòng liên hệ quản trị viên.",
            "over_email_send_rate_limit" or "over_request_rate_limit" => "Bạn thao tác quá nhanh. Vui lòng đợi một lát rồi thử lại.",
            "signup_disabled" => "Hệ thống hiện chưa cho phép đăng ký. Vui lòng liên hệ quản trị viên.",
            "email_address_invalid" or "validation_failed" => "Thông tin chưa hợp lệ. Vui lòng kiểm tra lại email và mật khẩu.",
            _ => "Không thể hoàn tất yêu cầu. Vui lòng thử lại sau hoặc liên hệ quản trị viên."
        },
        HttpRequestException => "Không thể kết nối đến hệ thống. Vui lòng kiểm tra kết nối mạng và thử lại.",
        TaskCanceledException => "Kết nối mất quá nhiều thời gian. Vui lòng thử lại.",
        Supabase.Postgrest.Exceptions.PostgrestException => "Không kiểm tra được email đăng ký. Vui lòng thử lại hoặc liên hệ quản trị viên kiểm tra cấu hình Supabase.",
        JsonException => "Không nhận được kết quả kiểm tra email hợp lệ. Vui lòng thử lại hoặc liên hệ quản trị viên.",
        ArgumentException argument => argument.Message,
        _ => "Đã có lỗi khi xử lý yêu cầu. Vui lòng thử lại."
    };
}
