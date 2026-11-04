using Supabase.Gotrue.Exceptions;
using HospitalManagementSystem.Services;

namespace HospitalManagementSystem.NUnitTests;

[TestFixture]
public sealed class LoginTests : Lab2TestBase
{
    [Test]
    // TC01: đăng nhập bằng email và mật khẩu hợp lệ phải trả về đúng người dùng và tạo phiên đăng nhập.
    public async Task TC01_ValidPatientCredentials_CreateSession()
    {
        var user = await AuthenticationService.SignInAsync("patient@example.test", "TestPass#123");

        Assert.That(user.Email, Is.EqualTo("patient@example.test"));
        Assert.That(Client.Auth.CurrentSession?.AccessToken, Is.Not.Empty);
        Assert.That(Handler.Requests.Any(r => r.Url.Contains("/auth/v1/token?grant_type=password")), Is.True);
    }

    [Test]
    // TC02: mật khẩu sai phải bị từ chối, hiển thị lỗi chung và không làm ứng dụng phát sinh lỗi không xử lý.
    public void TC02_WrongPassword_IsRejectedWithoutCrash()
    {
        Handler.AuthFailureCode = "invalid_credentials";

        var error = Assert.ThrowsAsync<GotrueException>(() =>
            AuthenticationService.SignInAsync("patient@example.test", "WrongPass#123"));

        Assert.That(AuthenticationService.GetErrorMessage(error!), Is.EqualTo("Email hoặc mật khẩu không đúng."));
        Assert.That(Handler.Requests.Any(r => r.Url.Contains("/auth/v1/token?grant_type=password")), Is.True);
    }
}
