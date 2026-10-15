using HospitalManagementSystem.Models;
using static Supabase.Postgrest.Constants;

namespace HospitalManagementSystem.Services;

/// <summary>Chỉ đọc tài khoản của người đang đăng nhập từ public.user_accounts.</summary>
public sealed class UserAccountService
{
    public static UserAccountService Default { get; } =
        new(SupabaseService.Client, SupabaseService.InitializeAsync);

    private readonly Supabase.Client _client;
    private readonly Func<Task> _initialize;

    public UserAccountService(Supabase.Client client, Func<Task> initialize)
    {
        _client = client;
        _initialize = initialize;
    }

    public async Task<UserAccount> GetCurrentAsync()
    {
        await _initialize();
        if (!Guid.TryParse(_client.Auth.CurrentUser?.Id, out var userId))
            throw new InvalidOperationException("Vui lòng đăng nhập trước khi đọc tài khoản.");

        // Dùng đúng id do Supabase Auth trả về. RLS trên server vẫn kiểm tra auth.uid().
        // Không tự INSERT từ WPF: trigger trên server tạo role=patient ngay khi đăng ký,
        // kể cả lúc người dùng chưa xác nhận email và chưa nhận access token.
        var result = await _client.From<UserAccount>()
            .Filter("id", Operator.Equals, userId.ToString()).Limit(1).Get();
        return result.Models.SingleOrDefault()
            ?? throw new InvalidOperationException(
                "Chưa đọc được user_accounts. Chạy database/001_client_access.sql và kiểm tra quyền RLS.");
    }
}
