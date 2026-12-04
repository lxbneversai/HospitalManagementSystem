using System.Net.Mail;
using System.Text.RegularExpressions;

namespace HospitalManagementSystem.Services;

/// <summary>
/// Kiểm tra định dạng dữ liệu ngay trên ứng dụng trước khi gửi yêu cầu xác thực.
/// </summary>
internal static class AuthValidation
{
    public static bool IsRequiredText(string? value) => !string.IsNullOrWhiteSpace(value);
    public static bool HasRequiredPassword(string? password) => !string.IsNullOrEmpty(password);
    public static bool IsPasswordLongEnough(string? password) => password?.Length >= 8;
    public static bool PasswordsMatch(string? password, string? confirmation) => password == confirmation;

    // Dùng chung ở biểu mẫu và dịch vụ để chỉ chấp nhận hai lựa chọn Nam, Nữ.
    public static bool IsGender(string? gender) => gender is "Nam" or "Nữ";

    // OTP mặc định của Supabase gồm đúng 6 chữ số ASCII; giữ cả số 0 ở đầu mã.
    public static bool IsRecoveryOtp(string otp) => Regex.IsMatch(otp, @"\A[0-9]{6}\z");

    // So sánh Address để chỉ nhận địa chỉ email thuần, không nhận dạng "Tên <email>".
    public static bool IsEmail(string email) => email.Length <= 254
        && MailAddress.TryCreate(email, out var address)
        && address.Address == email && address.Host.Contains('.');

    // Bỏ dấu cách và ký tự phân cách; vẫn giữ dấu + của mã quốc gia.
    public static string NormalizePhone(string phone) => Regex.Replace(phone, @"[\s().-]", "");
    // Kiểm tra đầu số 0 hoặc +84 và số lượng chữ số; không xác minh số có đang hoạt động.
    public static bool IsPhone(string phone) => Regex.IsMatch(phone, @"^(?:0[0-9]{9,10}|\+84[0-9]{9,10})$");
}
