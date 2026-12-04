// Function_18: Nhật ký kiểm toán hồ sơ bệnh án.
// Lab2: đủ 4/4 TC; file có 4 lượt NUnit.

using HospitalManagementSystem.Services;

namespace HospitalManagementSystem.NUnitTests;

[TestFixture]
public sealed class Function_18 : Lab2TestBase
{
    // TC126: Tạo hồ sơ mới cho APT_TEST_01; lưu hồ sơ và yêu cầu ghi audit cùng transaction.
    [Test]
    public async Task CreateRecord_UsesAtomicServerSaveEndpoint()
    {
        Handler.RpcResponses["hms_doctor_save_record"] = "[]";
        await SignInDoctorAsync();
        await new DoctorService(Client, () => Task.CompletedTask).SaveRecordAsync(FakeSupabaseHandler.AppointmentId, "Diagnosis", "Prescription", "Notes", true);
        var request = Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_doctor_save_record", StringComparison.Ordinal));
        Assert.That(request.Method, Is.EqualTo("POST"));
        Assert.That(request.Body, Does.Contain(FakeSupabaseHandler.AppointmentId.ToString()));
        Assert.That(request.Body, Does.Contain("Diagnosis"));
        Assert.That(request.Body, Does.Contain("true"));
        var sql = SaveRecordFunctionSql();
        Assert.That(sql, Does.Contain("insert into public.audit_logs"));
        Assert.That(sql, Does.Contain("auth.uid()"));
        Assert.That(sql, Does.Contain("doctor_record_finalized"));
        Assert.That(sql, Does.Contain("jsonb_build_object('appointment_id',v_appointment.id)"));
    }

    [Test]
    // TC127: Cập nhật chẩn đoán REC_TEST_01; lưu thay đổi qua cùng RPC transaction.
    public async Task UpdateRecord_UsesAtomicServerSaveEndpoint()
    {
        Handler.RpcResponses["hms_doctor_save_record"] = "[]";
        await SignInDoctorAsync();
        await new DoctorService(Client, () => Task.CompletedTask).SaveRecordAsync(FakeSupabaseHandler.AppointmentId, "Updated diagnosis", "Prescription", "Notes", true);
        var request = Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_doctor_save_record", StringComparison.Ordinal));
        Assert.That(request.Method, Is.EqualTo("POST"));
        Assert.That(request.Body, Does.Contain("Updated diagnosis"));
        Assert.That(request.Body, Does.Contain(FakeSupabaseHandler.AppointmentId.ToString()));
        var sql = SaveRecordFunctionSql();
        var auditInsert = sql[sql.IndexOf("insert into public.audit_logs", StringComparison.Ordinal)..];
        Assert.That(auditInsert, Does.Contain("v_record.id,v_record.patient_id,v_user"));
        Assert.That(auditInsert, Does.Not.Contain("diagnosis"));
        Assert.That(auditInsert, Does.Not.Contain("prescription"));
        Assert.That(auditInsert, Does.Not.Contain("treatment_notes"));
    }

    [Test]
// TC128: Mô phỏng lỗi bảng nhật ký rồi lưu hồ sơ, xác nhận giao dịch dữ liệu xử lý nhất quán.
    public async Task AuditTransactionFailure_IsReturnedAsSaveFailure()
    {
        await SignInDoctorAsync();
        Handler.RpcErrors["hms_doctor_save_record"] = (System.Net.HttpStatusCode.InternalServerError, """{"code":"40001","message":"audit insert failed"}""");
        Assert.ThrowsAsync<Supabase.Postgrest.Exceptions.PostgrestException>(() => new DoctorService(Client, () => Task.CompletedTask).SaveRecordAsync(FakeSupabaseHandler.AppointmentId, "Diagnosis", null, null, true));
        var sql = SaveRecordFunctionSql();
        Assert.That(sql, Does.Contain("insert into public.medical_records"));
        Assert.That(sql, Does.Contain("insert into public.audit_logs"));
        Assert.That(sql, Does.Not.Contain("exception when"));
    }

    [Test]
// TC129: Bác sĩ thử sửa hoặc xóa nhật ký kiểm toán, xác nhận thao tác bị cấm.
    public void AuditMutationRpc_IsNotExposedByDoctorService()
    {
        var publicMethods = typeof(DoctorService).GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
        Assert.That(publicMethods.Any(m => m.Name.Contains("Audit", StringComparison.OrdinalIgnoreCase) && (m.Name.Contains("Delete") || m.Name.Contains("Update"))), Is.False);
        var patientSql = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "database", "003_patient_module.sql"));
        var policyStart = patientSql.IndexOf("create policy hms_audit_logs_rpc_only", StringComparison.OrdinalIgnoreCase);
        Assert.That(policyStart, Is.GreaterThanOrEqualTo(0), "Direct access to audit_logs must be explicitly denied.");
        var policyEnd = patientSql.IndexOf(';', policyStart);
        var policy = patientSql[policyStart..(policyEnd + 1)];
        Assert.That(policy, Does.Contain("as restrictive for all to authenticated"));
        Assert.That(policy, Does.Contain("using (false) with check (false)"));
    }

    private static string SaveRecordFunctionSql()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "database", "004_doctor_module.sql");
        var migration = File.ReadAllText(path);
        var start = migration.IndexOf("create or replace function public.hms_doctor_save_record", StringComparison.OrdinalIgnoreCase);
        Assert.That(start, Is.GreaterThanOrEqualTo(0), "Migration must define the medical-record save function.");
        var end = migration.IndexOf("$$;", start, StringComparison.Ordinal);
        Assert.That(end, Is.GreaterThan(start), "Save function body must be closed.");
        return migration[start..(end + 3)];
    }
}
