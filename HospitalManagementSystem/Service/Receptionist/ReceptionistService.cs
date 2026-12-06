using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using HospitalManagementSystem.Models.Patient;
using HospitalManagementSystem.Models.Receptionist;
using Supabase.Postgrest.Exceptions;

namespace HospitalManagementSystem.Services;

public sealed class ReceptionistService(Supabase.Client client, Func<Task> initialize)
{
    public static ReceptionistService Default { get; } = new(SupabaseService.Client, SupabaseService.InitializeAsync);
    public const int PageSize = 50;
    public const int MaxBatchSize = 100;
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

    public async Task<ReceptionistProfile> GetProfileAsync() =>
        (await CallAsync<ReceptionistProfile>("hms_receptionist_ensure_profile")).Single();

    public async Task<ReceptionistOverview> GetOverviewAsync() =>
        (await CallAsync<ReceptionistOverview>("hms_receptionist_overview")).Single();

    public Task<List<ReceptionistPatient>> GetPatientsAsync() =>
        ReadAllPagesAsync(offset => CallAsync<ReceptionistPatient>("hms_receptionist_patients", new { p_offset = offset }));

    public static List<ReceptionistPatient> FilterPatients(IEnumerable<ReceptionistPatient> patients, string query)
    {
        ArgumentNullException.ThrowIfNull(patients);
        query = query.Trim();
        var compare = CultureInfo.GetCultureInfo("vi-VN").CompareInfo;
        string Normalize(string value) => value.Replace('đ', 'd').Replace('Đ', 'D');
        bool Contains(string? value) => !string.IsNullOrEmpty(value) &&
            compare.IndexOf(Normalize(value), Normalize(query), CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
        bool MatchesPhone(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            var digits = AuthValidation.NormalizePhone(query);
            if (!digits.Any(char.IsAsciiDigit)) return false;
            static string LocalNumber(string phone) => phone.StartsWith("+84", StringComparison.Ordinal) ? "0" + phone[3..] : phone;
            return LocalNumber(AuthValidation.NormalizePhone(value)).Contains(LocalNumber(digits), StringComparison.Ordinal);
        }

        return patients.Where(patient => query.Length == 0 || Contains(patient.FullName) || MatchesPhone(patient.Phone)
            || Contains(patient.CodeDisplay) || patient.Id.ToString().Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    public async Task<ReceptionistPatient> CreatePatientAsync(
        string fullName, DateTime dateOfBirth, string gender,
        string phone, string? email, string? address, string? medicalHistory)
    {
        ValidatePatientInput(ref fullName, dateOfBirth, ref gender, ref phone, ref email, ref address, ref medicalHistory);

        return (await CallAsync<ReceptionistPatient>("hms_receptionist_create_patient", new
        {
            p_full_name = fullName,
            p_date_of_birth = dateOfBirth.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            p_gender = gender,
            p_phone = phone,
            p_email = email,
            p_address = address,
            p_medical_history = medicalHistory
        })).Single();
    }

    public async Task<ReceptionistPatient> UpdatePatientAsync(
        ReceptionistPatient original, string fullName, DateTime dateOfBirth, string gender,
        string phone, string? email, string? address, string? medicalHistory)
    {
        ArgumentNullException.ThrowIfNull(original);
        if (original.Id == Guid.Empty)
            throw new ArgumentException("Không xác định được mã hồ sơ bệnh nhân.");

        ValidatePatientInput(ref fullName, dateOfBirth, ref gender, ref phone, ref email, ref address, ref medicalHistory);

        return (await CallAsync<ReceptionistPatient>("hms_receptionist_update_patient", new
        {
            p_id = original.Id,
            p_full_name = fullName,
            p_date_of_birth = dateOfBirth.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            p_gender = gender,
            p_phone = phone,
            p_email = email,
            p_address = address,
            p_medical_history = medicalHistory,
            p_expected_profile = new
            {
                full_name = original.FullName,
                date_of_birth = original.DateOfBirth == default ? null : original.DateOfBirth.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                gender = original.Gender,
                phone = original.Phone,
                email = original.Email,
                address = original.Address,
                medical_history = original.MedicalHistory
            }
        })).Single();
    }

    public Task<List<ReceptionistAppointment>> GetAppointmentPageAsync(
        string query = "", string doctor = "", string status = "", DateTime? from = null, DateTime? to = null, int offset = 0) =>
        CallAsync<ReceptionistAppointment>("hms_receptionist_appointments", new
        {
            p_query = query,
            p_doctor = doctor,
            p_status = status,
            p_from = from?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            p_to = to?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            p_offset = offset
        });

    public Task<List<ReceptionistAppointment>> GetAppointmentQueueAsync(string status) =>
        ReadAllPagesAsync(offset => GetAppointmentPageAsync(status: status, offset: offset));

    private static async Task<List<T>> ReadAllPagesAsync<T>(Func<int, Task<List<T>>> readPage)
    {
        var items = new List<T>();
        while (true)
        {
            var page = await readPage(items.Count);
            items.AddRange(page.Take(PageSize));
            if (page.Count <= PageSize)
                return items;
        }
    }

    public Task ConfirmAppointmentsAsync(IEnumerable<Guid> appointmentIds) =>
        ChangeAppointmentsAsync(appointmentIds, "confirmed", null);

    public Task CancelAppointmentsAsync(IEnumerable<Guid> appointmentIds, string reason)
    {
        reason = reason.Trim();
        if (reason.Length is 0 or > 1000)
            throw new ArgumentException("Vui lòng nhập lý do hủy lịch khám (tối đa 1000 ký tự).");

        return ChangeAppointmentsAsync(appointmentIds, "cancelled", reason);
    }

    private async Task ChangeAppointmentsAsync(IEnumerable<Guid> appointmentIds, string status, string? reason)
    {
        var ids = appointmentIds.Distinct().ToArray();
        if (ids.Length is 0 or > MaxBatchSize || ids.Contains(Guid.Empty))
            throw new ArgumentException($"Vui lòng chọn từ 1 đến {MaxBatchSize} lịch hẹn hợp lệ.");

        var updated = await CallAsync<ReceptionistAppointment>("hms_receptionist_change_appointments", new
        {
            p_ids = ids,
            p_target = status,
            p_reason = reason
        });
        if (!updated.Select(item => item.Id).ToHashSet().SetEquals(ids))
            throw new InvalidOperationException("Phản hồi cập nhật chưa đầy đủ. Vui lòng làm mới và kiểm tra trạng thái lịch hẹn.");
    }

    private static void ValidatePatientInput(
        ref string fullName, DateTime dateOfBirth, ref string gender,
        ref string phone, ref string? email, ref string? address, ref string? medicalHistory)
    {
        fullName = fullName?.Trim() ?? "";
        gender = gender?.Trim() ?? "";
        phone = AuthValidation.NormalizePhone(phone ?? "");
        email = email?.Trim() ?? "";
        address = address?.Trim() ?? "";
        medicalHistory = medicalHistory?.Trim() ?? "";

        if (string.IsNullOrWhiteSpace(fullName) || fullName.Length > 150)
            throw new ArgumentException("Vui lòng nhập họ và tên bệnh nhân hợp lệ (tối đa 150 ký tự).");
        var today = HospitalClock.Today;
        if (dateOfBirth.Date > today || dateOfBirth.Date < today.AddYears(-130))
            throw new ArgumentException("Ngày sinh không hợp lệ.");
        if (!AuthValidation.IsGender(gender))
            throw new ArgumentException("Vui lòng chọn giới tính.");
        if (!AuthValidation.IsPhone(phone))
            throw new ArgumentException("Số điện thoại không hợp lệ.");
        if (email.Length > 0 && !AuthValidation.IsEmail(email))
            throw new ArgumentException("Địa chỉ email không hợp lệ.");
        if (address.Length > 500)
            throw new ArgumentException("Địa chỉ tối đa 500 ký tự.");
        if (medicalHistory.Length > 1000)
            throw new ArgumentException("Tiền sử bệnh tối đa 1000 ký tự.");
    }
}

public static class ReceptionistErrors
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
                "23505" => "Số điện thoại, email hoặc mã bệnh nhân đã tồn tại trong hệ thống.",
                "PGRST202" when database.Content?.Contains("hms_receptionist_overview", StringComparison.Ordinal) == true
                    => "Chưa cài số liệu tổng quan Lễ tân. Chạy database/015_lab1_role_and_overview_fixes.sql trên Supabase.",
                "PGRST202" => "Kiểm tra đã cài database/005_receptionist_module.sql và database/014_role_workflow_fixes.sql trên Supabase.",
                "42501" => "Bạn không có quyền thực hiện thao tác này hoặc tài khoản đang bị khóa.",
                _ => DatabaseErrors.GetMessage(ex)
            };
        }
        catch (JsonException)
        {
            return "Không xử lý được phản hồi của hệ thống. Vui lòng thử lại.";
        }
    }
}
