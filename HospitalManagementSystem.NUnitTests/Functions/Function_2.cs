// Function_2: Đăng ký bệnh nhân.
// Lab2: đủ 10/10 TC; file có 11 lượt NUnit.

using HospitalManagementSystem.Services;
using Supabase.Gotrue.Exceptions;

namespace HospitalManagementSystem.NUnitTests;

[TestFixture]
public sealed class Function_2 : Lab2TestBase
{
    [Test]
// TC009: Đăng ký bệnh nhân với dữ liệu hợp lệ, xác nhận tạo tài khoản.
    public async Task NewPatient_RegistersAndClosesTemporarySession()
    {
        await AuthenticationService.RegisterAsync("Test Patient", new DateTime(2000, 1, 1), "Nam", "0912345678", "new.patient@example.test", "TestPass#123");
        var request = Handler.Requests.Single(r => r.Url.EndsWith("/auth/v1/signup", StringComparison.Ordinal));
        Assert.That(request.Method, Is.EqualTo("POST"));
        Assert.That(request.Body, Does.Contain("new.patient@example.test"));
        Assert.That(Client.Auth.CurrentSession, Is.Null);
    }

    [Test]
// TC010: Đăng ký bằng email đã tồn tại, xác nhận từ chối tài khoản trùng.
    public void ExistingEmail_IsRejected()
    {
        Handler.RegistrationEmailExists = true;
        var error = Assert.ThrowsAsync<GotrueException>(() => AuthenticationService.RegisterAsync("Test Patient", new DateTime(2000, 1, 1), "Nam", "0912345678", "patient@example.test", "TestPass#123"));
        Assert.That(AuthenticationService.GetErrorMessage(error!), Does.Contain("Email đã được đăng ký"));
        Assert.That(Handler.Requests.Any(r => r.Url.Contains("/auth/v1/logout", StringComparison.Ordinal)), Is.False);
    }

    [Test]
// Bổ sung
    public void InvalidGender_DoesNotSendRegistration()
    {
        var error = Assert.ThrowsAsync<ArgumentException>(() => AuthenticationService.RegisterAsync("Test Patient", new DateTime(2000, 1, 1), "Khác", "0912345678", "new.patient@example.test", "TestPass#123"));
        Assert.That(error!.Message, Does.Contain("Giới tính"));
        Assert.That(Handler.Requests.Any(r => r.Url.EndsWith("/auth/v1/signup", StringComparison.Ordinal)), Is.False);
    }

    [Test]
    // TC011: Đăng ký bằng số điện thoại đã thuộc bệnh nhân khác, xác nhận bị từ chối.
    public void DuplicatePhone_IsRejectedWithoutLoggingIn()
    {
        Handler.RegistrationPhoneExists = true;
        Assert.ThrowsAsync<GotrueException>(() => AuthenticationService.RegisterAsync("Nguyen Test 03", new DateTime(2000, 1, 1), "Nữ", "0900000002", "patient.new03@example.com", "TestPass#123"));
        Assert.That(Handler.Requests.Any(r => r.Url.Contains("/auth/v1/logout", StringComparison.Ordinal)), Is.False);
    }

    [Test]
    // TC012: Bỏ trống họ tên khi đăng ký, xác nhận chặn gửi form.
    public void EmptyFullName_IsInvalid()
    {
        Assert.That(AuthValidation.IsRequiredText(""), Is.False);
        Assert.That(Handler.Requests, Is.Empty);
    }

    [Test]
    // TC013: Nhập email thiếu ký tự @, xác nhận định dạng không hợp lệ.
    public void EmailWithoutAtSign_IsInvalid()
    {
        Assert.That(AuthValidation.IsEmail("patient.new05example.com"), Is.False);
        Assert.That(Handler.Requests, Is.Empty);
    }

    [Test]
    // TC014: Nhập số điện thoại có chữ cái, xác nhận bị từ chối.
    public void PhoneWithLetters_IsInvalid()
    {
        Assert.That(AuthValidation.IsPhone("09ABC"), Is.False);
        Assert.That(Handler.Requests, Is.Empty);
    }

    [Test]
    // TC015: Đăng ký với mật khẩu 6 ký tự, xác nhận không đạt độ dài tối thiểu.
    public void SixCharacterPassword_IsTooShort()
    {
        Assert.That(AuthValidation.IsPasswordLongEnough("abc123"), Is.False);
        Assert.That(Handler.Requests, Is.Empty);
    }

    [Test]
    // TC016: Đăng ký với mật khẩu hợp lệ đúng 8 ký tự, xác nhận được chấp nhận.
    public async Task EightCharacterPassword_IsAccepted()
    {
        Assert.That(AuthValidation.IsPasswordLongEnough("Abcd#123"), Is.True);
        await AuthenticationService.RegisterAsync("Nguyen Test 08", new DateTime(2000, 1, 1), "Nam", "0900000008", "patient.new08@example.com", "Abcd#123");
        Assert.That(Handler.Requests.Any(r => r.Url.EndsWith("/auth/v1/signup", StringComparison.Ordinal)), Is.True);
    }

    [Test]
    // TC017: Đăng ký với mật khẩu 7 ký tự, xác nhận bị từ chối.
    public void SevenCharacterPassword_IsTooShort()
    {
        Assert.That(AuthValidation.IsPasswordLongEnough("Abc#123"), Is.False);
        Assert.That(Handler.Requests, Is.Empty);
    }

    [Test]
    // TC018: Nhập mật khẩu xác nhận khác mật khẩu đăng ký, xác nhận bị từ chối.
    public void PasswordConfirmationMismatch_IsInvalid()
    {
        Assert.That(AuthValidation.PasswordsMatch("TestPass#123", "TestPass#321"), Is.False);
        Assert.That(Handler.Requests, Is.Empty);
    }
}
