using System.Text.Json;
using System.Net.Http;
using HospitalManagementSystem.Models.Doctor;
using Supabase.Postgrest.Exceptions;

namespace HospitalManagementSystem.Services;

public sealed class DoctorService(Supabase.Client client, Func<Task> initialize,
    Func<Supabase.Gotrue.Api>? passwordApiFactory = null)
{
    public static DoctorService Default { get; } = new(SupabaseService.Client, SupabaseService.InitializeAsync);
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private async Task<List<T>> CallAsync<T>(string name, object? parameters = null)
    {
        await initialize();
        if (!Guid.TryParse(client.Auth.CurrentUser?.Id, out _))
            throw new InvalidOperationException("Phiên đăng nhập đã hết. Vui lòng đăng xuất rồi đăng nhập lại.");
        var response = await client.Rpc(name, parameters ?? new { });
        return JsonSerializer.Deserialize<List<T>>(response.Content ?? "null", JsonOptions)
            ?? throw new InvalidOperationException("Hệ thống không trả về dữ liệu hợp lệ. Vui lòng thử lại.");
    }

    public Task<List<DoctorProfile>> GetProfileAsync() => CallAsync<DoctorProfile>("hms_doctor_profile");
    public Task<List<DoctorSchedule>> GetScheduleAsync() => CallAsync<DoctorSchedule>("hms_doctor_schedule");
    public Task<List<DoctorAppointment>> GetAppointmentsAsync(string query = "", DateTime? from = null, DateTime? to = null) =>
        CallAsync<DoctorAppointment>("hms_doctor_appointments", new { p_query = query, p_from = from?.ToString("yyyy-MM-dd"), p_to = to?.ToString("yyyy-MM-dd") });
    public Task<List<DoctorPatient>> GetPatientsAsync(string query = "") =>
        CallAsync<DoctorPatient>("hms_doctor_patients", new { p_query = query });
    public async Task UpdatePatientAsync(Guid id, string phone, string? email, string? address) =>
        _ = await CallAsync<DoctorPatient>("hms_doctor_update_patient", new { p_id = id, p_phone = phone, p_email = email, p_address = address });
    public Task<List<DoctorRecord>> GetRecordsAsync(string query = "") =>
        CallAsync<DoctorRecord>("hms_doctor_records", new { p_query = query });
    public Task<List<DoctorRecordCandidate>> GetRecordCandidatesAsync(string query = "") =>
        CallAsync<DoctorRecordCandidate>("hms_doctor_record_candidates", new { p_query = query });
    public async Task SaveRecordAsync(Guid appointmentId, string diagnosis, string? prescription, string? notes, bool finalize) =>
        _ = await CallAsync<DoctorRecord>("hms_doctor_save_record", new { p_appointment_id = appointmentId, p_diagnosis = diagnosis, p_prescription = prescription, p_notes = notes, p_final = finalize });

    public async Task ChangePasswordAsync(string currentPassword, string password, string confirmation)
    {
        if (string.IsNullOrEmpty(currentPassword)) throw new ArgumentException("Vui lòng nhập mật khẩu hiện tại.");
        if (password.Length < 8) throw new ArgumentException("Mật khẩu mới phải có ít nhất 8 ký tự.");
        if (password != confirmation) throw new ArgumentException("Mật khẩu xác nhận không khớp.");
        if (password == currentPassword) throw new ArgumentException("Mật khẩu mới phải khác mật khẩu hiện tại.");
        _ = (await GetProfileAsync()).SingleOrDefault()
            ?? throw new InvalidOperationException("Tài khoản chưa được liên kết hồ sơ bác sĩ.");
        await initialize();
        var userId = client.Auth.CurrentUser?.Id;
        var email = client.Auth.CurrentUser?.Email;
        if (userId == null || string.IsNullOrEmpty(email)) throw new InvalidOperationException("Vui lòng đăng nhập lại.");
        var api = passwordApiFactory?.Invoke() ?? SupabaseService.CreateRecoveryApi();
        var verified = await api.SignInWithEmail(email, currentPassword);
        if (string.IsNullOrEmpty(verified?.AccessToken))
            throw new InvalidOperationException("Không xác minh được tài khoản. Hãy kiểm tra mật khẩu hiện tại.");
        try
        {
            if (verified.User?.Id != userId || client.Auth.CurrentUser?.Id != userId
                || string.IsNullOrEmpty(client.Auth.CurrentSession?.AccessToken))
                throw new InvalidOperationException("Phiên đăng nhập đã thay đổi. Vui lòng đăng nhập lại.");
            var updated = await api.UpdateUser(client.Auth.CurrentSession.AccessToken,
                new Supabase.Gotrue.UserAttributes { Password = password });
            if (updated?.Id != userId) throw new InvalidOperationException("Không nhận được xác nhận đổi mật khẩu.");
        }
        finally
        {
            try { await api.SignOut(verified.AccessToken, Supabase.Gotrue.Constants.SignOutScope.Local); }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or Supabase.Gotrue.Exceptions.GotrueException) { }
        }
    }

    public static string GetMessage(Exception ex)
    {
        if (ex is ArgumentException or InvalidOperationException) return ex.Message;
        if (ex is not PostgrestException database) return AuthenticationService.GetErrorMessage(ex);
        try
        {
            using var json = JsonDocument.Parse(database.Content ?? "{}");
            var code = json.RootElement.TryGetProperty("code", out var c) ? c.GetString() : null;
            if (code == "P0001" && json.RootElement.TryGetProperty("message", out var m)
                && m.GetString() is string message && message.StartsWith("HMS: ", StringComparison.Ordinal)) return message[5..];
            return code switch
            {
                "PGRST202" => "Chưa cài module Bác sĩ trên Supabase. Cần chạy database/004_doctor_module.sql sau 003_patient_module.sql.",
                "42501" => "Bạn không có quyền truy cập hoặc tài khoản đang bị khóa.",
                "23505" => "Thông tin bị trùng. Vui lòng kiểm tra lại.",
                _ => DatabaseErrors.GetMessage(ex)
            };
        }
        catch (JsonException) { return "Không xử lý được phản hồi của hệ thống. Vui lòng thử lại."; }
    }
}
