// Function_14: Cập nhật hồ sơ bệnh án.
// Lab2: đủ 6/6 TC; file có 6 lượt NUnit.

using HospitalManagementSystem.Services;

namespace HospitalManagementSystem.NUnitTests;

[TestFixture]
public sealed class Function_14 : Lab2TestBase
{
    [Test]
// TC104: Cập nhật chẩn đoán, toa thuốc và ghi chú của hồ sơ bệnh án.
    public async Task UpdateRecord_UsesSaveRpcAndRetainsVisitLink()
    {
        Handler.RpcResponses["hms_doctor_save_record"] = "[]";
        await SignInDoctorAsync();
        await new DoctorService(Client, () => Task.CompletedTask).SaveRecordAsync(FakeSupabaseHandler.AppointmentId, "Improving", "Five days", "Follow-up", finalize: false);
        var request = Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_doctor_save_record", StringComparison.Ordinal));
        Assert.That(request.Body, Does.Contain("Improving"));
        Assert.That(request.Body, Does.Contain(FakeSupabaseHandler.AppointmentId.ToString()));
    }

    [Test]
// TC106: Thử mở và sửa hồ sơ không được phép truy cập, xác nhận bị từ chối.
    public async Task UnauthorizedUpdate_IsRejectedByRpc()
    {
        await SignInDoctorAsync();
        Handler.RpcErrors["hms_doctor_save_record"] = (System.Net.HttpStatusCode.Forbidden, """{"code":"42501","message":"permission denied"}""");
        var error = Assert.ThrowsAsync<Supabase.Postgrest.Exceptions.PostgrestException>(() => new DoctorService(Client, () => Task.CompletedTask).SaveRecordAsync(FakeSupabaseHandler.AppointmentId, "Edited", null, null, false));
        Assert.That(DoctorService.GetMessage(error!), Does.Contain("quyền truy cập"));
    }

    [Test]
// TC107: Xóa chẩn đoán rồi lưu hồ sơ, xác nhận dữ liệu bắt buộc được kiểm tra.
    public async Task ClearedDiagnosis_IsNotReportedSuccessfulWhenServerRejectsIt()
    {
        await SignInDoctorAsync();
        Handler.RpcErrors["hms_doctor_save_record"] = (System.Net.HttpStatusCode.BadRequest, """{"code":"P0001","message":"HMS: diagnosis is required"}""");
        var error = Assert.ThrowsAsync<Supabase.Postgrest.Exceptions.PostgrestException>(() => new DoctorService(Client, () => Task.CompletedTask).SaveRecordAsync(FakeSupabaseHandler.AppointmentId, "", null, null, true));
        Assert.That(DoctorService.GetMessage(error!), Does.Contain("diagnosis is required"));
    }

    [Test]
    // TC105: Tìm mã hồ sơ bệnh án không tồn tại, xác nhận không tìm thấy.
    public async Task UnknownRecordCode_ReturnsNoRecords()
    {
        await SignInDoctorAsync();
        Handler.RpcResponses["hms_doctor_records"] = "[]";
        var result = await new DoctorService(Client, () => Task.CompletedTask).GetRecordsAsync("REC_NOT_EXIST");
        Assert.That(result, Is.Empty);
        Assert.That(Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_doctor_records", StringComparison.Ordinal)).Body, Does.Contain("REC_NOT_EXIST"));
    }

    [Test]
    // TC108: Hai bác sĩ cùng sửa một hồ sơ; lưu bản cũ sau khi bản mới đã lưu, xác nhận phát hiện xung đột.
    public async Task StaleConcurrentRecordUpdate_IsRejected()
    {
        await SignInDoctorAsync();
        Handler.RpcErrors["hms_doctor_save_record"] = (System.Net.HttpStatusCode.Conflict, """{"code":"40001","message":"concurrent update conflict"}""");
        Assert.ThrowsAsync<Supabase.Postgrest.Exceptions.PostgrestException>(() =>
            new DoctorService(Client, () => Task.CompletedTask).SaveRecordAsync(FakeSupabaseHandler.AppointmentId, "Version B", null, null, false));
    }

    [Test]
    // TC109: Cập nhật toa thuốc dài 10001 ký tự, xác nhận vượt giới hạn và bị từ chối.
    public async Task PrescriptionOverLimit_IsRejected()
    {
        await SignInDoctorAsync();
        Handler.RpcErrors["hms_doctor_save_record"] = (System.Net.HttpStatusCode.BadRequest, """{"code":"P0001","message":"HMS: prescription exceeds 10000 characters"}""");
        Assert.ThrowsAsync<Supabase.Postgrest.Exceptions.PostgrestException>(() =>
            new DoctorService(Client, () => Task.CompletedTask).SaveRecordAsync(FakeSupabaseHandler.AppointmentId, "Diagnosis", new string('x', 10001), null, false));
    }
}
