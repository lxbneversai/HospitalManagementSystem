// Function_5: Thông tin bệnh nhân.
// Lab2: đủ 9/9 TC; file có 12 lượt NUnit.

using HospitalManagementSystem.Services;
using HospitalManagementSystem.Models.Receptionist;
using Supabase.Postgrest.Exceptions;
using System.Text.Json;

namespace HospitalManagementSystem.NUnitTests;

[TestFixture]
public sealed class Function_5 : Lab2TestBase
{
    [Test]
    // Bổ sung
    public async Task PatientProfile_IsLoadedThroughOwnProfileRpc()
    {
        await SignInPatientAsync();
        Handler.RpcResponses["hms_patient_ensure_profile"] = """[{"id":"44444444-4444-4444-8444-444444444444","patient_code":"BN-TEST","full_name":"Test Patient","gender":"Nam","phone":"0912345678"}]""";
        var profile = await new PatientService(Client, () => Task.CompletedTask).GetProfileAsync();
        Assert.That(profile.PatientCode, Is.EqualTo("BN-TEST"));
    }

    [Test]
// TC037: Bệnh nhân cập nhật số điện thoại và địa chỉ của mình, xác nhận lưu sau tải lại.
    public async Task ValidPatientProfileUpdate_NormalizesPhoneAndSaves()
    {
        await SignInPatientAsync();
        var service = new PatientService(Client, () => Task.CompletedTask);
        await service.UpdateProfileAsync("091 234 5678", "patient@example.test", "Test Street");
        var request = Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_patient_update_profile", StringComparison.Ordinal));
        Assert.That(request.Body, Does.Contain("0912345678"));
        var reloaded = await service.GetProfileAsync();
        Assert.That(reloaded.Phone, Is.EqualTo("0912345678"));
        Assert.That(reloaded.Address, Is.EqualTo("Test Street"));
    }

    // TC038: Bệnh nhân nhập số điện thoại chứa chữ, xác nhận thông tin cũ được giữ nguyên.
    [TestCase("ABC", "patient@example.test", "address")]
    // Bổ sung
    [TestCase("0912345678", "not-an-email", "address")]
    // Bổ sung
    [TestCase("0912345678", "patient@example.test", "<long>")]
    public async Task InvalidPatientProfile_IsRejectedBeforeRpc(string phone, string email, string address)
    {
        await SignInPatientAsync();
        if (address == "<long>") address = new string('x', 501);
        Assert.ThrowsAsync<ArgumentException>(() => new PatientService(Client, () => Task.CompletedTask).UpdateProfileAsync(phone, email, address));
        Assert.That(Handler.Requests.Any(r => r.Url.EndsWith("/rpc/hms_patient_update_profile", StringComparison.Ordinal)), Is.False);
    }

    [Test]
    // TC039: Lễ tân tìm bằng số điện thoại mới và tạo hồ sơ bệnh nhân.
    public async Task ReceptionistCreatesPatient_WhenSearchHasNoExistingPhone()
    {
        await SignInReceptionistAsync();
        Handler.RpcResponses["hms_receptionist_patients"] = "[]";
        var existing = await new ReceptionistService(Client, () => Task.CompletedTask).GetPatientsAsync();
        Assert.That(ReceptionistService.FilterPatients(existing, "0988888888"), Is.Empty);
        Handler.RpcResponses["hms_receptionist_create_patient"] = """[{"id":"44444444-4444-4444-8444-444444444444","full_name":"New Patient","phone":"0988888888","gender":"Nam"}]""";
        var created = await new ReceptionistService(Client, () => Task.CompletedTask).CreatePatientAsync(
            "New Patient", new DateTime(2000, 1, 1), "Nam", "0988888888", null, "Test Street", null);
        Assert.That(created.FullName, Is.EqualTo("New Patient"));
        Assert.That(Handler.Requests.Any(r => r.Url.EndsWith("/rpc/hms_receptionist_create_patient", StringComparison.Ordinal)), Is.True);
    }

    [Test]
    // TC040: Bác sĩ tìm bệnh nhân theo mã và cập nhật địa chỉ hồ sơ.
    public async Task DoctorUpdatesPatientAddress_UsesScopedRpc()
    {
        await SignInDoctorAsync();
        Handler.RpcResponses["hms_doctor_patients"] = """[{"id":"44444444-4444-4444-8444-444444444444","patient_code":"BN-TEST01","full_name":"Test Patient"}]""";
        var matches = await new DoctorService(Client, () => Task.CompletedTask).GetPatientsAsync("BN-TEST01");
        Assert.That(matches.Single().PatientCode, Is.EqualTo("BN-TEST01"));
        Handler.RpcResponses["hms_doctor_update_patient"] = "[]";
        await new DoctorService(Client, () => Task.CompletedTask).UpdatePatientAsync(
            Guid.Parse("44444444-4444-4444-8444-444444444444"), "0912345678", null, "Updated address");
        var request = Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_doctor_update_patient", StringComparison.Ordinal));
        Assert.That(request.Body, Does.Contain("Updated address"));
    }

