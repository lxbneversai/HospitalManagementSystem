using System.Net;
using System.Text;
using System.Text.Json;
using HospitalManagementSystem.Services;
using Supabase;
using Supabase.Gotrue.Exceptions;

// Chạy Auth SDK với HTTP giả lập; không tạo tài khoản hoặc gửi email trên Supabase thật.
const string id = "11111111-1111-4111-8111-111111111111";
const string email = "patient@example.test";
using var handler = new RecordingHandler();
using var http = new HttpClient(handler);
SupabaseService.Client = new Client("https://auth-test.invalid", "sb_publishable_test",
    new SupabaseOptions { HttpClient = http, AutoConnectRealtime = false, AutoRefreshToken = false });
var checks = 0;
var token = Encode(new { alg = "HS256", typ = "JWT" }) + "." + Encode(new
{
    sub = id, role = "authenticated", exp = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds()
}) + ".test";
var signedInResponse = JsonSerializer.Serialize(new
{
    access_token = token, token_type = "bearer", expires_in = 3600, refresh_token = "test-refresh",
    user = new { id, email, aud = "authenticated", role = "authenticated", email_confirmed_at = "2026-10-15T03:00:00Z" }
});

// Confirm email tắt: SignUp cấp phiên ngay, nhưng dịch vụ phải kết thúc phiên đó trước khi trả về.
handler.ResponseBody = signedInResponse;
await Register("Nam");
Check(handler.Requests[0].Method == HttpMethod.Post
    && handler.Requests[0].Url.EndsWith("/auth/v1/signup"), "Gửi yêu cầu đăng ký đến Auth");
Check(handler.Requests.Count == 2 && handler.Requests[1].Url.EndsWith("/auth/v1/logout?scope=local")
    && handler.Requests[1].Authorization == "Bearer " + token,
    "Chỉ kết thúc phiên đăng ký vừa tạo, không đăng xuất các thiết bị khác");
Check(SupabaseService.Client.Auth.CurrentSession == null && SupabaseService.Client.Auth.CurrentUser == null,
    "Đăng ký xong không giữ phiên tự đăng nhập");
using (var body = JsonDocument.Parse(handler.Requests[0].Body!))
{
    var metadata = body.RootElement.GetProperty("data");
    Check(metadata.GetProperty("date_of_birth").GetString() == "2000-10-15"
        && metadata.GetProperty("full_name").GetString() == "Nguyễn Văn An"
        && metadata.GetProperty("phone").GetString() == "0912345678"
        && metadata.GetProperty("gender").GetString() == "Nam"
        && !metadata.TryGetProperty("role", out _), "Giữ thông tin đăng ký, không tự gán vai trò từ ứng dụng");
}

await Register("Nữ");
Check(SupabaseService.Client.Auth.CurrentSession == null, "Cho phép đăng ký với giới tính Nữ và yêu cầu đăng nhập riêng");
foreach (var gender in new[] { "Khác", "", "nam", "Female" })
{
    var requestCount = handler.Requests.Count;
    try
    {
        await Register(gender);
        throw new Exception("FAIL: Giới tính ngoài Nam/Nữ phải bị từ chối.");
    }
    catch (ArgumentException)
    {
        Check(handler.Requests.Count == requestCount, $"Từ chối giới tính '{gender}' trước khi gọi Auth");
    }
}

// Phản hồi chỉ có user nhưng không có token không phù hợp luồng Confirm email đã tắt.
handler.ResponseBody = JsonSerializer.Serialize(new { id, email, identities = Array.Empty<object>() });
try
{
    await Register("Nam");
    throw new Exception("FAIL: Phản hồi thiếu phiên không được báo đăng ký thành công.");
}
catch (InvalidOperationException)
{
    Check(SupabaseService.Client.Auth.CurrentSession == null, "Không báo thành công với phản hồi thiếu phiên đăng ký");
}

// Email đã dùng không được điều hướng như đăng ký thành công.
handler.Status = HttpStatusCode.BadRequest;
handler.ResponseBody = """{"code":400,"error_code":"user_already_exists","msg":"User already registered"}""";
try
{
    await Register("Nam");
    throw new Exception("FAIL: Email trùng phải báo lỗi.");
}
catch (GotrueException ex)
{
    Check(AuthenticationService.GetErrorMessage(ex).Contains("Email đã được đăng ký"), "Báo lỗi email đã có tài khoản");
}

handler.ResponseBody = """{"code":400,"error_code":"invalid_credentials","msg":"Invalid login credentials"}""";
try
{
    await AuthenticationService.SignInAsync(email, "wrong-password");
    throw new Exception("FAIL: Sai mật khẩu không được đăng nhập.");
}
catch (GotrueException ex)
{
    Check(AuthenticationService.GetErrorMessage(ex).StartsWith("Email hoặc mật khẩu không chính xác", StringComparison.Ordinal),
        "Giữ xử lý sai email hoặc mật khẩu");
}

// Người dùng phải nhập thông tin ở màn đăng nhập; lúc này mới giữ phiên để truy cập hệ thống.
handler.Status = HttpStatusCode.OK;
handler.ResponseBody = signedInResponse;
var user = await AuthenticationService.SignInAsync(email, "test-password");
Check(user.Id == id && SupabaseService.Client.Auth.CurrentSession?.AccessToken == token,
    "Đăng nhập riêng nhận đúng người dùng và giữ phiên đăng nhập");
checks += await PasswordRecoveryChecks.RunAsync();
Console.WriteLine($"PASS: {checks} kiểm tra Auth. Không gọi Supabase thật.");
return 0;

static Task Register(string gender) => AuthenticationService.RegisterAsync("Nguyễn Văn An", new DateTime(2000, 10, 15),
    gender, "0912345678", email, "test-password");
static string Encode(object value) => Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(value))
    .TrimEnd('=').Replace('+', '-').Replace('/', '_');
void Check(bool condition, string message)
{
    if (!condition) throw new Exception("FAIL: " + message);
    checks++;
    Console.WriteLine("PASS: " + message);
}

sealed class RecordingHandler : HttpMessageHandler
{
    public string ResponseBody { get; set; } = "{}";
    public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
    public HttpStatusCode LogoutStatus { get; set; } = HttpStatusCode.NoContent;
    public List<(HttpMethod Method, string Url, string? Body, string? Authorization)> Requests { get; } = new();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var url = request.RequestUri!.ToString();
        var body = request.Content == null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add((request.Method, url, body, request.Headers.Authorization?.ToString()));
        // Logout thành công trả về 204, giống phản hồi thực tế của Supabase Auth.
        if (request.RequestUri.AbsolutePath.EndsWith("/logout"))
            return new HttpResponseMessage(LogoutStatus)
            {
                Content = new StringContent(ResponseBody, Encoding.UTF8, "application/json"), RequestMessage = request
            };
        return new HttpResponseMessage(Status)
        {
            Content = new StringContent(ResponseBody, Encoding.UTF8, "application/json"), RequestMessage = request
        };
    }
}
