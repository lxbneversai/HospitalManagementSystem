// Function_10: Xác nhận lịch khám.
// Lab2: đủ 5/5 TC; file có 6 lượt NUnit.

using HospitalManagementSystem.Models.Patient;
using HospitalManagementSystem.Services;

namespace HospitalManagementSystem.NUnitTests;

[TestFixture]
public sealed class Function_10 : Lab2TestBase
{
    private static readonly Guid AppointmentId = FakeSupabaseHandler.AppointmentId;

    [Test]
// TC078: Lễ tân xác nhận một lịch hẹn đang chờ, xác nhận trạng thái được cập nhật.
    public async Task ConfirmAppointment_SendsTargetStatus()
    {
        await SignInReceptionistAsync();
        Handler.RpcResponses["hms_receptionist_change_appointments"] = $$"""[{"id":"{{AppointmentId}}"}]""";
        await new ReceptionistService(Client, () => Task.CompletedTask).ConfirmAppointmentsAsync([AppointmentId]);
        Assert.That(Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_receptionist_change_appointments", StringComparison.Ordinal)).Body, Does.Contain("confirmed"));
    }

    [Test]
// TC079: Lễ tân xác nhận hàng loạt hai lịch hẹn, xác nhận cả hai được xử lý.
    public async Task ConfirmMultipleAppointments_SendsEveryId()
    {
        await SignInReceptionistAsync();
        var second = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa");
        Handler.RpcResponses["hms_receptionist_change_appointments"] = $$"""[{"id":"{{AppointmentId}}"},{"id":"{{second}}"}]""";
        await new ReceptionistService(Client, () => Task.CompletedTask).ConfirmAppointmentsAsync([AppointmentId, second]);
        Assert.That(Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_receptionist_change_appointments", StringComparison.Ordinal)).Body, Does.Contain(second.ToString()));
    }

    [Test]
// Bổ sung
    public void EmptyConfirmationBatch_IsRejectedBeforeRpc()
    {
        Assert.ThrowsAsync<ArgumentException>(() => new ReceptionistService(Client, () => Task.CompletedTask).ConfirmAppointmentsAsync(Array.Empty<Guid>()));
        Assert.That(Handler.Requests, Is.Empty);
    }

    [Test]
// TC080: Xác nhận lịch từ danh sách cũ khi trạng thái đã thay đổi, xác nhận xử lý xung đột.
    public async Task IncompleteConfirmationResponse_IsNotReportedAsSuccess()
    {
        await SignInReceptionistAsync();
        Handler.RpcResponses["hms_receptionist_change_appointments"] = "[]";
        Assert.ThrowsAsync<InvalidOperationException>(() => new ReceptionistService(Client, () => Task.CompletedTask).ConfirmAppointmentsAsync([AppointmentId]));
    }

    [Test]
    // TC081: Xác nhận lịch từ danh sách cũ khi lịch không còn hợp lệ, xác nhận bị từ chối.
    public async Task CancelledAppointment_CannotBeConfirmed()
    {
        await SignInReceptionistAsync();
        Handler.RpcErrors["hms_receptionist_change_appointments"] = (System.Net.HttpStatusCode.BadRequest, """{"code":"P0001","message":"HMS: appointment was cancelled by patient"}""");
        var error = Assert.ThrowsAsync<Supabase.Postgrest.Exceptions.PostgrestException>(() =>
            new ReceptionistService(Client, () => Task.CompletedTask).ConfirmAppointmentsAsync([AppointmentId]));
        Assert.That(ReceptionistErrors.GetMessage(error!), Does.Contain("cancelled by patient"));
    }

    [Test]
// TC082: Tra cứu mã lịch hẹn không còn tồn tại, xác nhận không tìm thấy.
    public async Task DeletedAppointment_ReturnsNoUpdatedRecord()
    {
        await SignInReceptionistAsync();
        Handler.RpcResponses["hms_receptionist_appointments"] = "[]";
        var result = await new ReceptionistService(Client, () => Task.CompletedTask).GetAppointmentPageAsync(query: "APT_NOT_FOUND");
        Assert.That(result, Is.Empty);
    }
}
