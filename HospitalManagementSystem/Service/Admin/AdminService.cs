using System.Text.Json;
using HospitalManagementSystem.Models.Admin;
using Supabase.Postgrest.Exceptions;
namespace HospitalManagementSystem.Services;
public sealed class AdminService(Supabase.Client client, Func<Task> initialize)
{
 public static AdminService Default { get; } = new(SupabaseService.Client, SupabaseService.InitializeAsync);
 private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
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

 public async Task<AdminAccount> AssignStaffRoleAsync(StaffRoleAssignment request)
 {
  ArgumentNullException.ThrowIfNull(request);
  ValidateAccountTarget(request.AccountId);
  if (request.Role is not ("doctor" or "receptionist"))
   throw new ArgumentException("Chọn vai trò Bác sĩ hoặc Lễ tân.");
  if (request.ProfileId == Guid.Empty) throw new ArgumentException("Vui lòng chọn hồ sơ nhân viên.");
  string code = request.Code.Trim();
  string name = request.FullName.Trim();
  string phone = AuthValidation.NormalizePhone(request.Phone);
  string specialty = request.Specialty.Trim();
  string shift = request.WorkShift.Trim();
  if (request.ProfileId is null)
  {
   if (code.Length is < 2 or > 30 || name.Length is < 2 or > 150)
    throw new ArgumentException("Nhập mã nhân viên từ 2 đến 30 ký tự và họ tên từ 2 đến 150 ký tự.");
   if (!AuthValidation.IsPhone(phone)) throw new ArgumentException("Số điện thoại không hợp lệ.");
   if (request.Role == "doctor" && (specialty.Length is < 2 or > 120))
    throw new ArgumentException("Nhập chuyên khoa từ 2 đến 120 ký tự.");
   if (shift.Length > 100) throw new ArgumentException("Ca làm việc tối đa 100 ký tự.");
  }
  return (await CallAsync<AdminAccount>("hms_admin_assign_staff_role", new
  {
   p_id = request.AccountId, p_role = request.Role, p_profile_id = request.ProfileId,
   p_code = code, p_full_name = name, p_phone = phone, p_specialty = specialty, p_work_shift = shift
  })).Single();
 }

 private void ValidateAccountTarget(Guid id)
 {
  if (id == Guid.Empty) throw new ArgumentException("Không xác định được tài khoản.");
  if (id == CurrentUserId)
   throw new InvalidOperationException("Không thể thay đổi vai trò hoặc khóa tài khoản admin đang đăng nhập.");
 }
 public async Task UpdateAccountAsync(Guid id, string role, bool isLocked)
 {
  if (id == Guid.Empty) throw new ArgumentException("Không xác định được tài khoản.");
  if (role is not ("patient" or "doctor" or "receptionist" or "admin")) throw new ArgumentException("Vai trò không hợp lệ.");
  await CallAsync<AdminAccount>("hms_admin_update_account", new { p_id=id,p_role=role,p_is_locked=isLocked });
 }
 public Task<List<AdminDoctor>> GetDoctorsAsync(string query="",string specialty="") => CallAsync<AdminDoctor>("hms_admin_doctors",new{p_query=query?.Trim()??"",p_specialty=specialty??""});
 public async Task SaveDoctorAsync(Guid? id,string code,string name,string specialty,string phone,string? email)
 {
  code=code?.Trim()??"";name=name?.Trim()??"";specialty=specialty?.Trim()??"";phone=AuthValidation.NormalizePhone(phone??"");email=email?.Trim()??"";
  if(code.Length is <2 or >30||name.Length is <2 or >150||specialty.Length is <2 or >120)throw new ArgumentException("Vui lòng nhập mã, họ tên và chuyên khoa hợp lệ.");
  if(!AuthValidation.IsPhone(phone))throw new ArgumentException("Số điện thoại không hợp lệ.");if(email.Length>0&&!AuthValidation.IsEmail(email))throw new ArgumentException("Email không hợp lệ.");
  await CallAsync<AdminDoctor>("hms_admin_save_doctor",new{p_id=id,p_code=code,p_full_name=name,p_specialty=specialty,p_phone=phone,p_email=string.IsNullOrEmpty(email)?null:email});
 }
 public async Task DeleteDoctorAsync(Guid id)=>_ = await CallAsync<AdminDoctor>("hms_admin_delete_doctor",new{p_id=id});
 public Task<List<AdminReceptionist>> GetReceptionistsAsync(string query="") => CallAsync<AdminReceptionist>("hms_admin_receptionists",new{p_query=query?.Trim()??""});
 public async Task SaveReceptionistAsync(Guid? id,string code,string name,string phone,string? email,string? shift)
 {
  code=code?.Trim()??"";name=name?.Trim()??"";phone=AuthValidation.NormalizePhone(phone??"");email=email?.Trim()??"";shift=shift?.Trim()??"";
  if(code.Length is <2 or >30||name.Length is <2 or >150)throw new ArgumentException("Vui lòng nhập mã nhân viên và họ tên hợp lệ.");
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
    "42702" => "Hàm phân quyền trên Supabase cần cập nhật. Chạy database/007_admin_account_permissions.sql.",
    "PGRST202" => "Chưa cài đủ hàm Admin trên Supabase. Kiểm tra các script database/005, 007 và 008.",
    "42501" => "Tài khoản không có quyền quản trị hoặc đang bị khóa.",
    "23505" => "Mã, số điện thoại hoặc email đã tồn tại.",
    _ => DatabaseErrors.GetMessage(ex)
   };
  }catch(JsonException){return"Không xử lý được phản hồi của hệ thống. Vui lòng thử lại.";}
 }
}
