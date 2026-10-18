using System;
using System.Text.Json.Serialization;
using HospitalManagementSystem.Models.Patient;

namespace HospitalManagementSystem.Models.Receptionist;

public sealed class ReceptionistProfile
{
    [JsonPropertyName("id")] public Guid Id { get; set; }
    [JsonPropertyName("user_id")] public Guid? UserId { get; set; }
    [JsonPropertyName("employee_code")] public string EmployeeCode { get; set; } = "";
    [JsonPropertyName("full_name")] public string FullName { get; set; } = "";
    [JsonPropertyName("phone")] public string Phone { get; set; } = "";
    [JsonPropertyName("email")] public string? Email { get; set; }
    [JsonPropertyName("work_shift")] public string? WorkShift { get; set; }
}

public sealed class ReceptionistPatient
{
    [JsonPropertyName("id")] public Guid Id { get; set; }
    [JsonPropertyName("user_id")] public Guid? UserId { get; set; }
    [JsonPropertyName("patient_code")] public string? PatientCode { get; set; }
    [JsonPropertyName("full_name")] public string FullName { get; set; } = "";
    [JsonPropertyName("date_of_birth")] public DateTime DateOfBirth { get; set; }
    [JsonPropertyName("gender")] public string Gender { get; set; } = "";
    [JsonPropertyName("phone")] public string Phone { get; set; } = "";
    [JsonPropertyName("email")] public string? Email { get; set; }
    [JsonPropertyName("address")] public string? Address { get; set; }
    [JsonPropertyName("medical_history")] public string? MedicalHistory { get; set; }

    public string CodeDisplay => string.IsNullOrWhiteSpace(PatientCode)
        ? "BN-" + Id.ToString("N")[..8].ToUpperInvariant()
        : PatientCode;

    public string DateOfBirthLabel => DateOfBirth == default
        ? "Chưa cập nhật"
        : DateOfBirth.ToString("dd/MM/yyyy");
}

public sealed class ReceptionistAppointment
{
    [JsonPropertyName("id")] public Guid Id { get; set; }
    [JsonPropertyName("patient_id")] public Guid PatientId { get; set; }
    [JsonPropertyName("patient_code")] public string? PatientCode { get; set; }
    [JsonPropertyName("patient_name")] public string PatientName { get; set; } = "";
    [JsonPropertyName("patient_phone")] public string? PatientPhone { get; set; }
    [JsonPropertyName("doctor_id")] public Guid DoctorId { get; set; }
    [JsonPropertyName("doctor_name")] public string DoctorName { get; set; } = "";
    [JsonPropertyName("specialty")] public string Specialty { get; set; } = "";
    [JsonPropertyName("appointment_date")] public DateTime Date { get; set; }
    [JsonPropertyName("appointment_time")] public TimeSpan Time { get; set; }
    [JsonPropertyName("reason")] public string? Reason { get; set; }
    [JsonPropertyName("status")] public string Status { get; set; } = "";
    [JsonPropertyName("cancellation_reason")] public string? CancellationReason { get; set; }
    [JsonPropertyName("confirmed_by")] public Guid? ConfirmedBy { get; set; }

    public string Code => "LH-" + Id.ToString("N")[..8].ToUpperInvariant();
    public string DateLabel => Date.ToString("dd/MM/yyyy");
    public string TimeLabel => Time.ToString(@"hh\:mm");

    public string StatusLabel => Status switch
    {
        "pending" => "Chờ xác nhận",
        "confirmed" => "Đã xác nhận",
        "cancelled" or "canceled" => "Đã hủy",
        "completed" => "Đã khám",
        "rejected" => "Từ chối",
        _ => Status
    };

    public bool CanConfirm => Status == "pending";

    public bool CanCancel => Status is "pending" or "confirmed"
        && Date.Date.Add(Time) >= HospitalClock.Today;
}