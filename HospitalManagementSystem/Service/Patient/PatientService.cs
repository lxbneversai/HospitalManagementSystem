using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using HospitalManagementSystem.Models.Patient;
using Supabase.Postgrest.Exceptions;

namespace HospitalManagementSystem.Services;

/// <summary>Tất cả dữ liệu bệnh nhân qua RPC có kiểm tra auth.uid(), vai trò và trạng thái khóa trên server.</summary>
public sealed class PatientService(Supabase.Client client, Func<Task> initialize,
    Func<IPasswordAuthApi>? passwordApiFactory = null)
{
    public static PatientService Default { get; } = new(SupabaseService.Client, SupabaseService.InitializeAsync);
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

    public async Task<PatientProfile> GetProfileAsync() =>
        (await CallAsync<PatientProfile>("hms_patient_ensure_profile")).SingleOrDefault()
        ?? throw new InvalidOperationException("Chưa có hồ sơ bệnh nhân. Vui lòng liên hệ lễ tân.");

    public async Task<PatientProfile> UpdateProfileAsync(string phone, string email, string address)
    {
        phone = AuthValidation.NormalizePhone(phone);
        email = email.Trim(); address = address.Trim();
        if (!AuthValidation.IsPhone(phone)) throw new ArgumentException("Số điện thoại không hợp lệ.");
        if (email.Length > 0 && !AuthValidation.IsEmail(email)) throw new ArgumentException("Email liên hệ không hợp lệ.");
        if (address.Length > 500) throw new ArgumentException("Địa chỉ tối đa 500 ký tự.");
        return (await CallAsync<PatientProfile>("hms_patient_update_profile", new
        { p_phone = phone, p_email = email, p_address = address })).Single();
    }

    public Task<List<PatientDoctor>> GetDoctorsAsync() => CallAsync<PatientDoctor>("hms_patient_doctors");
    public Task<List<PatientDoctorSchedule>> GetDoctorScheduleAsync(Guid doctorId) =>
        CallAsync<PatientDoctorSchedule>("hms_patient_doctor_schedule", new { p_doctor_id = doctorId });
    public static List<PatientDoctor> FilterDoctors(IEnumerable<PatientDoctor> doctors, string? specialty, string? search)
    {
        ArgumentNullException.ThrowIfNull(doctors);
        var query = search?.Trim() ?? "";
        var compare = CultureInfo.GetCultureInfo("vi-VN").CompareInfo;
        return doctors.Where(doctor => (string.IsNullOrWhiteSpace(specialty) || doctor.Specialty == specialty)
            && compare.IndexOf(doctor.FullName, query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0).ToList();
    }

    public Task<List<AvailableSlot>> GetSlotsAsync(Guid doctorId, DateTime date) =>
        CallAsync<AvailableSlot>("hms_patient_available_slots", new
        { p_doctor_id = doctorId, p_date = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) });

    public async Task BookAsync(Guid doctorId, DateTime date, TimeSpan time, string reason)
    {
        if (doctorId == Guid.Empty || date.Date < HospitalClock.Today || date.Date > HospitalClock.Today.AddDays(90))
            throw new ArgumentException("Chọn bác sĩ và ngày khám trong 90 ngày tới.");
        if (reason.Trim().Length > 1000) throw new ArgumentException("Lý do khám tối đa 1000 ký tự.");
        await CallAsync<PatientAppointment>("hms_patient_book", new
        {
            p_doctor_id = doctorId, p_date = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            p_time = time.ToString(@"hh\:mm\:ss"), p_reason = reason.Trim()
        });
    }

    public Task<List<PatientAppointment>> GetAppointmentsAsync() => CallAsync<PatientAppointment>("hms_patient_appointments");
    public async Task CancelAsync(Guid appointmentId, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 1000)
            throw new ArgumentException("Vui lòng nhập lý do hủy, tối đa 1000 ký tự.");
        await CallAsync<PatientAppointment>("hms_patient_cancel", new { p_id = appointmentId, p_reason = reason.Trim() });
    }
    public Task<List<PatientMedicalRecord>> GetRecordsAsync() => CallAsync<PatientMedicalRecord>("hms_patient_records");

    public static List<PatientMedicalRecord> FilterRecordsByDateRange(IEnumerable<PatientMedicalRecord> records, DateTime from, DateTime to)
    {
        ArgumentNullException.ThrowIfNull(records);
        if (from.Date > to.Date) throw new ArgumentException("Ngày kết thúc phải từ ngày bắt đầu trở đi.");
        return records.Where(record => record.Date.Date >= from.Date && record.Date.Date <= to.Date).ToList();
    }

    public async Task ChangePasswordAsync(string currentPassword, string password, string confirmation)
    {
        if (string.IsNullOrEmpty(currentPassword) || string.IsNullOrEmpty(password) || string.IsNullOrEmpty(confirmation))
            throw new ArgumentException("Vui lòng nhập đầy đủ thông tin.");
        if (password.Length < 8) throw new ArgumentException("Mật khẩu phải có tối thiểu 8 ký tự.");
        if (password != confirmation) throw new ArgumentException("Mật khẩu xác nhận không trùng khớp với mật khẩu mới.");
        if (password == currentPassword) throw new ArgumentException("Mật khẩu mới phải khác mật khẩu hiện tại.");
        await initialize();
        var userId = client.Auth.CurrentUser?.Id;
        var email = client.Auth.CurrentUser?.Email;
        if (userId == null || string.IsNullOrEmpty(email)) throw new InvalidOperationException("Vui lòng đăng nhập lại.");
        // Kiểm tra quyền trên server trước. Xác minh mật khẩu cũ bằng API riêng, không thay session chính.
        await GetProfileAsync();
        var api = passwordApiFactory?.Invoke() ?? new SupabasePasswordAuthApi(SupabaseService.CreateRecoveryApi());
        var verified = await api.SignInWithEmailAsync(email, currentPassword);
        if (string.IsNullOrEmpty(verified?.AccessToken))
            throw new InvalidOperationException("Mật khẩu hiện tại không chính xác. Vui lòng kiểm tra lại.");
        try
        {
            if (verified.UserId != userId || client.Auth.CurrentUser?.Id != userId
                || string.IsNullOrEmpty(client.Auth.CurrentSession?.AccessToken))
                throw new InvalidOperationException("Phiên đăng nhập đã thay đổi. Vui lòng đăng nhập lại.");
            // Đổi bằng phiên chính để phiên này tiếp tục được giữ nếu Auth thu hồi các phiên khác.
            var updatedId = await api.UpdatePasswordAsync(client.Auth.CurrentSession.AccessToken, password);
            if (updatedId != userId) throw new InvalidOperationException("Không nhận được xác nhận đổi mật khẩu.");
        }
        finally
        {
            try { await api.SignOutLocalAsync(verified.AccessToken); }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or Supabase.Gotrue.Exceptions.GotrueException) { }
        }
    }
}

public static class PatientErrors
{
    public static string GetMessage(Exception ex)
    {
        if (ex is ArgumentException or InvalidOperationException) return ex.Message;
        if (ex is not PostgrestException database) return AuthenticationService.GetErrorMessage(ex);
        try
        {
            using var json = JsonDocument.Parse(database.Content ?? "{}");
            var code = json.RootElement.TryGetProperty("code", out var c) ? c.GetString() : null;
            if (code == "P0001" && json.RootElement.TryGetProperty("message", out var m)
                && m.GetString() is string message && message.StartsWith("HMS: ", StringComparison.Ordinal))
                return message[5..];
            return code switch
            {
                "23505" => "Thông tin đã được sử dụng hoặc khung giờ vừa có người đặt. Vui lòng tải lại và kiểm tra.",
                "PGRST202" => "Chưa cài chức năng Bệnh nhân trên Supabase. Cần chạy database/003_patient_module.sql.",
                "42501" => "Bạn không có quyền truy cập hoặc tài khoản đang bị khóa.",
                _ => DatabaseErrors.GetMessage(ex)
            };
        }
        catch (JsonException) { return "Không xử lý được phản hồi của hệ thống. Vui lòng thử lại."; }
    }
}
