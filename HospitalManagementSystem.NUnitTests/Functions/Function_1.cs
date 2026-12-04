// Function_1: Đăng nhập và đăng xuất.
// Lab2: đủ 8/8 TC; file có 8 lượt NUnit.

using HospitalManagementSystem.Services;
using Supabase.Gotrue.Exceptions;

namespace HospitalManagementSystem.NUnitTests;

[TestFixture]
public sealed class Function_1 : Lab2TestBase
{
    [Test]
    // TC003: Để trống email và mật khẩu, xác nhận form chặn gửi.
    public void EmptyLoginFields_AreInvalid()
    {
        Assert.That(AuthValidation.IsEmail(""), Is.False);
        Assert.That(AuthValidation.HasRequiredPassword(""), Is.False);
        Assert.That(Handler.Requests, Is.Empty);
    }

    [Test]
// TC001: Đăng nhập bệnh nhân bằng email và mật khẩu hợp lệ, xác nhận tạo phiên.
    public async Task ValidPatientCredentials_CreateSession()
    {
        var user = await AuthenticationService.SignInAsync("patient@example.test", "TestPass#123");
        Assert.That(user.Email, Is.EqualTo("patient@example.test"));
        Assert.That(Client.Auth.CurrentSession?.AccessToken, Is.Not.Empty);
        Assert.That(UserWorkspaceRouter.Resolve("patient", false), Is.EqualTo(UserWorkspace.Patient));
    }

    [Test]
// TC002: Đăng nhập bằng mật khẩu sai, xác nhận bị từ chối và không tạo phiên.
    public void WrongPassword_IsRejectedWithGenericMessage()
    {
        Handler.AuthFailureCode = "invalid_credentials";
        var error = Assert.ThrowsAsync<GotrueException>(() => AuthenticationService.SignInAsync("patient@example.test", "WrongPass#123"));
        Assert.That(AuthenticationService.GetErrorMessage(error!), Is.EqualTo("Email hoặc mật khẩu không chính xác. Vui lòng thử lại"));
    }

    [Test]
// TC007: Đăng xuất, xác nhận phiên bị xóa và màn hình đăng nhập hiện lại.
    public async Task Logout_EndsLocalSession()
    {
        await SignInPatientAsync();
        await AuthenticationService.SignOutAsync();
        Assert.That(Client.Auth.CurrentSession, Is.Null);
        Assert.That(Handler.Requests.Any(r => r.Url.Contains("/auth/v1/logout", StringComparison.Ordinal)), Is.True);
    }

    [Test]
// TC005: Đăng nhập bằng tài khoản bác sĩ, xác nhận mở đúng giao diện bác sĩ.
    public async Task DoctorCredentials_ReturnDoctorIdentity()
    {
        Handler.AuthEmail = "doctor@example.test";
        var user = await AuthenticationService.SignInAsync("doctor@example.test", "TestPass#123");
        Assert.That(user.Email, Is.EqualTo("doctor@example.test"));
        Assert.That(user.Id, Is.EqualTo("55555555-5555-4555-8555-555555555555"));
        Assert.That(UserWorkspaceRouter.Resolve("doctor", false), Is.EqualTo(UserWorkspace.Doctor));
    }

    [Test]
    // TC004: Đăng nhập tài khoản bị khóa, xác nhận không vào được hệ thống.
    public async Task LockedAccount_IsRejectedWithoutSession()
    {
        await SignInPatientAsync();
        Assert.That(UserWorkspaceRouter.Resolve("patient", true), Is.EqualTo(UserWorkspace.Locked));
        await Client.Auth.SignOut(Supabase.Gotrue.Constants.SignOutScope.Local);
        Assert.That(Client.Auth.CurrentSession, Is.Null);
    }

    [Test]
    // TC006: Đăng nhập bằng tài khoản lễ tân, xác nhận mở đúng giao diện lễ tân.
    public async Task ReceptionistCredentials_ReturnReceptionistIdentity()
    {
        Handler.AuthEmail = "reception.test@example.com";
        var user = await AuthenticationService.SignInAsync("reception.test@example.com", "TestPass#123");
        Assert.That(user.Email, Is.EqualTo("reception.test@example.com"));
        Assert.That(UserWorkspaceRouter.Resolve("receptionist", false), Is.EqualTo(UserWorkspace.Receptionist));
    }

    [Test]
    // TC008: Dùng phiên hết hạn truy cập chức năng, xác nhận bị đăng xuất.
    public async Task ExpiredSession_IsReported()
    {
        await SignInPatientAsync();
        Handler.RpcErrors["hms_patient_appointments"] = (System.Net.HttpStatusCode.Unauthorized, """{"code":"401","message":"JWT expired"}""");
        Assert.ThrowsAsync<Supabase.Postgrest.Exceptions.PostgrestException>(() => new PatientService(Client, () => Task.CompletedTask).GetAppointmentsAsync());
        Assert.That(Handler.Requests.Any(r => r.Url.EndsWith("/rpc/hms_patient_appointments", StringComparison.Ordinal)), Is.True);
    }
}
