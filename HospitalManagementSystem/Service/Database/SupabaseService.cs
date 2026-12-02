
using Supabase;

namespace HospitalManagementSystem.Services
{
    public static class SupabaseService
    {
        private static readonly SemaphoreSlim InitializationLock = new(1, 1);
        private static bool _initialized;

        private static readonly string ProjectUrl = Environment.GetEnvironmentVariable("SUPABASE_URL")
            ?? "https://gmiduxebwzjdkbaiyuvu.supabase.co";
        private static readonly string PublishableKey = Environment.GetEnvironmentVariable("SUPABASE_PUBLISHABLE_KEY")
            ?? "sb_publishable_t9CYOHcnsVLT1_tj5SlV8Q_WgTHSBTr";

        public static string FunctionsUrl => ProjectUrl.TrimEnd('/') + "/functions/v1";
        public static string ClientPublishableKey => PublishableKey;

        // Publishable key dùng cho ứng dụng WPF. Quyền dữ liệu được kiểm soát bằng Auth + RLS.
        // Không thay bằng secret/service_role key. Có thể đổi project qua biến môi trường.
        public static Client Client { get; private set; } =
            new Client(
                ProjectUrl,
                PublishableKey,
                new SupabaseOptions
                {
                    AutoConnectRealtime = false
                }
            );

        // API không lưu phiên đăng nhập: token khôi phục chỉ thuộc PasswordRecoveryService.
        // SMTP và mật khẩu ứng dụng Gmail được cấu hình trên Supabase, không đưa vào WPF.
        public static Supabase.Gotrue.Api CreateRecoveryApi() => new(
            ProjectUrl.TrimEnd('/') + "/auth/v1",
            new Dictionary<string, string> { ["apikey"] = PublishableKey });

        // Auth và UserAccountService dùng chung client để gửi access token của người đăng nhập.
        // Chỉ đánh dấu thành công sau InitializeAsync; lỗi mạng vẫn cho phép thử lại.
        public static async Task InitializeAsync()
        {
            await InitializationLock.WaitAsync();
            try
            {
                if (_initialized) return;
                await Client.InitializeAsync();
                _initialized = true;
            }
            finally { InitializationLock.Release(); }
        }

        // Thay client bằng client HTTP giả trong NUnit; production vẫn dùng cấu hình mặc định.
        internal static void ConfigureForTests(Client testClient)
        {
            Client = testClient ?? throw new ArgumentNullException(nameof(testClient));
            _initialized = true;
        }
    }
}
