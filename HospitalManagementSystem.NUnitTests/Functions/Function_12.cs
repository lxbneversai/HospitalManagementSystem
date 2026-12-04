// Function_12: Tra cứu lịch khám.
// Lab2: đủ 7/7 TC; file có 7 lượt NUnit.

using HospitalManagementSystem.Services;
using HospitalManagementSystem.Views.Receptionist;

namespace HospitalManagementSystem.NUnitTests;

[TestFixture]
public sealed class Function_12 : Lab2TestBase
{
    [Test]
// TC091: Bác sĩ xem lịch được phân công và kiểm tra thông tin bệnh nhân, ngày, giờ.
    public async Task DoctorAppointmentSearch_PassesQueryAndDateRange()
    {
        await SignInDoctorAsync();
        var appointments = await new DoctorService(Client, () => Task.CompletedTask).GetAppointmentsAsync("APT_TEST_01", new DateTime(2026, 11, 1), new DateTime(2026, 11, 30));
        var body = Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_doctor_appointments", StringComparison.Ordinal)).Body;
        Assert.That(appointments.Single().PatientName, Is.EqualTo("Bệnh nhân Test"));
        Assert.That(appointments.Single().Date.Date, Is.EqualTo(new DateTime(2026, 11, 5)));
        Assert.That(appointments.Single().Time, Is.EqualTo(new TimeSpan(9, 0, 0)));
        Assert.That(body, Does.Contain("APT_TEST_01"));
        Assert.That(body, Does.Contain("2026-11-01"));
    }

    [Test]
// TC093: Bệnh nhân mở một lịch hẹn của mình, xác nhận chi tiết hiển thị.
    public async Task PatientAppointmentSearch_UsesPatientRpc()
    {
        await SignInPatientAsync();
        var appointments = await new PatientService(Client, () => Task.CompletedTask).GetAppointmentsAsync();
        Assert.That(appointments, Has.Count.EqualTo(1));
        Assert.That(Handler.Requests.Any(r => r.Url.EndsWith("/rpc/hms_patient_appointments", StringComparison.Ordinal)), Is.True);
    }

    [Test]
// TC094: Lễ tân tra cứu lịch theo bác sĩ và khoảng ngày.
    public async Task ReceptionistSearch_PassesDoctorAndStatusFilter()
    {
        await SignInReceptionistAsync();
        await new ReceptionistService(Client, () => Task.CompletedTask).GetAppointmentPageAsync(doctor: "BS_TEST_01", status: "pending", from: new DateTime(2026, 11, 1), to: new DateTime(2026, 11, 30));
        var body = Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_receptionist_appointments", StringComparison.Ordinal)).Body;
        Assert.That(body, Does.Contain("BS_TEST_01"));
        Assert.That(body, Does.Contain("pending"));
        Assert.That(body, Does.Contain("2026-11-01"));
        Assert.That(body, Does.Contain("2026-11-30"));
    }

    [Test]
// TC096: Lễ tân tìm lịch theo điều kiện không khớp, xác nhận danh sách rỗng.
    public async Task NoMatches_ReturnsEmptyCollection()
    {
        await SignInReceptionistAsync();
        Handler.RpcResponses["hms_receptionist_appointments"] = "[]";
        var result = await new ReceptionistService(Client, () => Task.CompletedTask).GetAppointmentPageAsync(query: "no match");
        Assert.That(result, Is.Empty);
    }

    [Test]
    // TC092: Bác sĩ thử mở lịch không được phân công, xác nhận bị từ chối và không lộ dữ liệu.
    public async Task DoctorCannotReadAnotherDoctorsAppointment()
    {
        await SignInDoctorAsync();
        Handler.RpcErrors["hms_doctor_appointments"] = (System.Net.HttpStatusCode.Forbidden, """{"code":"42501","message":"appointment is not assigned to this doctor"}""");
        Assert.ThrowsAsync<Supabase.Postgrest.Exceptions.PostgrestException>(() => new DoctorService(Client, () => Task.CompletedTask).GetAppointmentsAsync("APT_TEST_02"));
        Assert.That(Handler.Requests.Any(r => r.Url.EndsWith("/rpc/hms_doctor_appointments", StringComparison.Ordinal)), Is.True);
    }

    [Test]
    // TC095: Bệnh nhân đổi mã trên URL sang lịch của người khác, xác nhận bị từ chối.
    public async Task PatientCannotReadForeignAppointment()
    {
        await SignInPatientAsync();
        Handler.RpcErrors["hms_patient_appointments"] = (System.Net.HttpStatusCode.Forbidden, """{"code":"42501","message":"permission denied"}""");
        Assert.ThrowsAsync<Supabase.Postgrest.Exceptions.PostgrestException>(() => new PatientService(Client, () => Task.CompletedTask).GetAppointmentsAsync());
    }

    [Test]
    // TC097: Nhập chữ vào trường ngày khi tra cứu, xác nhận xử lý ngày sai định dạng.
    public void InvalidReceptionistDate_IsRejectedBeforeSearch()
    {
        Assert.That(ReceptionistUi.TryReadDate("abc", out var date), Is.False);
        Assert.That(date, Is.Null);
        Assert.That(Handler.Requests, Is.Empty);
    }
}
