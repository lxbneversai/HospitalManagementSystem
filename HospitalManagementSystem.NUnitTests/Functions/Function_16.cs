// Function_16: Phân quyền theo vai trò.
// Lab2: đủ 5/5 TC; file có 5 lượt NUnit.

using HospitalManagementSystem.Services;

namespace HospitalManagementSystem.NUnitTests;

[TestFixture]
public sealed class Function_16 : Lab2TestBase
{
    [Test]
// TC116: Bác sĩ truy cập chức năng tra cứu hồ sơ bệnh án, xác nhận có quyền phù hợp.
    public async Task ValidDoctorSession_CanCallDoctorModule()
    {
        Handler.RpcResponses["hms_doctor_records"] = "[]";
        await SignInDoctorAsync();
        await new DoctorService(Client, () => Task.CompletedTask).GetRecordsAsync();
        Assert.That(Handler.Requests.Any(r => r.Url.EndsWith("/rpc/hms_doctor_records", StringComparison.Ordinal)), Is.True);
    }

    [Test]
// TC117: Bệnh nhân gọi trực tiếp trang hoặc API quản lý tài khoản nhân viên, xác nhận bị chặn.
    public async Task PatientDeniedAdminRpc_ErrorIsMappedToPermissionMessage()
    {
        await SignInPatientAsync();
        Handler.RpcErrors["hms_admin_accounts"] = (System.Net.HttpStatusCode.Forbidden, """{"code":"42501","message":"permission denied"}""");
        var error = Assert.ThrowsAsync<Supabase.Postgrest.Exceptions.PostgrestException>(() => new AdminService(Client, () => Task.CompletedTask).GetAccountsAsync());
        Assert.That(AdminService.GetMessage(error!), Does.Contain("quyền quản trị"));
    }

    [Test]
// TC118: Dùng phiên hết hạn gọi chức năng, xác nhận yêu cầu không được phép.
    public async Task ExpiredSession_CannotCallProtectedFunction()
    {
        await SignInPatientAsync();
        Handler.RpcErrors["hms_patient_appointments"] = (System.Net.HttpStatusCode.Unauthorized, """{"code":"401","message":"JWT expired"}""");
        Assert.ThrowsAsync<Supabase.Postgrest.Exceptions.PostgrestException>(() => new PatientService(Client, () => Task.CompletedTask).GetAppointmentsAsync());
        Assert.That(Handler.Requests.Any(r => r.Url.EndsWith("/rpc/hms_patient_appointments", StringComparison.Ordinal)), Is.True);
    }

    [Test]
    // TC119: Gửi yêu cầu bằng token không có vai trò hợp lệ, xác nhận bị từ chối.
    public async Task InvalidRoleClaim_IsDeniedByProtectedRpc()
    {
        await SignInPatientAsync();
        Handler.RpcErrors["hms_patient_appointments"] = (System.Net.HttpStatusCode.Forbidden, """{"code":"42501","message":"invalid role claim"}""");
        Assert.ThrowsAsync<Supabase.Postgrest.Exceptions.PostgrestException>(() => new PatientService(Client, () => Task.CompletedTask).GetAppointmentsAsync());
    }

    [Test]
    // TC120: Quản trị viên khóa tài khoản đang đăng nhập; yêu cầu tiếp theo bị từ chối.
    public async Task AccountLockedDuringSession_IsDeniedByProtectedRpc()
    {
        await SignInAdminAsync();
        var lockedUserId = Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb");
        Handler.RpcResponses["hms_admin_set_account_lock"] = """[{"id":"bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb","email":"patient.test@example.com","role":"patient","is_locked":true}]""";
        await new AdminService(Client, () => Task.CompletedTask).SetAccountLockAsync(lockedUserId, true);
        await SignInPatientAsync();
        Handler.RpcErrors["hms_patient_appointments"] = (System.Net.HttpStatusCode.Forbidden, """{"code":"42501","message":"account locked"}""");
        Assert.ThrowsAsync<Supabase.Postgrest.Exceptions.PostgrestException>(() => new PatientService(Client, () => Task.CompletedTask).GetAppointmentsAsync());
        Assert.That(Handler.Requests.Any(r => r.Url.EndsWith("/rpc/hms_admin_set_account_lock", StringComparison.Ordinal)), Is.True);
    }
}
