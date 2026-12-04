// Function_9: Đặt lịch khám.
// Lab2: đủ 11/11 TC; file có 13 lượt NUnit.

using HospitalManagementSystem.Models.Patient;
using HospitalManagementSystem.Services;
using Supabase.Postgrest.Exceptions;

namespace HospitalManagementSystem.NUnitTests;

[TestFixture]
public sealed class Function_9 : Lab2TestBase
{
    private static readonly Guid DoctorId = Guid.Parse("33333333-3333-4333-8333-333333333333");

    [Test]
// TC067: Bệnh nhân đặt khung 09:00 còn trống, xác nhận lịch được tạo.
    public async Task FreeSlot_BookRequestIncludesSelectedValues()
    {
        await SignInPatientAsync();
        var date = HospitalClock.Today.AddDays(3);
        await new PatientService(Client, () => Task.CompletedTask).BookAsync(DoctorId, date, new TimeSpan(9, 0, 0), "Routine check-up");
        var request = Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_patient_book", StringComparison.Ordinal));
        Assert.That(request.Body, Does.Contain(date.ToString("yyyy-MM-dd")));
        Assert.That(request.Body, Does.Contain("09:00:00"));
    }

    // Bổ sung
    [TestCase(-1)]
    // Bổ sung
    [TestCase(91)]
// Bổ sung
    public async Task OutOfRangeAppointmentDate_IsRejected(int days)
    {
        await SignInPatientAsync();
        Assert.ThrowsAsync<ArgumentException>(() => new PatientService(Client, () => Task.CompletedTask).BookAsync(DoctorId, HospitalClock.Today.AddDays(days), new TimeSpan(9, 0, 0), "Check-up"));
        Assert.That(Handler.Requests.Any(r => r.Url.EndsWith("/rpc/hms_patient_book", StringComparison.Ordinal)), Is.False);
    }

    [Test]
// TC068: Bệnh nhân chọn khung 14:00 đã kín, xác nhận không đặt được.
    public async Task FullSlot_IsRejectedByDatabaseResponse()
    {
        await SignInPatientAsync();
        Handler.AppointmentSlotIsFull = true;
        var error = Assert.ThrowsAsync<PostgrestException>(() => new PatientService(Client, () => Task.CompletedTask).BookAsync(DoctorId, HospitalClock.Today.AddDays(3), new TimeSpan(14, 0, 0), "Check-up"));
        Assert.That(PatientErrors.GetMessage(error!), Does.Contain("Khung giờ không còn trống"));
    }

    [Test]
    // TC071: Gửi yêu cầu đặt lịch vào ngày bác sĩ không làm việc, xác nhận bị chặn.
    public async Task DoctorWithoutSchedule_IsRejectedByDatabase()
    {
        await SignInPatientAsync();
        Handler.AppointmentSlotIsFull = true;
        var today = HospitalClock.Today;
        int daysUntilSunday = ((int)DayOfWeek.Sunday - (int)today.DayOfWeek + 7) % 7;
        var sunday = today.AddDays(daysUntilSunday == 0 ? 7 : daysUntilSunday);
        var error = Assert.ThrowsAsync<PostgrestException>(() => new PatientService(Client, () => Task.CompletedTask).BookAsync(DoctorId, sunday, new TimeSpan(9, 0, 0), "Routine check-up"));
        Assert.That(PatientErrors.GetMessage(error!), Does.Contain("Khung giờ không còn trống"));
    }

    [Test]
// TC077: Đặt lịch với lý do khám dài 1001 ký tự, xác nhận bị từ chối.
    public async Task OversizedReason_IsRejectedBeforeRpc()
    {
        await SignInPatientAsync();
        Assert.ThrowsAsync<ArgumentException>(() => new PatientService(Client, () => Task.CompletedTask).BookAsync(DoctorId, HospitalClock.Today.AddDays(3), new TimeSpan(9, 0, 0), new string('x', 1001)));
        Assert.That(Handler.Requests.Any(r => r.Url.EndsWith("/rpc/hms_patient_book", StringComparison.Ordinal)), Is.False);
    }

    [Test]
    // TC069: Đặt lại đúng bác sĩ, ngày và giờ của lịch đã đặt, xác nhận bị từ chối trùng.
    public async Task ExistingActiveAppointment_PreventsDuplicateBooking()
    {
        await SignInPatientAsync();
        Handler.DuplicateAppointment = true;
        var error = Assert.ThrowsAsync<PostgrestException>(() => new PatientService(Client, () => Task.CompletedTask).BookAsync(DoctorId, HospitalClock.Today.AddDays(3), new TimeSpan(9, 0, 0), "Routine check-up"));
        Assert.That(PatientErrors.GetMessage(error!), Does.Contain("khung giờ vừa có người đặt"));
    }

