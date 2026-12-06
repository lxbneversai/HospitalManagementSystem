using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using HospitalManagementSystem.Models.Admin;
using Supabase.Postgrest.Exceptions;
namespace HospitalManagementSystem.Services;
public sealed class AdminService(Supabase.Client client, Func<Task> initialize, HttpClient? functionHttp = null)
{
 public static AdminService Default { get; } = new(SupabaseService.Client, SupabaseService.InitializeAsync);
 private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
 private static readonly HttpClient DefaultFunctionHttp = new();
 private HttpClient FunctionHttp => functionHttp ?? DefaultFunctionHttp;
 private async Task<List<T>> CallAsync<T>(string name, object? parameters = null)
 {
  await initialize();
  if (!Guid.TryParse(client.Auth.CurrentUser?.Id, out _)) throw new InvalidOperationException("Phiên đăng nhập đã hết. Vui lòng đăng nhập lại.");
  var response = await client.Rpc(name, parameters ?? new { });
  return JsonSerializer.Deserialize<List<T>>(response.Content ?? "null", JsonOptions) ?? throw new InvalidOperationException("Hệ thống không trả về dữ liệu hợp lệ.");
 }
 public async Task<AdminOverview> GetOverviewAsync() => (await CallAsync<AdminOverview>("hms_admin_overview")).Single();
 public Task<List<AdminAccount>> GetAccountsAsync(string query = "") => CallAsync<AdminAccount>("hms_admin_accounts", new { p_query = query?.Trim() ?? "" });
 public Guid? CurrentUserId => Guid.TryParse(client.Auth.CurrentUser?.Id, out var id) ? id : null;

