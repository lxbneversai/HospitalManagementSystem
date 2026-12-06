using System.Net;
using System.Text.Json;
using HospitalManagementSystem.Services;
using Supabase.Gotrue;
using Supabase.Gotrue.Exceptions;

// Dùng SDK thật với HTTP giả lập để kiểm tra hợp đồng recovery/verify/user và vòng đời token.
internal static class PasswordRecoveryChecks
{
    public static async Task<int> RunAsync()
    {
        const string email = "patient@example.test";
        const string id = "11111111-1111-4111-8111-111111111111";
        const string recoveryToken = "recovery-access-token";
        const string newPassword = "new-test-password";
        using var handler = new RecordingHandler();
        using var http = new HttpClient(handler);
        var api = new Api("https://recovery-test.invalid/auth/v1",
            new Dictionary<string, string> { ["apikey"] = "sb_publishable_test" }, http);
        using var lookupHandler = new RecordingHandler { ResponseBody = "true" };
        using var lookupHttp = new HttpClient(lookupHandler);
        var lookupClient = new Supabase.Client("https://lookup-test.invalid", "sb_publishable_test",
            new Supabase.SupabaseOptions { HttpClient = lookupHttp, AutoConnectRealtime = false, AutoRefreshToken = false });
        var lookup = new PasswordRecoveryAccountService(lookupClient, () => lookupClient.InitializeAsync());
        var recovery = new PasswordRecoveryService(new SupabasePasswordAuthApi(api), lookup.ExistsAsync);
        var checks = 0;
        var mainSession = SupabaseService.Client.Auth.CurrentSession;
        var sessionBody = JsonSerializer.Serialize(new
        {
            access_token = recoveryToken, token_type = "bearer", expires_in = 3600,
            refresh_token = "recovery-refresh-token", user = new { id, email }
        });

        await Expect<InvalidOperationException>(() => recovery.SetNewPasswordAsync(newPassword),
            "Không được đổi mật khẩu trước xác thực OTP");
        await Expect<InvalidOperationException>(() => recovery.VerifyOtpAsync("012345"),
            "Không được xác thực khi chưa yêu cầu OTP");
        await Expect<ArgumentException>(() => recovery.SendOtpAsync("invalid"), "Chặn email không hợp lệ");
        Check(handler.Requests.Count == 0, "Dữ liệu sai hoặc thiếu OTP không gửi yêu cầu HTTP");
        Check(lookupHandler.Requests.Count == 0, "Email sai định dạng không truy vấn DB");

        lookupHandler.ResponseBody = "false";
        try
        {
            await recovery.SendOtpAsync(email);
            throw new Exception("FAIL: Email chưa có tài khoản không được gửi OTP.");
        }
        catch (ArgumentException ex)
        {
            Check(AuthenticationService.GetErrorMessage(ex) == "Email chưa được đăng ký trong hệ thống.",
                "Báo rõ email chưa có trong DB");
        }
        Check(handler.Requests.Count == 0, "Email không tồn tại không gọi /recover gửi OTP");
        await Expect<InvalidOperationException>(() => recovery.VerifyOtpAsync("012345"),
            "Email không tồn tại không mở bước xác thực OTP");

        lookupHandler.Status = HttpStatusCode.NotFound;
        lookupHandler.ResponseBody = """{"code":"PGRST202","message":"RPC missing: private details","details":null,"hint":null}""";
        try
        {
            await recovery.SendOtpAsync(email);
            throw new Exception("FAIL: Thiếu RPC phải chặn gửi OTP.");
        }
        catch (Supabase.Postgrest.Exceptions.PostgrestException ex)
        {
            var message = AuthenticationService.GetErrorMessage(ex);
            Check(message.Contains("Không kiểm tra được email") && !message.Contains("private details"),
                "RPC chưa cài báo lỗi cấu hình thay vì hiểu nhầm email không tồn tại");
        }
        Check(handler.Requests.Count == 0, "Lỗi kiểm tra DB không được bỏ qua để gửi mã");
        lookupHandler.Status = HttpStatusCode.OK;
        foreach (var response in new[] { "null", "{}", "[]", "\"true\"" })
        {
            lookupHandler.ResponseBody = response;
            await Expect<JsonException>(() => recovery.SendOtpAsync(email), "Từ chối kết quả kiểm tra DB không phải boolean: " + response);
        }
        Check(handler.Requests.Count == 0, "Phản hồi DB không hợp lệ không gửi OTP");
        lookupHandler.ResponseBody = "true";

        await recovery.SendOtpAsync("  " + email + "  ");
        var lookupRequest = lookupHandler.Requests[^1];
        using (var body = JsonDocument.Parse(lookupRequest.Body!))
            Check(lookupRequest.Method == HttpMethod.Post
                && lookupRequest.Url.EndsWith("/rest/v1/rpc/hms_password_recovery_account_exists")
                && body.RootElement.GetProperty("p_email").GetString() == email,
                "Kiểm tra đúng email bằng RPC trước khi gửi OTP, không đọc danh sách tài khoản");
        Check(lookupClient.Auth.CurrentSession == null, "Có thể kiểm tra email trước khi đăng nhập");
        var request = handler.Requests[^1];
        using (var body = JsonDocument.Parse(request.Body!))
            Check(request.Method == HttpMethod.Post && request.Url.EndsWith("/auth/v1/recover")
                && body.RootElement.GetProperty("email").GetString() == email,
                "Yêu cầu khôi phục đúng email, không gọi đăng nhập OTP hoặc tạo tài khoản");

        foreach (var otp in new[] { "", "12345", "1234567", "12a456", "１２３４５６", "12345\n" })
        {
            Check(!AuthValidation.IsRecoveryOtp(otp), "Từ chối định dạng OTP: " + JsonSerializer.Serialize(otp));
        }
        await Expect<ArgumentException>(() => recovery.VerifyOtpAsync("12345"), "OTP thiếu chữ số không gọi xác thực");
        Check(handler.Requests.Count == 1, "Chặn mã sai định dạng trước khi gọi mạng");

        handler.Status = HttpStatusCode.Forbidden;
        handler.ResponseBody = """{"code":403,"error_code":"otp_expired","msg":"Token has expired or is invalid"}""";
        try
        {
            await recovery.VerifyOtpAsync("000000");
            throw new Exception("FAIL: OTP sai phải bị từ chối.");
        }
        catch (GotrueException ex)
        {
            Check(AuthenticationService.GetErrorMessage(ex).Contains("Mã OTP không đúng hoặc đã hết hạn"),
                "Thông báo tiếng Việt khi OTP sai hoặc hết hạn");
        }
        var requestCount = handler.Requests.Count;
        await Expect<InvalidOperationException>(() => recovery.SetNewPasswordAsync(newPassword),
            "Mã sai không cấp quyền đổi mật khẩu");
        Check(handler.Requests.Count == requestCount, "Không gửi UpdateUser sau mã sai");

        lookupHandler.ResponseBody = "false";
        await Expect<ArgumentException>(() => recovery.SendOtpAsync(email), "Gửi lại cũng kiểm tra email còn tồn tại");
        Check(handler.Requests.Count == requestCount, "Email bị xóa không được gửi lại OTP");
        lookupHandler.ResponseBody = "true";

        // Gửi lại bị lỗi mạng/server không được làm mất email của mã trước đó.
        handler.Status = HttpStatusCode.TooManyRequests;
        handler.ResponseBody = """{"code":429,"error_code":"over_email_send_rate_limit","msg":"Rate limit exceeded"}""";
        await Expect<GotrueException>(() => recovery.SendOtpAsync(email), "Gửi lại bị giới hạn phải báo lỗi");
        handler.Status = HttpStatusCode.OK;
        handler.ResponseBody = "{}";
        await Expect<InvalidOperationException>(() => recovery.VerifyOtpAsync("012345"),
            "Phản hồi xác thực thiếu token không được cấp quyền đổi mật khẩu");

        handler.ResponseBody = sessionBody;
        await recovery.VerifyOtpAsync(" 012345 ");
        request = handler.Requests[^1];
        using (var body = JsonDocument.Parse(request.Body!))
            Check(request.Url.EndsWith("/auth/v1/verify")
                && body.RootElement.GetProperty("email").GetString() == email
                && body.RootElement.GetProperty("token").GetString() == "012345"
                && body.RootElement.GetProperty("type").GetString() == "recovery",
                "Xác thực đúng loại recovery và giữ chữ số 0 ở đầu mã");
        Check(ReferenceEquals(mainSession, SupabaseService.Client.Auth.CurrentSession),
            "Xác thực OTP không thay đổi phiên đăng nhập chính");
        requestCount = handler.Requests.Count;
        await Expect<ArgumentException>(() => recovery.SetNewPasswordAsync("short"), "Từ chối mật khẩu dưới 8 ký tự");
        Check(handler.Requests.Count == requestCount, "Mật khẩu ngắn không gọi UpdateUser");

        handler.Status = HttpStatusCode.UnprocessableEntity;
        handler.ResponseBody = """{"code":422,"error_code":"same_password","msg":"New password should be different"}""";
        try
        {
            await recovery.SetNewPasswordAsync(newPassword);
            throw new Exception("FAIL: Không được báo thành công khi server từ chối mật khẩu.");
        }
        catch (GotrueException ex)
        {
            Check(AuthenticationService.GetErrorMessage(ex).Contains("khác mật khẩu hiện tại"),
                "Mật khẩu cũ bị server từ chối, vẫn cho phép thử lại");
        }
        handler.Status = HttpStatusCode.OK;
        handler.ResponseBody = JsonSerializer.Serialize(new { id, email });
        // Lỗi thu hồi phiên sau UpdateUser không được làm người dùng tưởng mật khẩu chưa đổi.
        handler.LogoutStatus = HttpStatusCode.InternalServerError;
        await recovery.SetNewPasswordAsync(newPassword);
        request = handler.Requests[^2];
        using (var body = JsonDocument.Parse(request.Body!))
            Check(request.Method == HttpMethod.Put && request.Url.EndsWith("/auth/v1/user")
                && request.Authorization == "Bearer " + recoveryToken
                && body.RootElement.GetProperty("password").GetString() == newPassword,
                "Đổi mật khẩu bằng đúng access token của phiên khôi phục");
        Check(handler.Requests[^1].Url.EndsWith("/auth/v1/logout?scope=local"),
            "Thu hồi riêng phiên khôi phục sau khi đổi mật khẩu");
        await Expect<InvalidOperationException>(() => recovery.SetNewPasswordAsync(newPassword),
            "Hoàn tất rồi không tái sử dụng token khôi phục");
        Check(ReferenceEquals(mainSession, SupabaseService.Client.Auth.CurrentSession),
            "Hoàn tất không đăng nhập hoặc đăng xuất phiên chính");

        handler.LogoutStatus = HttpStatusCode.NoContent;
        handler.ResponseBody = "{}";
        await recovery.SendOtpAsync(email);
        await recovery.CancelAsync();
        await Expect<InvalidOperationException>(() => recovery.VerifyOtpAsync("012345"),
            "Hủy trước xác thực phải xóa email đang khôi phục");
        await recovery.SendOtpAsync(email);
        handler.ResponseBody = sessionBody;
        await recovery.VerifyOtpAsync("012345");
        await recovery.CancelAsync();
        await Expect<InvalidOperationException>(() => recovery.SetNewPasswordAsync(newPassword),
            "Hủy sau xác thực phải xóa quyền đổi mật khẩu");
        Check(handler.Requests[^1].Url.EndsWith("/auth/v1/logout?scope=local"),
            "Quay lại đăng nhập cũng thu hồi riêng phiên OTP");
        return checks;

        void Check(bool condition, string message)
        {
            if (!condition) throw new Exception("FAIL: " + message);
            checks++;
            Console.WriteLine("PASS: " + message);
        }

        async Task Expect<T>(Func<Task> action, string message) where T : Exception
        {
            try { await action(); }
            catch (T) { Check(true, message); return; }
            throw new Exception("FAIL: " + message);
        }
    }
}
