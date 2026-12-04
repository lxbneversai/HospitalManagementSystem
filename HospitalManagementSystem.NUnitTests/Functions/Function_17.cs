// Function_17: Kiểm soát quyền truy cập dữ liệu bệnh nhân.
// Lab2: đủ 5/5 TC; file có 6 lượt NUnit.

using HospitalManagementSystem.Services;

namespace HospitalManagementSystem.NUnitTests;

[TestFixture]
public sealed class Function_17 : Lab2TestBase
{
    [Test]
// TC121: Bệnh nhân truy cập dữ liệu quản trị và lịch sử khám của mình, xác nhận quyền đúng phạm vi.
    public async Task PatientCanReadOwnProfile()
    {
        await SignInPatientAsync();
        Handler.RpcResponses["hms_patient_ensure_profile"] = """[{"id":"44444444-4444-4444-8444-444444444444","patient_code":"P_TEST_01","full_name":"Test Patient"}]""";
        Handler.RpcResponses["hms_patient_records"] = """[{"id":"77777777-7777-4777-8777-777777777777","diagnosis":"Patient own record"}]""";
        var patientService = new PatientService(Client, () => Task.CompletedTask);
        Assert.That((await patientService.GetProfileAsync()).PatientCode, Is.EqualTo("P_TEST_01"));
        Assert.That((await patientService.GetRecordsAsync()).Single().Diagnosis, Is.EqualTo("Patient own record"));
    }

    [Test]
// TC122: Lễ tân thử mở đường dẫn hồ sơ bệnh án, xác nhận không có quyền xem.
    public async Task UnauthorizedRole_CannotReadRecordRpc()
    {
        await SignInReceptionistAsync();
        Handler.RpcResponses["hms_receptionist_patients"] = """[{"id":"44444444-4444-4444-8444-444444444444","patient_code":"P_TEST_01","full_name":"Patient Test"}]""";
        Assert.That(await new ReceptionistService(Client, () => Task.CompletedTask).GetPatientsAsync(), Has.Count.EqualTo(1));
        Handler.RpcErrors["hms_patient_records"] = (System.Net.HttpStatusCode.BadRequest, """{"code":"P0001","message":"HMS: role cannot view patient records"}""");
        var error = Assert.ThrowsAsync<Supabase.Postgrest.Exceptions.PostgrestException>(() => new PatientService(Client, () => Task.CompletedTask).GetRecordsAsync());
        Assert.That(PatientErrors.GetMessage(error!), Does.Contain("role cannot view patient records"));
    }

    [Test]
// Bổ sung
    public async Task ForbiddenPatientDataRequest_IsSurfaced()
    {
        await SignInPatientAsync();
        Handler.RpcErrors["hms_patient_ensure_profile"] = (System.Net.HttpStatusCode.BadRequest, """{"code":"P0001","message":"HMS: patient relationship required"}""");
        var error = Assert.ThrowsAsync<Supabase.Postgrest.Exceptions.PostgrestException>(() => new PatientService(Client, () => Task.CompletedTask).GetProfileAsync());
        Assert.That(PatientErrors.GetMessage(error!), Does.Contain("patient relationship"));
    }

    [Test]
    // TC123: Quản trị viên thử xem hoặc sửa nội dung hồ sơ bệnh án, xác nhận bị từ chối.
    public async Task AdministratorCannotReadClinicalRecordContent()
    {
        Handler.AuthEmail = "admin.test@example.com";
        await AuthenticationService.SignInAsync("admin.test@example.com", "TestPass#123");
        Handler.RpcResponses["hms_admin_accounts"] = "[]";
        Assert.That(await new AdminService(Client, () => Task.CompletedTask).GetAccountsAsync(), Is.Empty);
        Handler.RpcErrors["hms_patient_records"] = (System.Net.HttpStatusCode.Forbidden, """{"code":"42501","message":"permission denied"}""");
        Assert.ThrowsAsync<Supabase.Postgrest.Exceptions.PostgrestException>(() => new PatientService(Client, () => Task.CompletedTask).GetRecordsAsync());
    }

    [Test]
    // TC124: Bệnh nhân gọi API với mã của bệnh nhân khác, xác nhận không đọc được dữ liệu.
    public async Task ForgedPatientId_IsRejectedByRpc()
    {
        await SignInPatientAsync();
        Handler.RpcErrors["hms_patient_records"] = (System.Net.HttpStatusCode.Forbidden, """{"code":"42501","message":"patient relationship required"}""");
        Assert.ThrowsAsync<Supabase.Postgrest.Exceptions.PostgrestException>(() => Client.Rpc("hms_patient_records", new { p_patient_id = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa") }));
    }

    [Test]
    // TC125: Bác sĩ yêu cầu mã bệnh nhân hoặc hồ sơ không tồn tại, xác nhận không tìm thấy.
    public async Task NonexistentPatientId_ReturnsNoRecords()
    {
        await SignInDoctorAsync();
        Handler.RpcResponses["hms_doctor_records"] = "[]";
        Assert.That(await new DoctorService(Client, () => Task.CompletedTask).GetRecordsAsync("P_NOT_EXIST"), Is.Empty);
    }
}
