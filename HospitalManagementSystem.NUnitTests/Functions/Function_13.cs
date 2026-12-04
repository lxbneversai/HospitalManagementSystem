// Function_13: Tạo hồ sơ bệnh án.
// Lab2: đủ 6/6 TC; file có 6 lượt NUnit.

using HospitalManagementSystem.Services;

namespace HospitalManagementSystem.NUnitTests;

[TestFixture]
public sealed class Function_13 : Lab2TestBase
{
    private static readonly Guid AppointmentId = FakeSupabaseHandler.AppointmentId;

    [Test]
// TC098: Bác sĩ tạo hồ sơ bệnh án cho lượt khám và lưu chẩn đoán, toa thuốc, ghi chú.
    public async Task FinalRecord_IsSavedWithVisitIdAndClinicalFields()
    {
        Handler.RpcResponses["hms_doctor_save_record"] = "[]";
        Handler.AuthEmail = "doctor@example.test";
        await SignInDoctorAsync();
        await new DoctorService(Client, () => Task.CompletedTask).SaveRecordAsync(AppointmentId, "Acute pharyngitis", "Paracetamol 500 mg", "Rest", finalize: true);
        var body = Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_doctor_save_record", StringComparison.Ordinal)).Body;
        Assert.That(body, Does.Contain(AppointmentId.ToString()));
        Assert.That(body, Does.Contain("Acute pharyngitis"));
        Assert.That(body, Does.Contain("true"));
    }

    [Test]
// TC099: Lưu hồ sơ bệnh án còn thiếu dữ liệu dưới dạng bản nháp.
    public async Task DraftRecord_IsSavedWithoutFinalizingVisit()
    {
        Handler.RpcResponses["hms_doctor_save_record"] = "[]";
        await SignInDoctorAsync();
        await new DoctorService(Client, () => Task.CompletedTask).SaveRecordAsync(AppointmentId, "Pending lab result", null, "Wait for lab result", finalize: false);
        Assert.That(Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_doctor_save_record", StringComparison.Ordinal)).Body, Does.Contain("false"));
    }

    [Test]
// TC101: Tạo hồ sơ cho bệnh nhân vãng lai nhưng không có lượt khám hợp lệ, xác nhận bị từ chối.
    public async Task InvalidVisitResponse_IsSurfaced()
    {
        await SignInDoctorAsync();
        Handler.RpcErrors["hms_doctor_save_record"] = (System.Net.HttpStatusCode.BadRequest, """{"code":"P0001","message":"HMS: confirmed appointment required"}""");
        var error = Assert.ThrowsAsync<Supabase.Postgrest.Exceptions.PostgrestException>(() => new DoctorService(Client, () => Task.CompletedTask).SaveRecordAsync(Guid.Empty, "Diagnosis", null, null, true));
        Assert.That(DoctorService.GetMessage(error!), Does.Contain("confirmed appointment"));
    }

    [Test]
    // TC100: Lưu hồ sơ bệnh án khi bỏ trống chẩn đoán, xác nhận bị chặn.
    public async Task EmptyDiagnosis_IsRejectedByServer()
    {
        await SignInDoctorAsync();
        Handler.RpcErrors["hms_doctor_save_record"] = (System.Net.HttpStatusCode.BadRequest, """{"code":"P0001","message":"HMS: diagnosis is required"}""");
        Assert.ThrowsAsync<Supabase.Postgrest.Exceptions.PostgrestException>(() =>
            new DoctorService(Client, () => Task.CompletedTask).SaveRecordAsync(AppointmentId, "", "Paracetamol 500 mg", "Rest", true));
    }

    [Test]
    // TC102: Tạo hồ sơ mới cho lượt khám đã có hồ sơ, xác nhận không tạo trùng.
    public async Task ExistingMedicalRecord_PreventsDuplicateCreation()
    {
        await SignInDoctorAsync();
        Handler.RpcErrors["hms_doctor_save_record"] = (System.Net.HttpStatusCode.Conflict, """{"code":"23505","message":"record already exists"}""");
        Assert.ThrowsAsync<Supabase.Postgrest.Exceptions.PostgrestException>(() =>
            new DoctorService(Client, () => Task.CompletedTask).SaveRecordAsync(AppointmentId, "Cough", null, null, true));
    }

    [Test]
    // TC103: Lưu hồ sơ có chẩn đoán đúng giới hạn 5000 ký tự, xác nhận được chấp nhận.
    public async Task FiveThousandCharacterDiagnosis_IsAccepted()
    {
        await SignInDoctorAsync();
        Handler.RpcResponses["hms_doctor_save_record"] = "[]";
        var diagnosis = new string('x', 5000);
        await new DoctorService(Client, () => Task.CompletedTask).SaveRecordAsync(AppointmentId, diagnosis, "Paracetamol 500 mg", "Rest", true);
        Assert.That(Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_doctor_save_record", StringComparison.Ordinal)).Body, Does.Contain(diagnosis));
    }
}
