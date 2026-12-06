// Function_4: Quản lý tài khoản nhân viên.
// Lab2: đủ 8/8 TC; file có 10 lượt NUnit.

using HospitalManagementSystem.Models.Admin;
using HospitalManagementSystem.Services;
using System.Text.Json;

namespace HospitalManagementSystem.NUnitTests;

[TestFixture]
public sealed class Function_4 : Lab2TestBase
{
    private static readonly Guid TargetId = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa");

    [Test]
// Bổ sung
    public async Task AssignStaffRole_SendsRoleAndAccountIds()
    {
        await SignInAdminAsync();
        Handler.RpcResponses["hms_admin_assign_staff_role"] = """[{"id":"aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa","email":"doctor@example.test","role":"doctor","is_locked":false}]""";
        var service = new AdminService(Client, () => Task.CompletedTask);
        var result = await service.AssignStaffRoleAsync(new StaffRoleAssignment { AccountId = TargetId, Role = "doctor", ProfileId = TargetId, Code = "BS01", FullName = "Doctor Test", Phone = "0912345678", Specialty = "Internal" });
        Assert.That(result.Role, Is.EqualTo("doctor"));
        Assert.That(Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_admin_assign_staff_role", StringComparison.Ordinal)).Body, Does.Contain(TargetId.ToString()));
    }

    // TC034: Khóa tài khoản đang hoạt động, xác nhận trạng thái chuyển thành bị khóa.
    [TestCase(true)]
    // TC035: Mở khóa tài khoản đang bị khóa, xác nhận tài khoản hoạt động lại.
    [TestCase(false)]
    public async Task SetAccountLock_SendsRequestedState(bool locked)
    {
        await SignInAdminAsync();
        Handler.RpcResponses["hms_admin_set_account_lock"] = $$"""[{"id":"{{TargetId}}","email":"staff@example.test","role":"doctor","is_locked":{{locked.ToString().ToLowerInvariant()}}}]""";
        var result = await new AdminService(Client, () => Task.CompletedTask).SetAccountLockAsync(TargetId, locked);
        Assert.That(result.IsLocked, Is.EqualTo(locked));
    }

    [Test]
// Bổ sung
    public void AssignInvalidRole_IsRejectedBeforeRpc()
    {
        var service = new AdminService(Client, () => Task.CompletedTask);
        var error = Assert.ThrowsAsync<ArgumentException>(() => service.AssignStaffRoleAsync(new StaffRoleAssignment { AccountId = TargetId, Role = "admin", ProfileId = TargetId }));
        Assert.That(error!.Message, Does.Contain("vai trò"));
        Assert.That(Handler.Requests, Is.Empty);
    }

    [Test]
    // TC029: Tạo tài khoản bác sĩ với thông tin hợp lệ và thiết lập lịch làm việc.
    public async Task CreateDoctorAccount_SendsRoleAndProfileData()
    {
        await SignInAdminAsync();
        var service = new AdminService(Client, () => Task.CompletedTask, TestHttpClient);
        await service.CreateStaffAccountAsync(new StaffAccountCreation
        {
            Email = "bs02@example.test", Password = "TestPass#123", Role = "doctor",
            FullName = "Doctor Two", Phone = "0912345678", Specialty = "Internal"
        });
        var request = Handler.Requests.Single(r => r.Url.EndsWith("/functions/v1/admin-create-user", StringComparison.Ordinal));
        Assert.That(request.Body, Does.Contain("doctor"));
        using var payload = JsonDocument.Parse(request.Body!);
        Assert.That(payload.RootElement.TryGetProperty("code", out _), Is.False);
    }

    [Test]
    // TC030: Tạo tài khoản lễ tân với thông tin hợp lệ và đúng vai trò.
    public async Task CreateReceptionistAccount_SendsReceptionistRole()
    {
        await SignInAdminAsync();
        var service = new AdminService(Client, () => Task.CompletedTask, TestHttpClient);
        await service.CreateStaffAccountAsync(new StaffAccountCreation
        {
            Email = "lt02@example.test", Password = "TestPass#123", Role = "receptionist",
            FullName = "Reception Two", Phone = "0912345679"
        });
        var request = Handler.Requests.Single(r => r.Url.EndsWith("/functions/v1/admin-create-user", StringComparison.Ordinal));
        using var payload = JsonDocument.Parse(request.Body!);
        Assert.That(payload.RootElement.GetProperty("role").GetString(), Is.EqualTo("receptionist"));
        Assert.That(payload.RootElement.TryGetProperty("code", out _), Is.False);
    }

    [Test]
    public async Task CreatePatientAccount_SendsPatientProfileWithoutStaffFields()
    {
        await SignInAdminAsync();
        var service = new AdminService(Client, () => Task.CompletedTask, TestHttpClient);
        await service.CreateStaffAccountAsync(new StaffAccountCreation
        {
            Email = "patient@example.test", Password = "TestPass#123", Role = "patient",
            FullName = "Patient Test", Phone = "091 234 5678", DateOfBirth = new DateOnly(2000, 2, 29), Gender = "Nữ"
        });

        var request = Handler.Requests.Single(r => r.Url.EndsWith("/functions/v1/admin-create-user", StringComparison.Ordinal));
        Assert.That(request.Body, Is.Not.Null);
        using var payload = JsonDocument.Parse(request.Body!);
        var profile = payload.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(profile.GetProperty("role").GetString(), Is.EqualTo("patient"));
            Assert.That(profile.GetProperty("full_name").GetString(), Is.EqualTo("Patient Test"));
            Assert.That(profile.GetProperty("date_of_birth").GetString(), Is.EqualTo("2000-02-29"));
            Assert.That(profile.GetProperty("gender").GetString(), Is.EqualTo("Nữ"));
            Assert.That(profile.GetProperty("phone").GetString(), Is.EqualTo("0912345678"));
            Assert.That(profile.TryGetProperty("code", out _), Is.False);
            Assert.That(profile.TryGetProperty("specialty", out _), Is.False);
            Assert.That(profile.TryGetProperty("work_shift", out _), Is.False);
        });
    }

    [TestCase(false, "Nam", "Ngày sinh")]
    [TestCase(true, "", "giới tính")]
    public async Task MissingPatientProfileFields_BlockAccountCreation(bool hasBirthDate, string gender, string message)
    {
        await SignInAdminAsync();
        var service = new AdminService(Client, () => Task.CompletedTask, TestHttpClient);
        var request = new StaffAccountCreation
        {
            Email = "patient@example.test", Password = "TestPass#123", Role = "patient", FullName = "Patient Test",
            Phone = "0912345678", DateOfBirth = hasBirthDate ? new DateOnly(2000, 2, 29) : null, Gender = gender
        };
        var error = Assert.ThrowsAsync<ArgumentException>(() => service.CreateStaffAccountAsync(request));
        Assert.That(error!.Message, Does.Contain(message));
        Assert.That(Handler.Requests.Any(r => r.Url.EndsWith("/functions/v1/admin-create-user", StringComparison.Ordinal)), Is.False);
    }

    [Test]
    // TC031: Tạo tài khoản bằng email đã có tài khoản, xác nhận bị từ chối.
    public async Task ExistingStaffEmail_IsRejected()
    {
        await SignInAdminAsync();
        Handler.AdminFunctionStatus = System.Net.HttpStatusCode.Conflict;
        Handler.AdminFunctionBody = """{"error":"Email already exists"}""";
        var service = new AdminService(Client, () => Task.CompletedTask, TestHttpClient);
        var error = Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateStaffAccountAsync(new StaffAccountCreation
        {
            Email = "doctor.active@example.com", Password = "TestPass#123", Role = "doctor",
            FullName = "Doctor Three", Phone = "0912345680", Specialty = "Internal"
        }));
        Assert.That(error!.Message, Does.Contain("already exists"));
    }

    [Test]
    // TC032: Tạo tài khoản với email sai định dạng, xác nhận bị từ chối.
    public async Task InvalidStaffEmail_IsRejectedLocally()
    {
        await SignInAdminAsync();
        var service = new AdminService(Client, () => Task.CompletedTask, TestHttpClient);
        Assert.ThrowsAsync<ArgumentException>(() => service.CreateStaffAccountAsync(new StaffAccountCreation
        {
            Email = "bs04example.com", Password = "TestPass#123", Role = "doctor",
            FullName = "Doctor Four", Phone = "0912345681", Specialty = "Internal"
        }));
        Assert.That(Handler.Requests.Any(r => r.Url.Contains("/functions/v1/admin-create-user", StringComparison.Ordinal)), Is.False);
    }

    [Test]
    // TC033: Tạo tài khoản khi thiếu email và chưa chọn vai trò, xác nhận chặn lưu.
    public async Task MissingEmailAndRole_AreRejectedLocally()
    {
        await SignInAdminAsync();
        var service = new AdminService(Client, () => Task.CompletedTask, TestHttpClient);
        Assert.ThrowsAsync<ArgumentException>(() => service.CreateStaffAccountAsync(new StaffAccountCreation
        {
            Email = "", Password = "TestPass#123", Role = "", FullName = "Doctor Five",
            Phone = "0912345682", Specialty = "Internal"
        }));
        Assert.That(Handler.Requests.Any(r => r.Url.Contains("/functions/v1/admin-create-user", StringComparison.Ordinal)), Is.False);
    }

    [Test]
    // TC036: Thử khóa hoặc hạ quyền quản trị viên hoạt động cuối cùng, xác nhận bị chặn.
    public async Task CurrentAdministrator_CannotBeLocked()
    {
        Handler.AuthEmail = "admin.test@example.com";
        await AuthenticationService.SignInAsync("admin.test@example.com", "TestPass#123");
        var currentId = Guid.Parse(Client.Auth.CurrentUser!.Id!);
        var error = Assert.ThrowsAsync<InvalidOperationException>(() => new AdminService(Client, () => Task.CompletedTask).SetAccountLockAsync(currentId, true));
        Assert.That(error!.Message, Is.EqualTo("Không thể khóa hoặc hạ quyền admin cuối cùng."));
        Assert.That(Handler.Requests.Any(r => r.Url.EndsWith("/rpc/hms_admin_set_account_lock", StringComparison.Ordinal)), Is.False);
    }
}
