// Function_11: Hủy lịch khám.
// Lab2: đủ 8/8 TC; file có 9 lượt NUnit.

using HospitalManagementSystem.Services;
using HospitalManagementSystem.Models.Patient;

namespace HospitalManagementSystem.NUnitTests;

[TestFixture]
public sealed class Function_11 : Lab2TestBase
{
    [Test]
// TC083: Bệnh nhân hủy lịch của mình kèm lý do hợp lệ.
    public async Task PatientCancellation_SendsReason()
    {
        await SignInPatientAsync();
        await new PatientService(Client, () => Task.CompletedTask).CancelAsync(FakeSupabaseHandler.AppointmentId, "Cannot attend");
        Assert.That(Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_patient_cancel", StringComparison.Ordinal)).Body, Does.Contain("Cannot attend"));
    }

    [Test]
// TC089: Lễ tân hủy hàng loạt lịch của một bác sĩ trong một ngày.
    public async Task ReceptionistBatchCancellation_UsesCancellationTarget()
    {
        await SignInReceptionistAsync();
        var secondAppointmentId = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa");
        Handler.RpcResponses["hms_receptionist_change_appointments"] = $$"""[{"id":"{{FakeSupabaseHandler.AppointmentId}}"},{"id":"{{secondAppointmentId}}"}]""";
        await new ReceptionistService(Client, () => Task.CompletedTask).CancelAppointmentsAsync([FakeSupabaseHandler.AppointmentId, secondAppointmentId], "Doctor unavailable");
        var body = Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_receptionist_change_appointments", StringComparison.Ordinal)).Body;
        Assert.That(body, Does.Contain("cancelled"));
        Assert.That(body, Does.Contain("Doctor unavailable"));
        Assert.That(body, Does.Contain(secondAppointmentId.ToString()));
    }

    [TestCase("")]
    // Bổ sung
    [TestCase("   ")]
// TC090: Hủy lịch nhưng bỏ trống lý do, xác nhận chặn thao tác.
    public void MissingCancellationReason_IsRejected(string reason)
    {
        Assert.ThrowsAsync<ArgumentException>(() => new ReceptionistService(Client, () => Task.CompletedTask).CancelAppointmentsAsync([FakeSupabaseHandler.AppointmentId], reason));
        Assert.That(Handler.Requests, Is.Empty);
    }

    [Test]
// TC086: Bệnh nhân hủy lịch sau giờ khám một phút, xác nhận bị từ chối.
    public async Task PastVisitCancellation_IsRejectedByServer()
    {
        await SignInPatientAsync();
        var visitOneMinuteAgo = HospitalClock.Now.AddMinutes(-1);
        var pastAppointment = new PatientAppointment { Date = visitOneMinuteAgo.Date, Time = visitOneMinuteAgo.TimeOfDay, Status = "confirmed" };
        Assert.That(pastAppointment.CanCancel, Is.False);
        Handler.RpcErrors["hms_patient_cancel"] = (System.Net.HttpStatusCode.BadRequest, """{"code":"P0001","message":"HMS: cancellation period has ended"}""");
        var error = Assert.ThrowsAsync<Supabase.Postgrest.Exceptions.PostgrestException>(() => new PatientService(Client, () => Task.CompletedTask).CancelAsync(FakeSupabaseHandler.AppointmentId, "Late request"));
        Assert.That(PatientErrors.GetMessage(error!), Does.Contain("cancellation period"));
    }

    [Test]
    // TC084: Lễ tân hủy lịch hẹn và nhập lý do, xác nhận lịch được hủy.
    public async Task ReceptionistCancelsOneAppointment_WithReason()
    {
        await SignInReceptionistAsync();
        Handler.RpcResponses["hms_receptionist_change_appointments"] = $$"""[{"id":"{{FakeSupabaseHandler.AppointmentId}}"}]""";
        await new ReceptionistService(Client, () => Task.CompletedTask).CancelAppointmentsAsync([FakeSupabaseHandler.AppointmentId], "Doctor on leave");
        var body = Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_receptionist_change_appointments", StringComparison.Ordinal)).Body;
        Assert.That(body, Does.Contain("Doctor on leave"));
        Assert.That(body, Does.Contain("cancelled"));
    }

    [Test]
    // TC085: Bệnh nhân hủy lịch trước giờ khám một phút, xác nhận được phép hủy.
    public async Task OneMinuteBeforeVisit_CancellationIsSent()
    {
        await SignInPatientAsync();
        var visitOneMinuteAhead = HospitalClock.Now.AddMinutes(1);
        var upcomingAppointment = new PatientAppointment { Date = visitOneMinuteAhead.Date, Time = visitOneMinuteAhead.TimeOfDay, Status = "confirmed" };
        Assert.That(upcomingAppointment.CanCancel, Is.True);
        await new PatientService(Client, () => Task.CompletedTask).CancelAsync(FakeSupabaseHandler.AppointmentId, "Cannot attend");
        Assert.That(Handler.Requests.Any(r => r.Url.EndsWith("/rpc/hms_patient_cancel", StringComparison.Ordinal)), Is.True);
    }

    [Test]
    // TC087: Hủy lịch từ trang danh sách cũ, xác nhận xử lý trạng thái đã thay đổi.
    public async Task AlreadyCancelledAppointment_IsRejected()
    {
        await SignInPatientAsync();
        Handler.RpcErrors["hms_patient_cancel"] = (System.Net.HttpStatusCode.BadRequest, """{"code":"P0001","message":"HMS: appointment was already cancelled or completed"}""");
        Assert.ThrowsAsync<Supabase.Postgrest.Exceptions.PostgrestException>(() =>
            new PatientService(Client, () => Task.CompletedTask).CancelAsync(FakeSupabaseHandler.AppointmentId, "Duplicate cancel"));
    }

    [Test]
    // TC088: Bệnh nhân gửi yêu cầu hủy lịch của người khác, xác nhận bị từ chối quyền.
    public async Task ForeignPatientAppointment_CannotBeCancelled()
    {
        await SignInPatientAsync();
        Handler.RpcErrors["hms_patient_cancel"] = (System.Net.HttpStatusCode.Forbidden, """{"code":"42501","message":"permission denied"}""");
        Assert.ThrowsAsync<Supabase.Postgrest.Exceptions.PostgrestException>(() =>
            new PatientService(Client, () => Task.CompletedTask).CancelAsync(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa"), "Forged request"));
    }
}
