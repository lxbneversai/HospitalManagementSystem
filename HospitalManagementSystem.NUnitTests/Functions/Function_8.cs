// Function_8: Tìm bác sĩ và khung giờ.
// Lab2: đủ 6/6 TC; file có 8 lượt NUnit.

using HospitalManagementSystem.Models.Patient;
using HospitalManagementSystem.Services;

namespace HospitalManagementSystem.NUnitTests;

[TestFixture]
public sealed class Function_8 : Lab2TestBase
{
    [Test]
// TC061: Lọc bác sĩ theo chuyên khoa và mở chi tiết bác sĩ phù hợp.
    public async Task SearchDoctors_ReturnsDoctorRows()
    {
        await SignInPatientAsync();
        Handler.RpcResponses["hms_patient_doctors"] = """[{"id":"33333333-3333-4333-8333-333333333333","full_name":"BS_TEST_01","specialty":"Nội tổng quát"},{"id":"aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa","full_name":"BS_TEST_02","specialty":"Da liễu"}]""";
        var doctors = await new PatientService(Client, () => Task.CompletedTask).GetDoctorsAsync();
        var filtered = PatientService.FilterDoctors(doctors, "Nội tổng quát", "");
        Assert.That(filtered.Single().FullName, Is.EqualTo("BS_TEST_01"));
        Handler.RpcResponses["hms_patient_doctor_schedule"] = """[{"day_of_week":1,"start_time":"08:00:00","end_time":"16:00:00"}]""";
        var schedule = await new PatientService(Client, () => Task.CompletedTask).GetDoctorScheduleAsync(filtered[0].Id);
        Assert.That(schedule.Single().DayLabel, Is.EqualTo("Thứ Hai"));
        Assert.That(schedule.Single().TimeLabel, Is.EqualTo("08:00–16:00"));
        var scheduleRequest = Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_patient_doctor_schedule", StringComparison.Ordinal));
        Assert.That(scheduleRequest.Body, Does.Contain(filtered[0].Id.ToString()));
        Handler.RpcResponses["hms_patient_available_slots"] = """[{"slot_time":"09:00:00"}]""";
        var slots = await new PatientService(Client, () => Task.CompletedTask).GetSlotsAsync(filtered[0].Id, HospitalClock.Today);
        Assert.That(slots, Has.Count.EqualTo(1));
    }

    [Test]
// Bổ sung
    public async Task GetSlots_PassesDoctorAndDate()
    {
        await SignInPatientAsync();
        Handler.RpcResponses["hms_patient_doctor_schedule"] = "[]";
        Handler.RpcResponses["hms_patient_available_slots"] = "[]";
        var date = HospitalClock.Today.AddDays(3);
        await new PatientService(Client, () => Task.CompletedTask).GetSlotsAsync(Guid.Parse("33333333-3333-4333-8333-333333333333"), date);
        var body = Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_patient_available_slots", StringComparison.Ordinal)).Body;
        Assert.That(body, Does.Contain(date.ToString("yyyy-MM-dd")));
        Assert.That(body, Does.Contain("33333333-3333-4333-8333-333333333333"));
    }

    [Test]
// Bổ sung
    public void ExpiredSession_BlocksDoctorSearch()
    {
        var service = new PatientService(Client, () => Task.CompletedTask);
        Assert.ThrowsAsync<InvalidOperationException>(() => service.GetDoctorsAsync());
        Assert.That(Handler.Requests, Is.Empty);
    }

    [Test]
    // TC062: Tra cứu bác sĩ theo tên, xác nhận kết quả tìm kiếm.
    public async Task NameSearch_ReturnsMatchingDoctorRows()
    {
        await SignInPatientAsync();
        Handler.RpcResponses["hms_patient_doctors"] = """[{"id":"33333333-3333-4333-8333-333333333333","full_name":"BS_TEST_01","specialty":"Nội tổng quát"},{"id":"aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa","full_name":"BS_TEST_02","specialty":"Da liễu"}]""";
        var doctors = await new PatientService(Client, () => Task.CompletedTask).GetDoctorsAsync();
        var filtered = PatientService.FilterDoctors(doctors, null, "BS_TEST_01");
        Assert.That(filtered, Has.Count.EqualTo(1));
        Assert.That(filtered[0].FullName, Is.EqualTo("BS_TEST_01"));
    }