    [Test]
    public async Task ReceptionistUpdate_SendsOriginalProfileAndRequestedChanges()
    {
        await SignInReceptionistAsync();
        const string row = """[{"id":"44444444-4444-4444-8444-444444444444","full_name":"Test Patient","date_of_birth":"2000-01-01","gender":"Nữ","phone":"0912345678","address":"Previous address","medical_history":"Prior history"}]""";
        Handler.RpcResponses["hms_receptionist_patients"] = row;
        Handler.RpcResponses["hms_receptionist_update_patient"] = row;
        var service = new ReceptionistService(Client, () => Task.CompletedTask);
        var patient = (await service.GetPatientsAsync()).Single();
        await service.UpdatePatientAsync(patient, patient.FullName, patient.DateOfBirth, patient.Gender,
            patient.Phone, patient.Email, "New address", patient.MedicalHistory);

        var request = Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_receptionist_update_patient", StringComparison.Ordinal));
        using var json = JsonDocument.Parse(request.Body!);
        var requestBody = json.RootElement;
        var original = requestBody.GetProperty("p_expected_profile");
        Assert.Multiple(() =>
        {
            Assert.That(requestBody.GetProperty("p_id").GetGuid(), Is.EqualTo(patient.Id));
            Assert.That(requestBody.GetProperty("p_address").GetString(), Is.EqualTo("New address"));
            Assert.That(original.GetProperty("address").GetString(), Is.EqualTo("Previous address"));
            Assert.That(original.GetProperty("date_of_birth").GetString(), Is.EqualTo("2000-01-01"));
            Assert.That(original.GetProperty("medical_history").GetString(), Is.EqualTo("Prior history"));
        });
    }

    [Test]
    // TC041: Tạo hồ sơ bệnh nhân khi thiếu trường bắt buộc, xác nhận chặn lưu.
    public async Task ReceptionistMissingRequiredPatientFields_IsRejected()
    {
        await SignInReceptionistAsync();
        var service = new ReceptionistService(Client, () => Task.CompletedTask);
        Assert.ThrowsAsync<ArgumentException>(() => service.CreatePatientAsync(
            "", new DateTime(2000, 1, 1), "Nam", "0912345678", null, null, null));
        Assert.That(Handler.Requests.Any(r => r.Url.EndsWith("/rpc/hms_receptionist_create_patient", StringComparison.Ordinal)), Is.False);
    }

    [Test]
    // TC042: Giả mạo sửa mã bệnh nhân hoặc tiền sử, xác nhận trường được bảo vệ.
    public async Task PatientProfileUpdate_DoesNotSendProtectedFields()
    {
        await SignInPatientAsync();
        await new PatientService(Client, () => Task.CompletedTask).UpdateProfileAsync("0912345678", "patient@example.test", "Address");
        var request = Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_patient_update_profile", StringComparison.Ordinal));
        Assert.That(request.Body, Does.Not.Contain("patient_code"));
        Assert.That(request.Body, Does.Not.Contain("medical_history"));
    }

    [Test]
    // TC043: Lễ tân tìm từ khóa không khớp bệnh nhân nào, xác nhận không có kết quả.
    public async Task PatientSearchWithoutMatches_ReturnsEmptyList()
    {
        await SignInReceptionistAsync();
        Handler.RpcResponses["hms_receptionist_patients"] = """[{"id":"44444444-4444-4444-8444-444444444444","patient_code":"BN-TEST01","full_name":"Existing Patient","phone":"0900000001"}]""";
        var patients = await new ReceptionistService(Client, () => Task.CompletedTask).GetPatientsAsync();
        Assert.That(ReceptionistService.FilterPatients(patients, "ZZZ-NOT-FOUND"), Is.Empty);
    }

    [Test]
    // TC044: Cập nhật số điện thoại bệnh nhân gồm 10 chữ số, xác nhận được chấp nhận.
    public async Task TenDigitPhone_IsAccepted()
    {
        await SignInPatientAsync();
        var profile = await new PatientService(Client, () => Task.CompletedTask).UpdateProfileAsync("0911111111", "patient@example.test", "Address");
        Assert.That(Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_patient_update_profile", StringComparison.Ordinal)).Body, Does.Contain("0911111111"));
    }

    [Test]
    // TC045: Cập nhật số điện thoại chỉ có 9 chữ số, xác nhận bị từ chối.
    public async Task NineDigitPhone_IsRejected()
    {
        await SignInPatientAsync();
        Assert.ThrowsAsync<ArgumentException>(() => new PatientService(Client, () => Task.CompletedTask).UpdateProfileAsync("091234567", "patient@example.test", "Address"));
    }
}
