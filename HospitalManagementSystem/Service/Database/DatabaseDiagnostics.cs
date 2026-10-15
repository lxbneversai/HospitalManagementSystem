namespace HospitalManagementSystem.Services;

/// <summary>Chỉ kiểm tra endpoint/cột của user_accounts, không tải bản ghi tài khoản.</summary>
public static class DatabaseDiagnostics
{
    public static async Task CheckAsync()
    {
        await SupabaseService.InitializeAsync();
        await SupabaseService.Client.From<Models.UserAccount>()
            .Select("id,role,is_locked,created_at").Limit(0).Get();
        // HTTP 200 + [] chỉ xác nhận endpoint/cột và quyền SELECT.
        // Muốn xác nhận quyền đọc dòng, đăng nhập rồi gọi UserAccountService.Default.GetCurrentAsync().
    }
}
