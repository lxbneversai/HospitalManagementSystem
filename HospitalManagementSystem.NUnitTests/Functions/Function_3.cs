// Function_3: Đổi và khôi phục mật khẩu.
// Lab2: đủ 10/10 TC; file có 12 lượt NUnit.

using HospitalManagementSystem.Services;

namespace HospitalManagementSystem.NUnitTests;

[TestFixture]
public sealed class Function_3 : Lab2TestBase
{
    // TC021: Để trống cả ba trường đổi mật khẩu, xác nhận chặn thao tác.
    [TestCase("", "", "", "Vui lòng nhập đầy đủ thông tin.")]
    // TC022: Đổi mật khẩu mới ngắn hơn 8 ký tự, xác nhận bị từ chối.
    [TestCase("OldPass#123", "short", "short", "Mật khẩu phải có tối thiểu 8 ký tự.")]
    // TC023: Nhập xác nhận khác mật khẩu mới, xác nhận bị từ chối.
    [TestCase("OldPass#123", "NewPass#123", "Mismatch#123", "Mật khẩu xác nhận không trùng khớp với mật khẩu mới.")]
    // Bổ sung
    [TestCase("SamePass#123", "SamePass#123", "SamePass#123", "Mật khẩu mới phải khác mật khẩu hiện tại.")]
    public void PatientPasswordChange_InvalidInput_IsRejectedWithoutNetwork(string current, string next, string confirm, string expectedMessage)
    {
        var service = new PatientService(Client, () => Task.CompletedTask);
        var error = Assert.ThrowsAsync<ArgumentException>(() => service.ChangePasswordAsync(current, next, confirm));
        Assert.That(error!.Message, Is.EqualTo(expectedMessage));
        Assert.That(Handler.Requests, Is.Empty);
    }

    // Bổ sung
    [Test]
    public void RecoveryPasswordChange_RequiresOtpVerification()
    {
        var api = new FakePasswordAuthApi();
        var recovery = new PasswordRecoveryService(api, _ => Task.FromResult(true));
        var error = Assert.ThrowsAsync<InvalidOperationException>(() => recovery.SetNewPasswordAsync("NewPass#123"));
        Assert.That(error!.Message, Does.Contain("OTP"));
    }

    [Test]
    // TC019: Đổi mật khẩu khi đăng nhập bằng mật khẩu hiện tại đúng, xác nhận cập nhật thành công.
    public async Task ChangePassword_WithCorrectCurrentPassword_UpdatesUser()
    {
        await SignInPatientAsync();
        Handler.RpcResponses["hms_patient_ensure_profile"] = """[{"id":"44444444-4444-4444-8444-444444444444","full_name":"Test Patient","phone":"0912345678"}]""";
        var api = new FakePasswordAuthApi { UserId = Client.Auth.CurrentUser!.Id! };
        var service = new PatientService(Client, () => Task.CompletedTask, () => api);
        await service.ChangePasswordAsync("TestPass#123", "NewPass#456", "NewPass#456");
        Assert.That(api.Calls, Does.Contain("update-password"));
        Assert.That(await api.SignInWithEmailAsync("patient@example.test", "NewPass#456"), Is.Not.Null);
    }

    [Test]
    // TC020: Đổi mật khẩu với mật khẩu hiện tại sai, xác nhận mật khẩu không đổi.
    public async Task ChangePassword_WithWrongCurrentPassword_IsRejected()
    {
        await SignInPatientAsync();
        Handler.RpcResponses["hms_patient_ensure_profile"] = """[{"id":"44444444-4444-4444-8444-444444444444","full_name":"Test Patient","phone":"0912345678"}]""";
        var api = new FakePasswordAuthApi { SignInFails = true };
        var service = new PatientService(Client, () => Task.CompletedTask, () => api);
        var error = Assert.ThrowsAsync<InvalidOperationException>(() => service.ChangePasswordAsync("WrongPass#123", "NewPass#456", "NewPass#456"));
        Assert.That(error!.Message, Is.EqualTo("Mật khẩu hiện tại không chính xác. Vui lòng kiểm tra lại."));
        Assert.That(api.Calls, Does.Not.Contain("update-password"));
    }

    [Test]
    // TC024: Khôi phục bằng email đã đăng ký và OTP hợp lệ, xác nhận đặt được mật khẩu mới.
    public async Task RecoveryWithValidOtp_UpdatesPassword()
    {
        var api = new FakePasswordAuthApi();
        var recovery = new PasswordRecoveryService(api, _ => Task.FromResult(true));
        await recovery.SendOtpAsync("patient@example.test");
        await recovery.VerifyOtpAsync(Handler.RecoveryOtp);
        await recovery.SetNewPasswordAsync("NewPass#789");
        Assert.That(api.Calls.Count(c => c.StartsWith("reset:", StringComparison.Ordinal)), Is.EqualTo(1));
        Assert.That(api.Calls, Does.Contain("update-password"));
        Assert.That(await api.SignInWithEmailAsync("patient@example.test", "NewPass#789"), Is.Not.Null);
    }

    [Test]
    // TC025: Gửi yêu cầu khôi phục cho email chưa đăng ký, xác nhận không gửi OTP.
    public void UnknownEmail_DoesNotSendRecoveryOtp()
    {
        var api = new FakePasswordAuthApi();
        var recovery = new PasswordRecoveryService(api, _ => Task.FromResult(false));
        Assert.ThrowsAsync<ArgumentException>(() => recovery.SendOtpAsync("nobody@example.test"));
        Assert.That(api.Calls, Is.Empty);
    }

    [Test]
    // TC026: Xác thực bằng OTP sai, xác nhận không cho chuyển sang đặt mật khẩu mới.
    public async Task WrongOtp_IsRejected()
    {
        var api = new FakePasswordAuthApi();
        var recovery = new PasswordRecoveryService(api, _ => Task.FromResult(true));
        await recovery.SendOtpAsync("patient@example.test");
        Assert.ThrowsAsync<InvalidOperationException>(() => recovery.VerifyOtpAsync("000000"));
        Assert.That(api.Calls, Does.Not.Contain("update-password"));
    }

    [Test]
    // TC027: Xác thực OTP đã hết hạn, xác nhận bị từ chối.
    public async Task ExpiredOtp_IsRejected()
    {
        var api = new FakePasswordAuthApi();
        api.OtpExpired = true;
        var recovery = new PasswordRecoveryService(api, _ => Task.FromResult(true));
        await recovery.SendOtpAsync("patient@example.test");
        Assert.ThrowsAsync<InvalidOperationException>(() => recovery.VerifyOtpAsync("123456"));
    }

    [Test]
    // TC028: Gửi lại OTP, xác nhận mã cũ hết hiệu lực và mã mới được chấp nhận.
    public async Task ResentOtp_InvalidatesOldCode()
    {
        var api = new FakePasswordAuthApi();
        var recovery = new PasswordRecoveryService(api, _ => Task.FromResult(true));
        await recovery.SendOtpAsync("patient@example.test");
        api.ValidOtp = "654321";
        await recovery.SendOtpAsync("patient@example.test");
        Assert.ThrowsAsync<InvalidOperationException>(() => recovery.VerifyOtpAsync("123456"));
        await recovery.VerifyOtpAsync("654321");
        Assert.That(api.Calls.Count(c => c.StartsWith("reset:", StringComparison.Ordinal)), Is.EqualTo(2));
    }
}
