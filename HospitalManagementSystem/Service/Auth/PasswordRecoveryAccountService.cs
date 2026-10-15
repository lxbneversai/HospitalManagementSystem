using System.Text.Json;

namespace HospitalManagementSystem.Services;

/// <summary>Kiểm tra email đã có tài khoản hệ thống trước khi gửi mã khôi phục.</summary>
public sealed class PasswordRecoveryAccountService(Supabase.Client client, Func<Task> initialize)
{
    public static PasswordRecoveryAccountService Default { get; } =
        new(SupabaseService.Client, SupabaseService.InitializeAsync);

    public async Task<bool> ExistsAsync(string email)
    {
        email = email.Trim();
        if (!AuthValidation.IsEmail(email))
            throw new ArgumentException("Vui lòng nhập địa chỉ email hợp lệ.");
        await initialize();

        // Chỉ gọi RPC trả true/false. Không cấp quyền đọc auth.users/user_accounts cho người chưa đăng nhập.
        // SQL kiểm tra email ở auth.users và dòng tài khoản tương ứng ở public.user_accounts.
        var result = await client.Rpc("hms_password_recovery_account_exists", new { p_email = email });
        using var json = JsonDocument.Parse(result.Content ?? "null");
        return json.RootElement.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            // Thiếu RPC hoặc phản hồi lỗi không được hiểu nhầm là email chưa đăng ký hay cho gửi mã tiếp.
            _ => throw new JsonException("Kết quả kiểm tra tài khoản phải là true hoặc false.")
        };
    }
}