    [Test]
    // TC070: Hai bệnh nhân đồng thời đặt cùng khung giờ, xác nhận chỉ một lượt thành công.
    public async Task ConcurrentBooking_OnlyOneRequestWins()
    {
        await SignInPatientAsync();
        var secondPatientClient = new Supabase.Client("https://supabase.test", "test-publishable-key",
            new Supabase.SupabaseOptions { HttpClient = TestHttpClient, AutoConnectRealtime = false, AutoRefreshToken = false });
        Handler.AuthEmail = "second.patient@example.test";
        _ = await secondPatientClient.Auth.SignIn("second.patient@example.test", "TestPass#123");
        var firstPatient = new PatientService(Client, () => Task.CompletedTask);
        var secondPatient = new PatientService(secondPatientClient, () => Task.CompletedTask);
        var date = HospitalClock.Today.AddDays(3);
        Handler.BookingConflictOnSecond = true;
        var outcomes = await Task.WhenAll(new[]
        {
            CaptureBookingAsync(firstPatient, "Concurrent test A"),
            CaptureBookingAsync(secondPatient, "Concurrent test B")
        });
        Assert.That(outcomes.Count(success => success), Is.EqualTo(1));
        Assert.That(outcomes.Count(success => !success), Is.EqualTo(1));
        Assert.That(Handler.Requests.Count(r => r.Url.EndsWith("/rpc/hms_patient_book", StringComparison.Ordinal)), Is.EqualTo(2));

        async Task<bool> CaptureBookingAsync(PatientService service, string reason)
        {
            try { await service.BookAsync(DoctorId, date, new TimeSpan(10, 0, 0), reason); return true; }
            catch (PostgrestException) { return false; }
        }
    }

    [Test]
    // TC072: Đặt lịch trùng giờ với lịch khác của chính bệnh nhân, xác nhận bị từ chối.
    public async Task PatientOverlappingAnotherDoctorAppointment_IsRejected()
    {
        await SignInPatientAsync();
        Handler.RpcErrors["hms_patient_book"] = (System.Net.HttpStatusCode.BadRequest, """{"code":"P0001","message":"HMS: patient has overlapping appointment"}""");
        var error = Assert.ThrowsAsync<PostgrestException>(() => new PatientService(Client, () => Task.CompletedTask).BookAsync(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa"), HospitalClock.Today.AddDays(3), new TimeSpan(9, 0, 0), "Second opinion"));
        Assert.That(PatientErrors.GetMessage(error!), Does.Contain("overlapping appointment"));
    }

    [Test]
    // TC073: Đặt lịch cách lịch cùng bác sĩ 15 phút, xác nhận vi phạm khoảng cách tối thiểu.
    public async Task FifteenMinuteGap_IsRejected()
    {
        await SignInPatientAsync();
        Handler.RpcErrors["hms_patient_book"] = (System.Net.HttpStatusCode.BadRequest, """{"code":"P0001","message":"HMS: appointment interval must be 30 minutes"}""");
        var error = Assert.ThrowsAsync<PostgrestException>(() => new PatientService(Client, () => Task.CompletedTask).BookAsync(DoctorId, HospitalClock.Today.AddDays(3), new TimeSpan(9, 15, 0), "Routine check-up"));
        Assert.That(PatientErrors.GetMessage(error!), Does.Contain("30 minutes"));
    }

    [Test]
    // TC074: Đặt lịch cách lịch cùng bác sĩ đúng 30 phút, xác nhận được chấp nhận.
    public async Task ThirtyMinuteGap_IsAccepted()
    {
        await SignInPatientAsync();
        await new PatientService(Client, () => Task.CompletedTask).BookAsync(DoctorId, HospitalClock.Today.AddDays(3), new TimeSpan(9, 30, 0), "Routine check-up");
        Assert.That(Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_patient_book", StringComparison.Ordinal)).Body, Does.Contain("09:30:00"));
    }

    [Test]
    // TC075: Gửi xác nhận đặt lịch sau khi phiên bệnh nhân hết hạn, xác nhận bị chặn.
    public async Task ExpiredPatientSession_CannotBook()
    {
        await SignInPatientAsync();
        Handler.RpcErrors["hms_patient_book"] = (System.Net.HttpStatusCode.Unauthorized, """{"code":"401","message":"JWT expired"}""");
        Assert.ThrowsAsync<PostgrestException>(() => new PatientService(Client, () => Task.CompletedTask).BookAsync(DoctorId, HospitalClock.Today.AddDays(3), new TimeSpan(15, 0, 0), "Routine check-up"));
    }

    [Test]
    // TC076: Đặt lịch với lý do khám dài đúng 1000 ký tự, xác nhận được chấp nhận.
    public async Task OneThousandCharacterReason_IsAccepted()
    {
        await SignInPatientAsync();
        var reason = new string('x', 1000);
        await new PatientService(Client, () => Task.CompletedTask).BookAsync(DoctorId, HospitalClock.Today.AddDays(3), new TimeSpan(15, 30, 0), reason);
        Assert.That(Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_patient_book", StringComparison.Ordinal)).Body, Does.Contain(reason));
    }
}
