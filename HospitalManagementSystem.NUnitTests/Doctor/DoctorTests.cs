using HospitalManagementSystem.Models.Doctor;
using HospitalManagementSystem.Services;

namespace HospitalManagementSystem.NUnitTests;

[TestFixture]
public sealed class DoctorTests : Lab2TestBase
{
    [Test]
    // TC11: bác sĩ phải xem được chi tiết lịch được phân công, gồm tên bệnh nhân và giờ khám.
    public async Task TC11_DoctorCanViewAssignedAppointmentDetails()
    {
        Handler.AuthEmail = "doctor@example.test";
        _ = await AuthenticationService.SignInAsync("doctor@example.test", "TestPass#123");
        var service = new DoctorService(Client, () => Task.CompletedTask);

        List<DoctorAppointment> appointments = await service.GetAppointmentsAsync();

        Assert.That(appointments, Has.Count.EqualTo(1));
        Assert.That(appointments[0].PatientName, Is.EqualTo("Bệnh nhân Test"));
        Assert.That(appointments[0].Time, Is.EqualTo(new TimeSpan(9, 0, 0)));
        Assert.That(Handler.Requests.Any(r => r.Url.EndsWith("/rpc/hms_doctor_appointments", StringComparison.Ordinal)), Is.True);
    }

    [Test]
    // TC12: lịch được phân công cho bác sĩ khác không được xuất hiện trong danh sách của bác sĩ hiện tại.
    public async Task TC12_DoctorCannotSeeUnassignedAppointment()
    {
        Handler.AuthEmail = "doctor@example.test";
        _ = await AuthenticationService.SignInAsync("doctor@example.test", "TestPass#123");
        Handler.DoctorHasNoAssignedAppointments = true;
        var service = new DoctorService(Client, () => Task.CompletedTask);

        List<DoctorAppointment> appointments = await service.GetAppointmentsAsync();

        Assert.That(appointments, Is.Empty);
        Assert.That(Handler.Requests.Any(r => r.Url.EndsWith("/rpc/hms_doctor_appointments", StringComparison.Ordinal)), Is.True);
    }
}
