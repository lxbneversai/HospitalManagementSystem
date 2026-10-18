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

    public async Task<ReceptionistProfile> GetProfileAsync()
    {
        try
        {
            var profile = (await CallAsync<ReceptionistProfile>("hms_receptionist_ensure_profile")).SingleOrDefault();
            if (profile is not null) return profile;
        }
        catch (PostgrestException ex) when (ex.Content?.Contains("PGRST202") == true)
        {
            // Nếu chưa chạy script SQL RPC trên Supabase, trả về hồ sơ mặc định để UI vẫn hiển thị được
        }

        return new ReceptionistProfile
        {
            FullName = "Nhân viên lễ tân",
            EmployeeCode = "LT-001",
            Email = client.Auth.CurrentUser?.Email
        };
    }

    public async Task<List<ReceptionistPatient>> GetPatientsAsync()
    {
        try
        {
            return await CallAsync<ReceptionistPatient>("hms_receptionist_patients");
        }
        catch (PostgrestException ex) when (ex.Content?.Contains("PGRST202") == true)
        {
            return [];
        }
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
        Guid patientId, string fullName, DateTime dateOfBirth, string gender,
        string phone, string? email, string? address, string? medicalHistory)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Không xác định được mã hồ sơ bệnh nhân.");

        ValidatePatientInput(ref fullName, dateOfBirth, ref gender, ref phone, ref email, ref address, ref medicalHistory);

        return (await CallAsync<ReceptionistPatient>("hms_receptionist_update_patient", new
        {
            p_id = patientId,
            p_full_name = fullName,
            p_date_of_birth = dateOfBirth.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            p_gender = gender,
            p_phone = phone,
            p_email = email,
            p_address = address,
            p_medical_history = medicalHistory
        })).Single();
    }

    public async Task<List<ReceptionistAppointment>> GetAppointmentsAsync()
    {
        try
        {
            return await CallAsync<ReceptionistAppointment>("hms_receptionist_appointments");
        }
        catch (PostgrestException ex) when (ex.Content?.Contains("PGRST202") == true)
        {
            return [];
        }
    }

    public async Task ConfirmAppointmentAsync(Guid appointmentId)
    {
        if (appointmentId == Guid.Empty)
            throw new ArgumentException("Mã lịch hẹn không hợp lệ.");

        await CallAsync<ReceptionistAppointment>("hms_receptionist_confirm_appointment", new
        {
            p_id = appointmentId
        });
    }

    public async Task CancelAppointmentAsync(Guid appointmentId, string reason)
    {
        if (appointmentId == Guid.Empty)
            throw new ArgumentException("Mã lịch hẹn không hợp lệ.");

        reason = reason?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 1000)
            throw new ArgumentException("Vui lòng nhập lý do hủy lịch khám (tối đa 1000 ký tự).");

        await CallAsync<ReceptionistAppointment>("hms_receptionist_cancel_appointment", new
        {
            p_id = appointmentId,
            p_reason = reason
        });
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
        if (dateOfBirth.Date > HospitalClock.Today || dateOfBirth.Year < 1900)
            throw new ArgumentException("Ngày sinh không hợp lệ.");
        if (string.IsNullOrWhiteSpace(gender))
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
                "PGRST202" => "Chưa cài đặt RPC Lễ tân trên Supabase (cần chạy file SQL module Lễ tân).",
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