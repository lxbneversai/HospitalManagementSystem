using System.Net;
using System.Text;
using System.Text.Json;
using HospitalManagementSystem.Services;
using Supabase;
using Supabase.Postgrest.Exceptions;

// HTTP giả lập: chỉ kiểm tra luồng user_accounts, không tạo tài khoản trên Supabase thật.
if (args.Contains("--live"))
{
    try
    {
        await DatabaseDiagnostics.CheckAsync();
        Console.WriteLine("user_accounts: endpoint/cột hợp lệ; chưa xác nhận quyền đọc dòng sau đăng nhập.");
        return 0;
    }
    catch (Exception ex)
    {
        Console.WriteLine("user_accounts: " + DatabaseErrors.GetMessage(ex));
        return 1;
    }
}

const string id = "11111111-1111-4111-8111-111111111111";
using var handler = new RecordingHandler();
using var http = new HttpClient(handler);
var client = new Client("https://database-test.invalid", "sb_publishable_test",
    new SupabaseOptions { HttpClient = http, AutoConnectRealtime = false, AutoRefreshToken = false });
await client.InitializeAsync();
var accounts = new UserAccountService(client, () => Task.CompletedTask);

try
{
    await accounts.GetCurrentAsync();
    throw new Exception("Phải từ chối đọc tài khoản khi chưa đăng nhập.");
}
catch (InvalidOperationException ex)
{
    Check(ex.Message.Contains("đăng nhập") && handler.RequestCount == 0, "Không truy vấn database khi chưa đăng nhập");
}

// Đăng nhập bằng Auth SDK thật với phản hồi HTTP giả lập để kiểm tra token truyền sang Data API.
var claims = new { sub = id, role = "authenticated", exp = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds() };
var token = Encode(new { alg = "HS256", typ = "JWT" }) + "." + Encode(claims) + ".test";
handler.ResponseBody = JsonSerializer.Serialize(new
{
    access_token = token, token_type = "bearer", expires_in = 3600, refresh_token = "test-refresh",
    user = new { id, email = "patient@example.test", aud = "authenticated", role = "authenticated" }
});
await client.Auth.SignIn("patient@example.test", "test-password");
handler.ResponseBody = JsonSerializer.Serialize(new[]
{
    new { id, role = "patient", is_locked = false, created_at = "2026-10-15T02:00:00+00:00" }
});
var account = await accounts.GetCurrentAsync();
Check(account.Id == Guid.Parse(id) && account.Role == "patient" && !account.IsLocked, "Đọc đúng id/role/is_locked");
Check(account.CreatedAt?.UtcDateTime.Hour == 2, "Đọc TIMESTAMPTZ");
Check(handler.Method == HttpMethod.Get && handler.Url!.Contains("/rest/v1/user_accounts")
    && handler.Url.Contains("id=eq." + id), "Chỉ GET user_accounts theo id đang đăng nhập");
Check(handler.Authorization == "Bearer " + token, "Data API phải dùng access token của Auth session");

handler.ResponseBody = JsonSerializer.Serialize(new[] { new { id, role = "doctor", is_locked = true } });
account = await accounts.GetCurrentAsync();
Check(account.Role == "doctor" && account.IsLocked, "Lấy vai trò/trạng thái thật từ database, không gán patient khi đọc");

handler.ResponseBody = "[]";
try
{
    await accounts.GetCurrentAsync();
    throw new Exception("Không có dòng account phải báo lỗi cấu hình/quyền.");
}
catch (InvalidOperationException ex)
{
    Check(ex.Message.Contains("user_accounts"), "Thông báo tài khoản chưa có/không có quyền đọc");
}

handler.Status = HttpStatusCode.Forbidden;
handler.ResponseBody = """{"code":"42501","message":"permission denied","details":"private account data"}""";
try
{
    await accounts.GetCurrentAsync();
    throw new Exception("HTTP 403 không được coi là tài khoản rỗng.");
}
catch (PostgrestException ex)
{
    var message = DatabaseErrors.GetMessage(ex);
    Check(message.Contains("quyền") && !message.Contains("private account data"), "Lỗi RLS rõ ràng, không lộ phản hồi thô");
}
Console.WriteLine("PASS: login required, user_accounts id filter, Auth token, role/lock/timestamp mapping, missing account, RLS errors.");
return 0;

static string Encode(object value) => Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(value))
    .TrimEnd('=').Replace('+', '-').Replace('/', '_');
static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

sealed class RecordingHandler : HttpMessageHandler
{
    public string ResponseBody { get; set; } = "[]";
    public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
    public string? Url { get; private set; }
    public string? Authorization { get; private set; }
    public HttpMethod? Method { get; private set; }
    public int RequestCount { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        RequestCount++;
        Url = request.RequestUri?.ToString();
        Method = request.Method;
        Authorization = request.Headers.Authorization?.ToString();
        return Task.FromResult(new HttpResponseMessage(Status)
        {
            Content = new StringContent(ResponseBody, Encoding.UTF8, "application/json"), RequestMessage = request
        });
    }
}
