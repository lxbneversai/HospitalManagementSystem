// Function_15: Tra cứu hồ sơ bệnh án.
// Lab2: đủ 6/6 TC; file có 6 lượt NUnit.

using HospitalManagementSystem.Services;
using HospitalManagementSystem.Models.Patient;

namespace HospitalManagementSystem.NUnitTests;

[TestFixture]
public sealed class Function_15 : Lab2TestBase
{
    [Test]
// TC110: Bác sĩ tra cứu hồ sơ bệnh án theo mã bệnh nhân và mở một lượt khám.
    public async Task DoctorRecordLookup_PassesPatientQuery()
    {
        Handler.RpcResponses["hms_doctor_records"] = "[]";
        await SignInDoctorAsync();
        await new DoctorService(Client, () => Task.CompletedTask).GetRecordsAsync("BN-TEST01");
        Assert.That(Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_doctor_records", StringComparison.Ordinal)).Body, Does.Contain("BN-TEST01"));
    }

    [Test]
// TC111: Bệnh nhân mở hồ sơ bệnh án thuộc lượt khám của chính mình.
    public async Task PatientRecordLookup_UsesPatientScopedRpc()
    {
        await SignInPatientAsync();
        Handler.RpcResponses["hms_patient_records"] = """[{"id":"77777777-7777-4777-8777-777777777777","appointment_id":"22222222-2222-4222-8222-222222222222","diagnosis":"Check-up"}]""";
        var records = await new PatientService(Client, () => Task.CompletedTask).GetRecordsAsync();
        Assert.That(records.Single().Diagnosis, Is.EqualTo("Check-up"));
    }

    [Test]
// TC112: Bác sĩ tra cứu bằng từ khóa không khớp hồ sơ nào, xác nhận danh sách rỗng.
    public async Task NoMatchingDoctorRecord_ReturnsEmptyList()
    {
        await SignInDoctorAsync();
        Handler.RpcResponses["hms_doctor_records"] = "[]";
        Assert.That(await new DoctorService(Client, () => Task.CompletedTask).GetRecordsAsync("ZZZ-NOT-FOUND"), Is.Empty);
    }

    [Test]
    // TC113: Bệnh nhân đổi mã hồ sơ trên URL sang hồ sơ khác, xác nhận bị từ chối.
    public async Task PatientCannotReadForeignMedicalRecord()
    {
        await SignInPatientAsync();
        Handler.RpcErrors["hms_patient_records"] = (System.Net.HttpStatusCode.Forbidden, """{"code":"42501","message":"permission denied"}""");
        Assert.ThrowsAsync<Supabase.Postgrest.Exceptions.PostgrestException>(() => new PatientService(Client, () => Task.CompletedTask).GetRecordsAsync());
    }

    [Test]
    // TC114: Bác sĩ thử mở hồ sơ của bệnh nhân không thuộc phạm vi được phân công.
    public async Task DoctorNotAssignedToPatient_IsDenied()
    {
        await SignInDoctorAsync();
        Handler.RpcErrors["hms_doctor_records"] = (System.Net.HttpStatusCode.Forbidden, """{"code":"42501","message":"permission denied"}""");
        Assert.ThrowsAsync<Supabase.Postgrest.Exceptions.PostgrestException>(() => new DoctorService(Client, () => Task.CompletedTask).GetRecordsAsync("BN-TEST02"));
    }

    [Test]
    // TC115: Bệnh nhân lọc lịch sử khám từ 01/11 đến 05/11/2026, gồm hai ngày biên.
    public void RecordDateFilter_IncludesBothBoundaryDates()
    {
        var records = new[]
        {
            new PatientMedicalRecord { Date = new DateTime(2026, 10, 31) },
            new PatientMedicalRecord { Date = new DateTime(2026, 11, 1) },
            new PatientMedicalRecord { Date = new DateTime(2026, 11, 5) },
            new PatientMedicalRecord { Date = new DateTime(2026, 11, 6) }
        };
        var filtered = PatientService.FilterRecordsByDateRange(records, new DateTime(2026, 11, 1), new DateTime(2026, 11, 5));
        Assert.That(filtered.Select(r => r.Date.Date), Is.EquivalentTo(new[] { new DateTime(2026, 11, 1), new DateTime(2026, 11, 5) }));
    }
}