 public async Task CreateStaffAccountAsync(StaffAccountCreation request)
 {
  ArgumentNullException.ThrowIfNull(request);
  await initialize();
  var token = client.Auth.CurrentSession?.AccessToken;
  if (string.IsNullOrWhiteSpace(token)) throw new InvalidOperationException("Phiên đăng nhập đã hết. Vui lòng đăng nhập lại.");
  string email = request.Email.Trim();
  string fullName = request.FullName.Trim();
  string phone = AuthValidation.NormalizePhone(request.Phone.Trim());
  string specialty = request.Specialty.Trim();
  string workShift = request.WorkShift.Trim();
  if (!AuthValidation.IsEmail(email)) throw new ArgumentException("Vui lòng nhập địa chỉ email hợp lệ.");
  if (request.Password.Length < 8 || request.Password.Length > 72) throw new ArgumentException("Mật khẩu phải có từ 8 đến 72 ký tự.");
  if (request.Role is not ("doctor" or "receptionist" or "patient")) throw new ArgumentException("Chọn vai trò Bác sĩ, Lễ tân hoặc Bệnh nhân.");
  if (fullName.Length is < 2 or > 150) throw new ArgumentException("Nhập họ tên từ 2 đến 150 ký tự.");
  if (!AuthValidation.IsPhone(phone)) throw new ArgumentException("Số điện thoại không hợp lệ.");

  string payload;
  if (request.Role == "patient")
  {
   var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)); // Ngày hiện tại ở Việt Nam.
   if (request.DateOfBirth is not { } dateOfBirth || dateOfBirth > today || dateOfBirth < today.AddYears(-130))
    throw new ArgumentException("Ngày sinh phải hợp lệ, không ở tương lai và cách ngày hiện tại tối đa 130 năm.");
   if (!AuthValidation.IsGender(request.Gender)) throw new ArgumentException("Vui lòng chọn giới tính.");
   payload = JsonSerializer.Serialize(new
   {
    email, password = request.Password, role = request.Role, full_name = fullName,
    phone, date_of_birth = dateOfBirth, gender = request.Gender
   });
  }
  else
  {
   if (request.Role == "doctor" && specialty.Length is < 2 or > 120) throw new ArgumentException("Nhập chuyên khoa từ 2 đến 120 ký tự.");
   if (workShift.Length > 100) throw new ArgumentException("Ca làm việc tối đa 100 ký tự.");
   payload = JsonSerializer.Serialize(new
   {
    email, password = request.Password, role = request.Role, full_name = fullName,
    phone, specialty, work_shift = workShift
   });
  }

  using var httpRequest = new HttpRequestMessage(HttpMethod.Post, SupabaseService.FunctionsUrl + "/admin-create-user");
  httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
  httpRequest.Headers.Add("apikey", SupabaseService.ClientPublishableKey);
  httpRequest.Content = new StringContent(payload, System.Text.Encoding.UTF8, "application/json");
  using var response = await FunctionHttp.SendAsync(httpRequest);
  JsonDocument body;
  try { body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()); }
  catch (JsonException) { throw new InvalidOperationException("Dịch vụ tạo tài khoản chưa được triển khai hoặc trả về dữ liệu không hợp lệ."); }
  using (body)
  {
  if (response.IsSuccessStatusCode) return;
  var message = body.RootElement.TryGetProperty("error", out var error) ? error.GetString() : null;
  throw new InvalidOperationException(string.IsNullOrWhiteSpace(message)
   ? "Không tạo được tài khoản. Vui lòng tải lại danh sách trước khi thử lại."
   : message);
  }
 }

 public async Task<AdminAccount> SetAccountRoleAsync(Guid id, string role)
 {
  ValidateAccountTarget(id);
  if (role is not ("patient" or "doctor" or "receptionist" or "admin"))
   throw new ArgumentException("Vai trò không hợp lệ.");
  return (await CallAsync<AdminAccount>("hms_admin_set_account_role", new { p_id = id, p_role = role })).Single();
 }

 public async Task<AdminAccount> SetAccountLockAsync(Guid id, bool isLocked)
 {
  ValidateAccountTarget(id);
  return (await CallAsync<AdminAccount>("hms_admin_set_account_lock", new { p_id = id, p_is_locked = isLocked })).Single();
 }

 public Task<List<AdminPatientRoleProfile>> GetPatientRoleProfilesAsync(Guid accountId)
 {
  ValidateAccountTarget(accountId);
  return CallAsync<AdminPatientRoleProfile>("hms_admin_patient_role_profiles", new { p_id = accountId });
 }

 public async Task<AdminAccount> AssignPatientRoleAsync(Guid accountId, Guid profileId)
 {
  ValidateAccountTarget(accountId);
  if (profileId == Guid.Empty) throw new ArgumentException("Vui lòng chọn hồ sơ bệnh nhân.");
  return (await CallAsync<AdminAccount>("hms_admin_assign_patient_role",
   new { p_id = accountId, p_profile_id = profileId })).Single();
 }

 public async Task<AdminAccount> AssignStaffRoleAsync(StaffRoleAssignment request)
 {
  ArgumentNullException.ThrowIfNull(request);
  ValidateAccountTarget(request.AccountId);
  if (request.Role is not ("doctor" or "receptionist"))
   throw new ArgumentException("Chọn vai trò Bác sĩ hoặc Lễ tân.");
  if (request.ProfileId == Guid.Empty) throw new ArgumentException("Vui lòng chọn hồ sơ nhân viên.");
  string name = request.FullName.Trim();
  string phone = AuthValidation.NormalizePhone(request.Phone);
  string specialty = request.Specialty.Trim();
  string shift = request.WorkShift.Trim();
  if (request.ProfileId is null)
  {
   if (name.Length is < 2 or > 150)
    throw new ArgumentException("Nhập họ tên từ 2 đến 150 ký tự.");
   if (!AuthValidation.IsPhone(phone)) throw new ArgumentException("Số điện thoại không hợp lệ.");
   if (request.Role == "doctor" && (specialty.Length is < 2 or > 120))
    throw new ArgumentException("Nhập chuyên khoa từ 2 đến 120 ký tự.");
   if (shift.Length > 100) throw new ArgumentException("Ca làm việc tối đa 100 ký tự.");
  }
  return (await CallAsync<AdminAccount>("hms_admin_assign_staff_role", new
  {
   p_id = request.AccountId, p_role = request.Role, p_profile_id = request.ProfileId,
   p_code = request.Code?.Trim() ?? "", p_full_name = name, p_phone = phone, p_specialty = specialty, p_work_shift = shift
  })).Single();
 }

 private void ValidateAccountTarget(Guid id)
 {
  if (id == Guid.Empty) throw new ArgumentException("Không xác định được tài khoản.");
  if (id == CurrentUserId)
   throw new InvalidOperationException("Không thể khóa hoặc hạ quyền admin cuối cùng.");
 }
 public async Task UpdateAccountAsync(Guid id, string role, bool isLocked)
 {
  if (id == Guid.Empty) throw new ArgumentException("Không xác định được tài khoản.");
  if (role is not ("patient" or "doctor" or "receptionist" or "admin")) throw new ArgumentException("Vai trò không hợp lệ.");
  await CallAsync<AdminAccount>("hms_admin_update_account", new { p_id=id,p_role=role,p_is_locked=isLocked });
 }
 public Task<List<AdminDoctor>> GetDoctorsAsync(string query="",string specialty="") => CallAsync<AdminDoctor>("hms_admin_doctors",new{p_query=query?.Trim()??"",p_specialty=specialty??""});
 public Task<List<AdminDoctorSchedule>> GetDoctorSchedulesAsync(Guid doctorId)
 {
  if (doctorId == Guid.Empty) throw new ArgumentException("Không xác định được bác sĩ.");
  return CallAsync<AdminDoctorSchedule>("hms_admin_doctor_schedules", new { p_doctor_id = doctorId });
 }
 public async Task SaveDoctorSchedulesAsync(Guid doctorId, IEnumerable<AdminDoctorSchedule> schedules)
 {
  if (doctorId == Guid.Empty) throw new ArgumentException("Không xác định được bác sĩ.");
  var items = schedules?.ToList() ?? throw new ArgumentNullException(nameof(schedules));
  if (items.Count > 21 || items.Any(s => s.DayOfWeek is < 1 or > 7 || s.StartTime < TimeSpan.Zero || s.EndTime > TimeSpan.FromDays(1) || s.EndTime <= s.StartTime))
   throw new ArgumentException("Mỗi khung giờ cần có ngày hợp lệ và giờ kết thúc sau giờ bắt đầu.");
  foreach (var day in items.GroupBy(s => s.DayOfWeek))
  {
   var ordered = day.OrderBy(s => s.StartTime).ToList();
   for (int i = 1; i < ordered.Count; i++)
    if (ordered[i].StartTime < ordered[i - 1].EndTime)
     throw new ArgumentException("Các khung giờ trong cùng ngày không được chồng lấn.");
  }
  await initialize();
  if (!Guid.TryParse(client.Auth.CurrentUser?.Id, out _)) throw new InvalidOperationException("Phiên đăng nhập đã hết. Vui lòng đăng nhập lại.");
  await client.Rpc("hms_admin_save_doctor_schedules", new
  {
   p_doctor_id = doctorId,
   p_schedules = items.Select(s => new
   {
    day_of_week = s.DayOfWeek,
    start_time = s.StartTime.ToString(@"hh\:mm\:ss"),
    end_time = s.EndTime.ToString(@"hh\:mm\:ss")
   }).ToArray()
  });
 }
 public async Task SaveDoctorAsync(Guid? id,string code,string name,string specialty,string phone,string? email)
 {
  code=code?.Trim()??"";name=name?.Trim()??"";specialty=specialty?.Trim()??"";phone=AuthValidation.NormalizePhone(phone??"");email=email?.Trim()??"";
  if(name.Length is <2 or >150||specialty.Length is <2 or >120)throw new ArgumentException("Vui lòng nhập họ tên và chuyên khoa hợp lệ.");
  if(!AuthValidation.IsPhone(phone))throw new ArgumentException("Số điện thoại không hợp lệ.");if(email.Length>0&&!AuthValidation.IsEmail(email))throw new ArgumentException("Email không hợp lệ.");
  await CallAsync<AdminDoctor>("hms_admin_save_doctor",new{p_id=id,p_code=code,p_full_name=name,p_specialty=specialty,p_phone=phone,p_email=string.IsNullOrEmpty(email)?null:email});
 }
 public async Task DeleteDoctorAsync(Guid id)=>_ = await CallAsync<AdminDoctor>("hms_admin_delete_doctor",new{p_id=id});
 public Task<List<AdminReceptionist>> GetReceptionistsAsync(string query="") => CallAsync<AdminReceptionist>("hms_admin_receptionists",new{p_query=query?.Trim()??""});
 public async Task SaveReceptionistAsync(Guid? id,string code,string name,string phone,string? email,string? shift)
 {
  code=code?.Trim()??"";name=name?.Trim()??"";phone=AuthValidation.NormalizePhone(phone??"");email=email?.Trim()??"";shift=shift?.Trim()??"";
  if(name.Length is <2 or >150)throw new ArgumentException("Vui lòng nhập họ tên hợp lệ.");
  if(!AuthValidation.IsPhone(phone))throw new ArgumentException("Số điện thoại không hợp lệ.");if(email.Length>0&&!AuthValidation.IsEmail(email))throw new ArgumentException("Email không hợp lệ.");if(shift.Length>100)throw new ArgumentException("Ca làm việc tối đa 100 ký tự.");
  await CallAsync<AdminReceptionist>("hms_admin_save_receptionist",new{p_id=id,p_code=code,p_full_name=name,p_phone=phone,p_email=string.IsNullOrEmpty(email)?null:email,p_work_shift=string.IsNullOrEmpty(shift)?null:shift});
 }
 public async Task DeleteReceptionistAsync(Guid id)=>_ = await CallAsync<AdminReceptionist>("hms_admin_delete_receptionist",new{p_id=id});
 public static string GetMessage(Exception ex)
 {
  if(ex is ArgumentException or InvalidOperationException)return ex.Message;if(ex is not PostgrestException db)return AuthenticationService.GetErrorMessage(ex);
  try{using var json=JsonDocument.Parse(db.Content??"{}");var code=json.RootElement.TryGetProperty("code",out var c)?c.GetString():null;
   if(code=="P0001"&&json.RootElement.TryGetProperty("message",out var m)&&m.GetString() is string msg&&msg.StartsWith("HMS: ",StringComparison.Ordinal))return msg[5..];
   return code switch
   {
    "PGRST202" when db.Content?.Contains("hms_admin_patient_role_profiles", StringComparison.Ordinal) == true
        || db.Content?.Contains("hms_admin_assign_patient_role", StringComparison.Ordinal) == true
        => "Chưa cài tính năng liên kết hồ sơ bệnh nhân. Chạy database/015_lab1_role_and_overview_fixes.sql trên Supabase.",
    "42702" => "Hàm phân quyền trên Supabase cần cập nhật. Chạy database/007_admin_account_permissions.sql.",
    "PGRST202" => "Chưa cài đủ hàm Admin trên Supabase. Kiểm tra các script database/005, 007, 008 và 011.",
    "42501" => "Tài khoản không có quyền quản trị hoặc đang bị khóa.",
    "23505" => "Số điện thoại hoặc email đã tồn tại.",
    _ => DatabaseErrors.GetMessage(ex)
   };
  }catch(JsonException){return"Không xử lý được phản hồi của hệ thống. Vui lòng thử lại.";}
 }
}
