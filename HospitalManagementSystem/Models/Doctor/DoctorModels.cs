using System.Text.Json.Serialization;

namespace HospitalManagementSystem.Models.Doctor;

public sealed class DoctorProfile
{
    [JsonPropertyName("id")] public Guid Id { get; set; }
    [JsonPropertyName("doctor_code")] public string DoctorCode { get; set; } = "";
    [JsonPropertyName("full_name")] public string FullName { get; set; } = "";
    [JsonPropertyName("specialty")] public string Specialty { get; set; } = "";
    [JsonPropertyName("phone")] public string Phone { get; set; } = "";
    [JsonPropertyName("email")] public string? Email { get; set; }
}

public sealed class DoctorSchedule
{
    [JsonPropertyName("day_of_week")] public int DayOfWeek { get; set; }
    [JsonPropertyName("start_time")] public TimeSpan StartTime { get; set; }
    [JsonPropertyName("end_time")] public TimeSpan EndTime { get; set; }
    public string Display => $"{new[] { "Chủ nhật", "Thứ hai", "Thứ ba", "Thứ tư", "Thứ năm", "Thứ sáu", "Thứ bảy" }[DayOfWeek]} · {StartTime:hh\\:mm}–{EndTime:hh\\:mm}";
}

public sealed class DoctorAppointment
{
    [JsonPropertyName("id")] public Guid Id { get; set; }
    [JsonPropertyName("patient_id")] public Guid PatientId { get; set; }
    [JsonPropertyName("patient_code")] public string? PatientCode { get; set; }
    [JsonPropertyName("patient_name")] public string PatientName { get; set; } = "";
    [JsonPropertyName("date_of_birth")] public DateTime DateOfBirth { get; set; }
    [JsonPropertyName("gender")] public string Gender { get; set; } = "";
    [JsonPropertyName("phone")] public string Phone { get; set; } = "";
    [JsonPropertyName("email")] public string? Email { get; set; }
    [JsonPropertyName("address")] public string? Address { get; set; }
    [JsonPropertyName("medical_history")] public string? MedicalHistory { get; set; }
    [JsonPropertyName("appointment_date")] public DateTime Date { get; set; }
    [JsonPropertyName("appointment_time")] public TimeSpan Time { get; set; }
    [JsonPropertyName("reason")] public string? Reason { get; set; }
    [JsonPropertyName("status")] public string Status { get; set; } = "";
    [JsonPropertyName("cancellation_reason")] public string? CancellationReason { get; set; }
    public string Code => "LH-" + Id.ToString("N")[..8].ToUpperInvariant();
    public string DateLabel => Date.ToString("dd/MM/yyyy");
    public string TimeLabel => $"{Time:hh\\:mm}–{Time.Add(TimeSpan.FromMinutes(30)):hh\\:mm}";
    public string StatusLabel => Status switch { "pending" => "Chờ xác nhận", "confirmed" => "Đã xác nhận", "cancelled" or "canceled" => "Đã hủy", "completed" => "Đã khám", "rejected" => "Từ chối", _ => Status };
}

public sealed class DoctorPatient
{
    [JsonPropertyName("id")] public Guid Id { get; set; }
    [JsonPropertyName("patient_code")] public string? PatientCode { get; set; }
    [JsonPropertyName("full_name")] public string FullName { get; set; } = "";
    [JsonPropertyName("date_of_birth")] public DateTime DateOfBirth { get; set; }
    [JsonPropertyName("gender")] public string Gender { get; set; } = "";
    [JsonPropertyName("phone")] public string Phone { get; set; } = "";
    [JsonPropertyName("email")] public string? Email { get; set; }
    [JsonPropertyName("address")] public string? Address { get; set; }
    [JsonPropertyName("medical_history")] public string? MedicalHistory { get; set; }
    public string BirthLabel => DateOfBirth.ToString("dd/MM/yyyy");
}

public sealed class DoctorRecord
{
    [JsonPropertyName("id")] public Guid Id { get; set; }
    [JsonPropertyName("appointment_id")] public Guid AppointmentId { get; set; }
    [JsonPropertyName("patient_id")] public Guid PatientId { get; set; }
    [JsonPropertyName("patient_code")] public string? PatientCode { get; set; }
    [JsonPropertyName("patient_name")] public string PatientName { get; set; } = "";
    [JsonPropertyName("appointment_date")] public DateTime Date { get; set; }
    [JsonPropertyName("appointment_time")] public TimeSpan Time { get; set; }
    [JsonPropertyName("diagnosis")] public string? Diagnosis { get; set; }
    [JsonPropertyName("prescription")] public string? Prescription { get; set; }
    [JsonPropertyName("treatment_notes")] public string? TreatmentNotes { get; set; }
    [JsonPropertyName("status")] public string Status { get; set; } = "draft";
    [JsonPropertyName("updated_at")] public DateTimeOffset? UpdatedAt { get; set; }
    public string Code => "BA-" + Id.ToString("N")[..8].ToUpperInvariant();
    public string DateLabel => Date.ToString("dd/MM/yyyy");
    public string StatusLabel => Status == "final" ? "Hoàn tất" : "Bản nháp";
}

public sealed class DoctorRecordCandidate
{
    [JsonPropertyName("appointment_id")] public Guid AppointmentId { get; set; }
    [JsonPropertyName("patient_id")] public Guid PatientId { get; set; }
    [JsonPropertyName("patient_code")] public string? PatientCode { get; set; }
    [JsonPropertyName("patient_name")] public string PatientName { get; set; } = "";
    [JsonPropertyName("appointment_date")] public DateTime Date { get; set; }
    [JsonPropertyName("appointment_time")] public TimeSpan Time { get; set; }
    [JsonPropertyName("reason")] public string? Reason { get; set; }
    public string Display => $"{Date:dd/MM/yyyy} {Time:hh\\:mm} · {PatientName} ({PatientCode})";
}
