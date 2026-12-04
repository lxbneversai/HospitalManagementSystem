// Function_6: Thông tin bác sĩ.
// Lab2: đủ 8/8 TC; file có 8 lượt NUnit.

using HospitalManagementSystem.Models.Admin;
using HospitalManagementSystem.Services;

namespace HospitalManagementSystem.NUnitTests;

[TestFixture]
public sealed class Function_6 : Lab2TestBase
{
    private static readonly Guid DoctorId = Guid.Parse("33333333-3333-4333-8333-333333333333");

    [Test]
// TC046: Thêm bác sĩ với thông tin hợp lệ và lưu lịch làm việc hàng tuần.
    public async Task SaveDoctor_ValidDataCallsAdminRpc()
    {
        await SignInAdminAsync();
        Handler.RpcResponses["hms_admin_save_doctor"] = """[{"id":"33333333-3333-4333-8333-333333333333","doctor_code":"BS01","full_name":"Doctor Test","specialty":"Internal","phone":"0912345678"}]""";
        await new AdminService(Client, () => Task.CompletedTask).SaveDoctorAsync(null, "BS01", "Doctor Test", "Internal", "0912345678", null);
        Handler.RpcResponses["hms_admin_save_doctor_schedules"] = "[]";
        await new AdminService(Client, () => Task.CompletedTask).SaveDoctorSchedulesAsync(DoctorId,
            [new AdminDoctorSchedule { DayOfWeek = 1, StartTime = new TimeSpan(9, 0, 0), EndTime = new TimeSpan(12, 0, 0) }]);
        Assert.That(Handler.Requests.Any(r => r.Url.EndsWith("/rpc/hms_admin_save_doctor", StringComparison.Ordinal)), Is.True);
        Assert.That(Handler.Requests.Any(r => r.Url.EndsWith("/rpc/hms_admin_save_doctor_schedules", StringComparison.Ordinal)), Is.True);
    }

