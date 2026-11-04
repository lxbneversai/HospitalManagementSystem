using HospitalManagementSystem.Models.Patient;
using HospitalManagementSystem.Services;
using Supabase.Postgrest.Exceptions;

namespace HospitalManagementSystem.NUnitTests;

[TestFixture]
public sealed class PatientTests : Lab2TestBase
{
    private static readonly Guid DoctorId = Guid.Parse("33333333-3333-4333-8333-333333333333");
    private static readonly DateTime AppointmentDate = HospitalClock.Today.AddDays(3);

    [Test]
    // TC05: cập nhật hồ sơ với số điện thoại hợp lệ phải gửi yêu cầu và trả về hồ sơ đã cập nhật.
    public async Task TC05_ValidProfileUpdate_IsSavedAndReturned()
    {
        await SignInPatientAsync();
        var service = new PatientService(Client, () => Task.CompletedTask);

        PatientProfile profile = await service.UpdateProfileAsync("0900000001", "patient@example.test", "12 Test Street");

        Assert.That(profile.Phone, Is.EqualTo("0900000001"));
        Assert.That(Handler.Requests.Any(r => r.Url.EndsWith("/rpc/hms_patient_update_profile", StringComparison.Ordinal)), Is.True);
    }

    [Test]
    // TC06: số điện thoại sai định dạng phải bị chặn ở bước kiểm tra và không gửi yêu cầu cập nhật.
    public async Task TC06_InvalidPhone_IsRejectedAndDoesNotCallServer()
    {
        await SignInPatientAsync();
        var service = new PatientService(Client, () => Task.CompletedTask);

        var error = Assert.ThrowsAsync<ArgumentException>(() =>
            service.UpdateProfileAsync("ABC", "patient@example.test", "12 Test Street"));

        Assert.That(error!.Message, Does.Contain("Số điện thoại không hợp lệ"));
        Assert.That(Handler.Requests.Any(r => r.Url.EndsWith("/rpc/hms_patient_update_profile", StringComparison.Ordinal)), Is.False);
    }

    [Test]
    // TC07: đặt lịch vào khung giờ còn trống phải gửi yêu cầu tạo lịch với đúng ngày khám.
    public async Task TC07_FreeSlot_CreatesAppointment()
    {
        await SignInPatientAsync();
        var service = new PatientService(Client, () => Task.CompletedTask);

        await service.BookAsync(DoctorId, AppointmentDate, new TimeSpan(9, 0, 0), "Khám định kỳ");

        var request = Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_patient_book", StringComparison.Ordinal));
        Assert.That(request.Method, Is.EqualTo("POST"));
        Assert.That(request.Body, Does.Contain(AppointmentDate.ToString("yyyy-MM-dd")));
    }

    [Test]
    // TC08: khung giờ đã kín phải trả lỗi phù hợp và không báo đặt lịch thành công.
    public async Task TC08_FullSlot_IsRejectedWithoutCreatingAppointment()
    {
        await SignInPatientAsync();
        Handler.AppointmentSlotIsFull = true;
        var service = new PatientService(Client, () => Task.CompletedTask);

        var error = Assert.ThrowsAsync<PostgrestException>(() => service.BookAsync(
            DoctorId, AppointmentDate, new TimeSpan(14, 0, 0), "Khám định kỳ"));

        Assert.That(PatientErrors.GetMessage(error!), Does.Contain("Khung giờ không còn trống"));
        Assert.That(Handler.Requests.Count(r => r.Url.EndsWith("/rpc/hms_patient_book", StringComparison.Ordinal)), Is.EqualTo(1));
    }

    [Test]
    // TC09: lịch đã đặt phải xuất hiện trong lịch sử; sau khi hủy, trạng thái phải chuyển thành cancelled.
    public async Task TC09_AppointmentHistoryShowsCancellationResult()
    {
        await SignInPatientAsync();
        var service = new PatientService(Client, () => Task.CompletedTask);

        List<PatientAppointment> history = await service.GetAppointmentsAsync();
        Assert.That(history, Has.Count.EqualTo(1));
        Assert.That(history[0].Id, Is.EqualTo(FakeSupabaseHandler.AppointmentId));

        await service.CancelAsync(FakeSupabaseHandler.AppointmentId, "Không thể đến");
        List<PatientAppointment> afterCancellation = await service.GetAppointmentsAsync();
        Assert.That(afterCancellation.Single().Status, Is.EqualTo("cancelled"));
        Assert.That(Handler.Requests.Any(r => r.Url.EndsWith("/rpc/hms_patient_cancel", StringComparison.Ordinal)), Is.True);
    }

    [Test]
    // TC10: đặt trùng một lịch đang hoạt động phải bị từ chối.
    public async Task TC10_ActiveDuplicateBooking_IsRejected()
    {
        await SignInPatientAsync();
        Handler.DuplicateAppointment = true;
        var service = new PatientService(Client, () => Task.CompletedTask);

        var error = Assert.ThrowsAsync<PostgrestException>(() => service.BookAsync(
            DoctorId, AppointmentDate, new TimeSpan(9, 0, 0), "Đặt trùng lịch đang hoạt động"));

        Assert.That(PatientErrors.GetMessage(error!), Does.Contain("khung giờ vừa có người đặt"));
    }
}
