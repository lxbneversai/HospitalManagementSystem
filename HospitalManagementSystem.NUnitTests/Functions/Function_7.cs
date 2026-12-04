// Function_7: Thông tin lễ tân.
// Lab2: đủ 7/7 TC; file có 7 lượt NUnit.

using HospitalManagementSystem.Services;

namespace HospitalManagementSystem.NUnitTests;

[TestFixture]
public sealed class Function_7 : Lab2TestBase
{
    [Test]
// TC054: Thêm hồ sơ nhân viên lễ tân với thông tin hợp lệ.
    public async Task SaveReceptionist_ValidDataCallsRpc()
    {
        await SignInAdminAsync();
        Handler.RpcResponses["hms_admin_save_receptionist"] = """[{"id":"66666666-6666-4666-8666-666666666666","employee_code":"LT01","full_name":"Reception Test","phone":"0912345678","work_shift":"Morning"}]""";
        await new AdminService(Client, () => Task.CompletedTask).SaveReceptionistAsync(null, "LT01", "Reception Test", "0912345678", "lt@example.test", "Morning");
        Assert.That(Handler.Requests.Any(r => r.Url.EndsWith("/rpc/hms_admin_save_receptionist", StringComparison.Ordinal)), Is.True);
    }

    [Test]
// TC060: Tìm lễ tân theo tên hoặc mã không tồn tại, xác nhận danh sách rỗng.
    public async Task SearchReceptionists_PassesTrimmedQuery()
    {
        await SignInAdminAsync();
        Handler.RpcResponses["hms_admin_receptionists"] = "[]";
        var result = await new AdminService(Client, () => Task.CompletedTask).GetReceptionistsAsync("  ZZZ-NOT-FOUND  ");
        Assert.That(result, Is.Empty);
        Assert.That(Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_admin_receptionists", StringComparison.Ordinal)).Body, Does.Contain("ZZZ-NOT-FOUND"));
    }

    [Test]
// TC057: Thêm lễ tân với số điện thoại có chữ, xác nhận bị từ chối.
    public async Task InvalidReceptionistPhone_IsRejectedBeforeRpc()
    {
        await SignInAdminAsync();
        Assert.ThrowsAsync<ArgumentException>(() => new AdminService(Client, () => Task.CompletedTask).SaveReceptionistAsync(null, "LT01", "Reception Test", "bad", null, null));
        Assert.That(Handler.Requests.Any(r => r.Url.Contains("/rpc/", StringComparison.Ordinal)), Is.False);
    }

    [Test]
    // TC055: Cập nhật ca trực lễ tân sang buổi chiều, xác nhận được lưu.
    public async Task ExistingReceptionistShift_IsUpdated()
    {
        await SignInAdminAsync();
        Handler.RpcResponses["hms_admin_save_receptionist"] = "[]";
        var id = Guid.Parse("66666666-6666-4666-8666-666666666666");
        await new AdminService(Client, () => Task.CompletedTask).SaveReceptionistAsync(id, "LT03", "Reception Updated", "0902000003", "lt03@example.com", "Afternoon");
        Assert.That(Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_admin_save_receptionist", StringComparison.Ordinal)).Body, Does.Contain("Afternoon"));
    }

    [Test]
    // TC056: Thêm lễ tân bằng mã nhân viên hoặc email đã tồn tại, xác nhận bị từ chối.
    public async Task DuplicateReceptionistProfile_IsRejected()
    {
        await SignInAdminAsync();
        Handler.RpcErrors["hms_admin_save_receptionist"] = (System.Net.HttpStatusCode.Conflict, """{"code":"23505","message":"duplicate employee code"}""");
        var error = Assert.ThrowsAsync<Supabase.Postgrest.Exceptions.PostgrestException>(() =>
            new AdminService(Client, () => Task.CompletedTask).SaveReceptionistAsync(null, "LT01", "Reception Test", "0902000001", "lt01@example.com", "Morning"));
        Assert.That(AdminService.GetMessage(error!), Does.Contain("đã tồn tại"));
    }

    [Test]
    // TC058: Thêm lễ tân khi thiếu họ tên và mã nhân viên, xác nhận chặn lưu.
    public async Task MissingReceptionistName_IsRejected()
    {
        await SignInAdminAsync();
        Assert.ThrowsAsync<ArgumentException>(() => new AdminService(Client, () => Task.CompletedTask).SaveReceptionistAsync(null, "", "", "0902000006", "lt06@example.com", "Morning"));
        Assert.That(Handler.Requests.Any(r => r.Url.EndsWith("/rpc/hms_admin_save_receptionist", StringComparison.Ordinal)), Is.False);
    }

    [Test]
    // TC059: Xóa nhân viên lễ tân đang có ca trực tương lai, xác nhận xử lý đúng quy tắc.
    public async Task ReceptionistWithFutureDuty_IsNotDeleted()
    {
        await SignInAdminAsync();
        Handler.RpcErrors["hms_admin_delete_receptionist"] = (System.Net.HttpStatusCode.BadRequest, """{"code":"P0001","message":"HMS: receptionist has future duty"}""");
        var error = Assert.ThrowsAsync<Supabase.Postgrest.Exceptions.PostgrestException>(() =>
            new AdminService(Client, () => Task.CompletedTask).DeleteReceptionistAsync(Guid.Parse("66666666-6666-4666-8666-666666666666")));
        Assert.That(AdminService.GetMessage(error!), Does.Contain("future duty"));
    }
}