    [Test]
// TC047: Cập nhật chuyên khoa bác sĩ và thêm ca làm việc, xác nhận được lưu.
    public async Task SaveDoctorSchedule_SendsScheduleToRpc()
    {
        await SignInAdminAsync();
        Handler.RpcResponses["hms_admin_save_doctor"] = "[]";
        Handler.RpcResponses["hms_admin_save_doctor_schedules"] = "[]";
        await new AdminService(Client, () => Task.CompletedTask).SaveDoctorAsync(DoctorId, "BS_TEST_03", "Doctor Updated", "Cardiology", "0901000004", "bs04@example.com");
        await new AdminService(Client, () => Task.CompletedTask).SaveDoctorSchedulesAsync(DoctorId,
        [
            new AdminDoctorSchedule { DayOfWeek = 1, StartTime = new TimeSpan(8, 0, 0), EndTime = new TimeSpan(12, 0, 0) },
            new AdminDoctorSchedule { DayOfWeek = 3, StartTime = new TimeSpan(13, 0, 0), EndTime = new TimeSpan(17, 0, 0) }
        ]);
        var body = Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_admin_save_doctor_schedules", StringComparison.Ordinal)).Body;
        Assert.That(body, Does.Contain("08:00:00"));
        Assert.That(body, Does.Contain("13:00:00"));
        Assert.That(Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_admin_save_doctor", StringComparison.Ordinal)).Body, Does.Contain("Cardiology"));
    }

    [Test]
// TC052: Lưu hai ca làm việc bị chồng lấn trong cùng ngày, xác nhận bị từ chối.
    public async Task OverlappingDoctorSchedules_AreRejectedBeforeRpc()
    {
        await SignInAdminAsync();
        var schedules = new[] { new AdminDoctorSchedule { DayOfWeek = 1, StartTime = new TimeSpan(9, 0, 0), EndTime = new TimeSpan(12, 0, 0) }, new AdminDoctorSchedule { DayOfWeek = 1, StartTime = new TimeSpan(11, 30, 0), EndTime = new TimeSpan(13, 0, 0) } };
        Assert.ThrowsAsync<ArgumentException>(() => new AdminService(Client, () => Task.CompletedTask).SaveDoctorSchedulesAsync(DoctorId, schedules));
        Assert.That(Handler.Requests.Any(r => r.Url.Contains("/rpc/", StringComparison.Ordinal)), Is.False);
    }

    [Test]
// TC050: Thêm bác sĩ với email sai định dạng, xác nhận bị từ chối.
    public void InvalidDoctorEmail_IsRejectedBeforeRpc()
    {
        Assert.ThrowsAsync<ArgumentException>(() => new AdminService(Client, () => Task.CompletedTask).SaveDoctorAsync(null, "BS06", "Doctor Test", "Internal", "0912345678", "bs06example.com"));
        Assert.That(Handler.Requests, Is.Empty);
    }

    [Test]
    // TC048: Thêm bác sĩ với mã đã tồn tại, xác nhận phát hiện trùng.
    public async Task ExistingDoctorProfile_IsUpdatedById()
    {
        await SignInAdminAsync();
        Handler.RpcErrors["hms_admin_save_doctor"] = (System.Net.HttpStatusCode.Conflict, """{"code":"23505","message":"duplicate doctor code"}""");
        Assert.ThrowsAsync<Supabase.Postgrest.Exceptions.PostgrestException>(() => new AdminService(Client, () => Task.CompletedTask)
            .SaveDoctorAsync(null, "BS_TEST_03", "Doctor Duplicate", "Internal", "0901000004", "bs04@example.com"));
    }

    [Test]
    // TC049: Thêm bác sĩ khi bỏ trống họ tên bắt buộc, xác nhận bị chặn.
    public async Task DoctorProfileWithoutName_IsRejected()
    {
        await SignInAdminAsync();
        Assert.ThrowsAsync<ArgumentException>(() => new AdminService(Client, () => Task.CompletedTask).SaveDoctorAsync(null, "BS05", "", "Internal", "0901000005", "bs05@example.com"));
        Assert.That(Handler.Requests.Any(r => r.Url.Contains("/rpc/", StringComparison.Ordinal)), Is.False);
    }

    [Test]
    // TC051: Lưu lịch bác sĩ có giờ kết thúc sớm hơn giờ bắt đầu, xác nhận bị từ chối.
    public async Task DoctorScheduleWithEndBeforeStart_IsRejected()
    {
        await SignInAdminAsync();
        var schedule = new[] { new AdminDoctorSchedule { DayOfWeek = 2, StartTime = new TimeSpan(12, 0, 0), EndTime = new TimeSpan(8, 0, 0) } };
        Assert.ThrowsAsync<ArgumentException>(() => new AdminService(Client, () => Task.CompletedTask).SaveDoctorSchedulesAsync(DoctorId, schedule));
        Assert.That(Handler.Requests.Any(r => r.Url.EndsWith("/rpc/hms_admin_save_doctor_schedules", StringComparison.Ordinal)), Is.False);
    }

    [Test]
    // TC053: Xóa ca sáng thứ Hai khỏi lịch bác sĩ đã có lịch hẹn, xác nhận lịch cập nhật.
    public async Task ScheduleChangeWithExistingAppointment_IsSentForServerHandling()
    {
        await SignInAdminAsync();
        Handler.RpcResponses["hms_admin_save_doctor_schedules"] = "[]";
        await new AdminService(Client, () => Task.CompletedTask).SaveDoctorSchedulesAsync(DoctorId,
            [new AdminDoctorSchedule { DayOfWeek = 1, StartTime = new TimeSpan(10, 0, 0), EndTime = new TimeSpan(15, 0, 0) }]);
        Assert.That(Handler.Requests.Any(r => r.Url.EndsWith("/rpc/hms_admin_save_doctor_schedules", StringComparison.Ordinal)), Is.True);
    }
}
