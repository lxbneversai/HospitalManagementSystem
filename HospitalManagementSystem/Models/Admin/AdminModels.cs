using System.Text.Json.Serialization;
namespace HospitalManagementSystem.Models.Admin;
public sealed class AdminOverview
{
 [JsonPropertyName("account_count")] public int AccountCount { get; set; }
 [JsonPropertyName("patient_count")] public int PatientCount { get; set; }
 [JsonPropertyName("doctor_count")] public int DoctorCount { get; set; }
 [JsonPropertyName("receptionist_count")] public int ReceptionistCount { get; set; }
 [JsonPropertyName("appointment_count")] public int AppointmentCount { get; set; }
 [JsonPropertyName("pending_count")] public int PendingCount { get; set; }
}
public sealed class AdminAccount
{
 [JsonPropertyName("id")] public Guid Id { get; set; }
 [JsonPropertyName("account_code")] public string? AccountCode { get; set; }
 [JsonPropertyName("email")] public string Email { get; set; } = "";
 [JsonPropertyName("role")] public string Role { get; set; } = "";
 [JsonPropertyName("is_locked")] public bool IsLocked { get; set; }
 [JsonPropertyName("created_at")] public DateTimeOffset? CreatedAt { get; set; }
 [JsonPropertyName("full_name")] public string? FullName { get; set; }
 public string LoginName => string.IsNullOrWhiteSpace(Email) ? Id.ToString("N")[..8] : Email.Split('@')[0];
 public string AccountCodeDisplay => string.IsNullOrWhiteSpace(AccountCode) ? "—" : AccountCode;
 public string RoleLabel => Role switch { "patient" => "Bệnh nhân", "doctor" => "Bác sĩ", "receptionist" => "Lễ tân", "admin" => "Quản trị viên", _ => Role };
 public string StatusLabel => IsLocked ? "Đã khóa" : "Đang hoạt động";
 public string CreatedLabel => CreatedAt?.ToLocalTime().ToString("dd/MM/yyyy HH:mm") ?? "—";
}
public sealed class AdminPatientRoleProfile
{
 [JsonPropertyName("id")] public Guid Id { get; set; }
 [JsonPropertyName("patient_code")] public string? PatientCode { get; set; }
 [JsonPropertyName("full_name")] public string FullName { get; set; } = "";
 [JsonPropertyName("is_linked")] public bool IsLinked { get; set; }
 public string Label => $"{(string.IsNullOrWhiteSpace(PatientCode) ? Id.ToString("D") : PatientCode)} — {FullName}";
}

public sealed class AdminDoctor
{
 [JsonPropertyName("id")] public Guid Id { get; set; }
 [JsonPropertyName("doctor_code")] public string DoctorCode { get; set; } = "";
 [JsonPropertyName("full_name")] public string FullName { get; set; } = "";
 [JsonPropertyName("specialty")] public string Specialty { get; set; } = "";
 [JsonPropertyName("phone")] public string Phone { get; set; } = "";
 [JsonPropertyName("email")] public string? Email { get; set; }
 [JsonPropertyName("user_id")] public Guid? UserId { get; set; }
}

public sealed class AdminDoctorSchedule
{
 [JsonPropertyName("day_of_week")] public int DayOfWeek { get; set; }
 [JsonPropertyName("start_time")] public TimeSpan StartTime { get; set; }
 [JsonPropertyName("end_time")] public TimeSpan EndTime { get; set; }
 public string DayLabel => DayOfWeek switch { 1 => "Thứ Hai", 2 => "Thứ Ba", 3 => "Thứ Tư", 4 => "Thứ Năm", 5 => "Thứ Sáu", 6 => "Thứ Bảy", 7 => "Chủ Nhật", _ => "Không hợp lệ" };
 public string StartLabel => StartTime.ToString(@"hh\:mm");
 public string EndLabel => EndTime.ToString(@"hh\:mm");
}

public sealed class AdminReceptionist
{
 [JsonPropertyName("id")] public Guid Id { get; set; }
 [JsonPropertyName("employee_code")] public string EmployeeCode { get; set; } = "";
 [JsonPropertyName("full_name")] public string FullName { get; set; } = "";
 [JsonPropertyName("phone")] public string Phone { get; set; } = "";
 [JsonPropertyName("email")] public string? Email { get; set; }
 [JsonPropertyName("work_shift")] public string? WorkShift { get; set; }
 [JsonPropertyName("user_id")] public Guid? UserId { get; set; }
}
