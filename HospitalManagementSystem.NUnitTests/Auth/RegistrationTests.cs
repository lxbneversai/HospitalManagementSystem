using Supabase.Gotrue.Exceptions;
using HospitalManagementSystem.Services;

namespace HospitalManagementSystem.NUnitTests;

[TestFixture]
public sealed class RegistrationTests : Lab2TestBase
{
    [Test]
    // TC03: email mới đăng ký được; sau đăng ký, phiên tạm do Supabase tạo phải được đóng.
    public async Task TC03_NewEmail_CreatesAccountAndEndsTemporarySession()
    {
        await AuthenticationService.RegisterAsync("Bệnh nhân Test", new DateTime(2000, 1, 1), "Nam",
            "0912345678", "new.patient@example.test", "TestPass#123");

        var signup = Handler.Requests.Single(r => r.Url.EndsWith("/auth/v1/signup", StringComparison.Ordinal));
        Assert.That(signup.Method, Is.EqualTo("POST"));
        Assert.That(signup.Body, Does.Contain("new.patient@example.test"));
        Assert.That(Handler.Requests.Any(r => r.Url.Contains("/auth/v1/logout?scope=local")), Is.True);
        Assert.That(Client.Auth.CurrentSession, Is.Null);
    }

    [Test]
    // TC04: email đã tồn tại phải bị từ chối và không được báo đăng ký thành công.
    public void TC04_ExistingEmail_IsRejectedWithoutChangingExistingAccount()
    {
        Handler.RegistrationEmailExists = true;

        var error = Assert.ThrowsAsync<GotrueException>(() =>
            AuthenticationService.RegisterAsync("Bệnh nhân Test", new DateTime(2000, 1, 1), "Nam",
                "0912345678", "patient@example.test", "TestPass#123"));

        Assert.That(AuthenticationService.GetErrorMessage(error!), Does.Contain("Email đã được đăng ký"));
        Assert.That(Handler.Requests.Any(r => r.Url.EndsWith("/auth/v1/signup", StringComparison.Ordinal)), Is.True);
        Assert.That(Handler.Requests.Any(r => r.Url.Contains("/auth/v1/logout")), Is.False);
    }
}
