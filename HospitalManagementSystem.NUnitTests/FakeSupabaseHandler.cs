using System.Net;
using System.Text;
using System.Text.Json;

namespace HospitalManagementSystem.NUnitTests;

/// <summary>Máy chủ HTTP giả để NUnit không gửi yêu cầu tới Supabase thật.</summary>
internal sealed class FakeSupabaseHandler : HttpMessageHandler
{
    public static readonly Guid AppointmentId = Guid.Parse("22222222-2222-4222-8222-222222222222");
    public string? AuthFailureCode { get; set; }
    public bool RegistrationEmailExists { get; set; }
    public bool AppointmentSlotIsFull { get; set; }
    public bool DuplicateAppointment { get; set; }
    public bool DoctorHasNoAssignedAppointments { get; set; }
    public bool AppointmentWasCancelled { get; private set; }
    public string? RpcResponseOverride { get; set; }
    public string AuthEmail { get; set; } = "patient@example.test";
    public List<(string Method, string Url, string? Body)> Requests { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var url = request.RequestUri!.ToString();
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add((request.Method.Method, url, body));

        if (url.Contains("/auth/v1/token?", StringComparison.Ordinal))
        {
            if (AuthFailureCode is not null)
                return Json(HttpStatusCode.BadRequest,
                    $$"""{"code":400,"error_code":"{{AuthFailureCode}}","msg":"Invalid credentials"}""");
            return Json(HttpStatusCode.OK, SessionJson(AuthEmail));
        }

        if (url.EndsWith("/auth/v1/signup", StringComparison.Ordinal))
        {
            if (RegistrationEmailExists)
                return Json(HttpStatusCode.BadRequest,
                    """{"code":400,"error_code":"user_already_exists","msg":"User already registered"}""");
            return Json(HttpStatusCode.OK, SessionJson("new.patient@example.test"));
        }

        if (url.Contains("/auth/v1/logout", StringComparison.Ordinal))
            return new HttpResponseMessage(HttpStatusCode.NoContent) { RequestMessage = request };

        if (url.EndsWith("/rpc/hms_patient_book", StringComparison.Ordinal))
        {
            if (DuplicateAppointment)
                return Json(HttpStatusCode.Conflict,
                    """{"code":"23505","message":"duplicate active appointment"}""");
            if (AppointmentSlotIsFull)
                return Json(HttpStatusCode.BadRequest,
                    """{"code":"P0001","message":"HMS: Khung giờ không còn trống hoặc ngoài lịch làm việc. Vui lòng tải lại khung giờ."}""");
            return Json(HttpStatusCode.OK, RpcResponseOverride ?? """[{"id":"22222222-2222-4222-8222-222222222222","doctor_id":"33333333-3333-4333-8333-333333333333","doctor_name":"Bác sĩ Test","specialty":"Nội tổng quát","appointment_date":"2026-11-05","appointment_time":"09:00:00","reason":"Khám định kỳ","status":"pending","cancellation_reason":null}]""");
        }

        if (url.EndsWith("/rpc/hms_patient_update_profile", StringComparison.Ordinal))
            return Json(HttpStatusCode.OK,
                """[{"id":"44444444-4444-4444-8444-444444444444","user_id":"11111111-1111-4111-8111-111111111111","patient_code":"BN-TEST","full_name":"Bệnh nhân Test","date_of_birth":"2000-01-01","gender":"Nam","phone":"0900000001","email":"patient@example.test","address":"12 Test Street","medical_history":""}]""");

        if (url.EndsWith("/rpc/hms_patient_appointments", StringComparison.Ordinal))
            return Json(HttpStatusCode.OK,
                AppointmentWasCancelled
                    ? """[{"id":"22222222-2222-4222-8222-222222222222","doctor_id":"33333333-3333-4333-8333-333333333333","doctor_name":"Bác sĩ Test","specialty":"Nội tổng quát","appointment_date":"2026-11-05","appointment_time":"09:00:00","reason":"Khám định kỳ","status":"cancelled","cancellation_reason":"Không thể đến"}]"""
                    : """[{"id":"22222222-2222-4222-8222-222222222222","doctor_id":"33333333-3333-4333-8333-333333333333","doctor_name":"Bác sĩ Test","specialty":"Nội tổng quát","appointment_date":"2026-11-05","appointment_time":"09:00:00","reason":"Khám định kỳ","status":"pending","cancellation_reason":null}]""");

        if (url.EndsWith("/rpc/hms_patient_cancel", StringComparison.Ordinal))
        {
            AppointmentWasCancelled = true;
            return Json(HttpStatusCode.OK,
                """[{"id":"22222222-2222-4222-8222-222222222222","doctor_id":"33333333-3333-4333-8333-333333333333","doctor_name":"Bác sĩ Test","specialty":"Nội tổng quát","appointment_date":"2026-11-05","appointment_time":"09:00:00","reason":"Khám định kỳ","status":"cancelled","cancellation_reason":"Không thể đến"}]""");
        }

        if (url.EndsWith("/rpc/hms_doctor_appointments", StringComparison.Ordinal))
        {
            if (DoctorHasNoAssignedAppointments)
                return Json(HttpStatusCode.OK, "[]");
            return Json(HttpStatusCode.OK, RpcResponseOverride ?? """[{"id":"22222222-2222-4222-8222-222222222222","patient_id":"44444444-4444-4444-8444-444444444444","patient_code":"BN-TEST","patient_name":"Bệnh nhân Test","date_of_birth":"2000-01-01","gender":"Nam","phone":"0912345678","email":"patient@example.test","address":"","medical_history":"","appointment_date":"2026-11-05","appointment_time":"09:00:00","reason":"Khám định kỳ","status":"pending","cancellation_reason":null}]""");
        }

        if (url.EndsWith("/rpc/hms_receptionist_appointments", StringComparison.Ordinal))
            return Json(HttpStatusCode.OK, """[{"id":"22222222-2222-4222-8222-222222222222","appointment_date":"2026-11-05","appointment_time":"09:00:00","status":"confirmed","can_cancel":true}]""");

        if (url.EndsWith("/rpc/hms_receptionist_change_appointments", StringComparison.Ordinal))
            return Json(HttpStatusCode.OK, """[{"id":"22222222-2222-4222-8222-222222222222"}]""");

        return Json(HttpStatusCode.NotFound, "{}", request);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string json, HttpRequestMessage? request = null) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json"), RequestMessage = request };

    private static string SessionJson(string email)
    {
        // Danh tính giả có UUID riêng để phân biệt ca đăng nhập bệnh nhân/bác sĩ.
        var id = email == "doctor@example.test"
            ? "55555555-5555-4555-8555-555555555555"
            : "11111111-1111-4111-8111-111111111111";
        var jwt = Encode(new { alg = "HS256", typ = "JWT" }) + "." + Encode(new
        {
            sub = id, role = "authenticated", exp = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds()
        }) + ".test";
        return JsonSerializer.Serialize(new
        {
            access_token = jwt, token_type = "bearer", expires_in = 3600, refresh_token = "test-refresh",
            user = new { id, email, aud = "authenticated", role = "authenticated", email_confirmed_at = "2026-10-15T03:00:00Z" }
        });
    }

    private static string Encode(object value) => Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(value))
        .TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
