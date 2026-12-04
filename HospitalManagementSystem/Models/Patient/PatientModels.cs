using System.Text.Json.Serialization;

namespace HospitalManagementSystem.Models.Patient;

public sealed class PatientProfile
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
}

public sealed class PatientDoctor
{
    [JsonPropertyName("id")] public Guid Id { get; set; }
    [JsonPropertyName("full_name")] public string FullName { get; set; } = "";
    [JsonPropertyName("specialty")] public string Specialty { get; set; } = "";
    public string DisplayName => $"{FullName} — {Specialty}";
}

public sealed class PatientDoctorSchedule
{
    [JsonPropertyName("day_of_week")] public int DayOfWeek { get; set; }
    [JsonPropertyName("start_time")] public TimeSpan StartTime { get; set; }
    [JsonPropertyName("end_time")] public TimeSpan EndTime { get; set; }
    public string DayLabel => DayOfWeek switch
    {
        1 => "Thứ Hai", 2 => "Thứ Ba", 3 => "Thứ Tư", 4 => "Thứ Năm",
        5 => "Thứ Sáu", 6 => "Thứ Bảy", 7 => "Chủ Nhật", _ => "Không xác định"
    };
    public string TimeLabel => $"{StartTime:hh\\:mm}–{EndTime:hh\\:mm}";
}

public sealed class AvailableSlot
{
    [JsonPropertyName("slot_time")] public TimeSpan Time { get; set; }
    public string Label => $"{Time:hh\\:mm}–{Time.Add(TimeSpan.FromMinutes(30)):hh\\:mm}";
}

public sealed class PatientAppointment
{
    [JsonPropertyName("id")] public Guid Id { get; set; }
    [JsonPropertyName("doctor_id")] public Guid DoctorId { get; set; }
    [JsonPropertyName("doctor_name")] public string DoctorName { get; set; } = "";
    [JsonPropertyName("specialty")] public string Specialty { get; set; } = "";
    [JsonPropertyName("appointment_date")] public DateTime Date { get; set; }
    [JsonPropertyName("appointment_time")] public TimeSpan Time { get; set; }
    [JsonPropertyName("reason")] public string? Reason { get; set; }
    [JsonPropertyName("status")] public string Status { get; set; } = "";
    [JsonPropertyName("cancellation_reason")] public string? CancellationReason { get; set; }
    public string Code => "LH-" + Id.ToString("N")[..8].ToUpperInvariant();
    public string DateLabel => Date.ToString("dd/MM/yyyy");
    public string TimeLabel => Time.ToString(@"hh\:mm");
    public string StatusLabel => Status switch
    {
        "pending" => "Chờ xác nhận", "confirmed" => "Đã xác nhận",
        "cancelled" or "canceled" => "Đã hủy", "completed" => "Đã khám",
        "rejected" => "Từ chối", _ => Status
    };
    public bool CanCancel => Status is "pending" or "confirmed"
        && Date.Date.Add(Time) > HospitalClock.Now;
}

public sealed class PatientMedicalRecord
{
    [JsonPropertyName("id")] public Guid Id { get; set; }
    [JsonPropertyName("appointment_id")] public Guid AppointmentId { get; set; }
    [JsonPropertyName("doctor_name")] public string DoctorName { get; set; } = "";
    [JsonPropertyName("specialty")] public string Specialty { get; set; } = "";
    [JsonPropertyName("appointment_date")] public DateTime Date { get; set; }
    [JsonPropertyName("diagnosis")] public string? Diagnosis { get; set; }
    [JsonPropertyName("prescription")] public string? Prescription { get; set; }
    [JsonPropertyName("treatment_notes")] public string? TreatmentNotes { get; set; }
    public string Code => "BA-" + Id.ToString("N")[..8].ToUpperInvariant();
    public string DateLabel => Date.ToString("dd/MM/yyyy");
}

/// <summary>Ngày khám luôn theo giờ Việt Nam, kể cả khi máy người dùng ở múi giờ khác.</summary>
public static class HospitalClock
{
    public static DateTime Now => DateTime.UtcNow.AddHours(7);
    public static DateTime Today => Now.Date;
}