    [Test]
    // TC063: Lọc theo chuyên khoa không có bác sĩ, xác nhận không có kết quả.
    public async Task SpecialtyWithoutDoctors_ReturnsEmptyList()
    {
        await SignInPatientAsync();
        Handler.RpcResponses["hms_patient_doctors"] = """[{"id":"33333333-3333-4333-8333-333333333333","full_name":"BS_TEST_01","specialty":"Nội tổng quát"}]""";
        var doctors = await new PatientService(Client, () => Task.CompletedTask).GetDoctorsAsync();
        Assert.That(PatientService.FilterDoctors(doctors, "Da liễu", ""), Is.Empty);
    }

    [Test]
    // TC064: Tìm tên không khớp bác sĩ nào, xác nhận không có kết quả.
    public async Task UnmatchedDoctorKeyword_ReturnsEmptyList()
    {
        await SignInPatientAsync();
        Handler.RpcResponses["hms_patient_doctors"] = """[{"id":"33333333-3333-4333-8333-333333333333","full_name":"BS_TEST_01","specialty":"Nội tổng quát"}]""";
        var doctors = await new PatientService(Client, () => Task.CompletedTask).GetDoctorsAsync();
        Assert.That(PatientService.FilterDoctors(doctors, null, "ZZZ-NOT-FOUND"), Is.Empty);
    }

    [Test]
    // TC065: BS_TEST_09 chưa có lịch tuần này, không hiển thị khung giờ trống.
    public async Task DoctorWithoutWeeklySchedule_HasNoAvailableSlots()
    {
        await SignInPatientAsync();
        Handler.RpcResponses["hms_patient_doctor_schedule"] = "[]";
        Handler.RpcResponses["hms_patient_available_slots"] = "[]";
        var doctorId = Guid.Parse("99999999-9999-4999-8999-999999999999");
        var weekStart = HospitalClock.Today.AddDays(-(((int)HospitalClock.Today.DayOfWeek + 6) % 7));
        var dates = Enumerable.Range(0, 7).Select(offset => weekStart.AddDays(offset)).Where(date => date >= HospitalClock.Today).ToArray();
        var service = new PatientService(Client, () => Task.CompletedTask);
        foreach (var date in dates) Assert.That(await service.GetSlotsAsync(doctorId, date), Is.Empty);
        Assert.That(await service.GetDoctorScheduleAsync(doctorId), Is.Empty);
        Assert.That(Handler.Requests.Count(r => r.Url.EndsWith("/rpc/hms_patient_available_slots", StringComparison.Ordinal)), Is.EqualTo(dates.Length));
    }

    [Test]
    // TC066: BS_TEST_10 đã kín lịch tuần này, không có khung giờ đặt được.
    public async Task FullyBookedWeek_HasNoAvailableSlots()
    {
        await SignInPatientAsync();
        Handler.RpcResponses["hms_patient_doctor_schedule"] = "[" + string.Join(",", Enumerable.Range(1, 7)
            .Select(day => $$"""{"day_of_week":{{day}},"start_time":"08:00:00","end_time":"16:00:00"}""")) + "]";
        Handler.RpcResponses["hms_patient_available_slots"] = "[]";
        var doctorId = Guid.Parse("10101010-1010-4010-8010-101010101010");
        var weekStart = HospitalClock.Today.AddDays(-(((int)HospitalClock.Today.DayOfWeek + 6) % 7));
        var dates = Enumerable.Range(0, 7).Select(offset => weekStart.AddDays(offset)).Where(date => date >= HospitalClock.Today).ToArray();
        var service = new PatientService(Client, () => Task.CompletedTask);
        foreach (var date in dates) Assert.That(await service.GetSlotsAsync(doctorId, date), Is.Empty);
        Assert.That(await service.GetDoctorScheduleAsync(doctorId), Has.Count.EqualTo(7));
        Assert.That(Handler.Requests.Count(r => r.Url.EndsWith("/rpc/hms_patient_available_slots", StringComparison.Ordinal)), Is.EqualTo(dates.Length));
    }
}
