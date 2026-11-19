using System.Text.Json;
using HospitalManagementSystem.Services;
using HospitalManagementSystem.Views.Receptionist;

namespace HospitalManagementSystem.NUnitTests;

[TestFixture]
public sealed class ReceptionistTests : Lab2TestBase
{
    [Test]
    public async Task AppointmentFiltersAndBatchUseTheDatabaseContract()
    {
        Handler.AuthEmail = "receptionist@example.test";
        await AuthenticationService.SignInAsync(Handler.AuthEmail, "TestPass#123");
        var service = new ReceptionistService(Client, () => Task.CompletedTask);

        var date = new DateTime(2026, 11, 5);
        var rows = await service.GetAppointmentPageAsync("BN-TEST", "BS001", "confirmed", date, date, offset: 50);
        var appointment = rows.Single();
        Assert.That(appointment.CanCancel, Is.True);
        Assert.That(appointment.Time, Is.EqualTo(new TimeSpan(9, 0, 0)));
        using var filter = JsonDocument.Parse(Handler.Requests.Last().Body!);
        Assert.That(filter.RootElement.GetProperty("p_from").GetString(), Is.EqualTo("2026-11-05"));
        Assert.That(filter.RootElement.GetProperty("p_offset").GetInt32(), Is.EqualTo(50));

        await service.CancelAppointmentsAsync([appointment.Id], " Bác sĩ nghỉ ");

        using var change = JsonDocument.Parse(Handler.Requests.Last().Body!);
        Assert.That(change.RootElement.GetProperty("p_ids")[0].GetGuid(), Is.EqualTo(appointment.Id));
        Assert.That(change.RootElement.GetProperty("p_target").GetString(), Is.EqualTo("cancelled"));
        Assert.That(change.RootElement.GetProperty("p_reason").GetString(), Is.EqualTo("Bác sĩ nghỉ"));
    }

    [Test, Apartment(ApartmentState.STA)]
    public void ReceptionistPagesLoadTheirWpfResources()
    {
        var application = new App();
        application.InitializeComponent();
        var shell = new ReceptionistShell(new ReceptionistService(Client, () => Task.CompletedTask));

        Assert.That(new HomePage(shell).FindName("WelcomeText"), Is.Not.Null);
        Assert.That(new PatientsPage(shell).FindName("PatientsTable"), Is.Not.Null);
        Assert.That(new AppointmentSearchPage(shell).FindName("AppointmentsTable"), Is.Not.Null);
        Assert.That(new ConfirmAppointmentsPage(shell).FindName("PendingTable"), Is.Not.Null);
        Assert.That(new CancelAppointmentsPage(shell).FindName("CancellableTable"), Is.Not.Null);
    }
}
