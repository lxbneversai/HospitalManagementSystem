using System.Text.Json;
using HospitalManagementSystem.Services;

namespace HospitalManagementSystem.NUnitTests;

[TestFixture]
public sealed class AdminPatientRoleTests : Lab2TestBase
{
    private static readonly Guid AccountId = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa");
    private static readonly Guid ProfileId = Guid.Parse("cccccccc-cccc-4ccc-8ccc-cccccccccccc");

    [TestCase(true)]
    [TestCase(false)]
    public async Task LoadPatientRoleProfiles_ReadsTheLinkStateForTheSelectedAccount(bool linked)
    {
        await SignInAdminAsync();
        Handler.RpcResponses["hms_admin_patient_role_profiles"] =
            $$"""[{"id":"{{ProfileId}}","patient_code":"BN001","full_name":"Bệnh nhân Test","is_linked":{{(linked ? "true" : "false")}}}]""";

        var profiles = await new AdminService(Client, () => Task.CompletedTask).GetPatientRoleProfilesAsync(AccountId);

        var profile = profiles.Single();
        Assert.That(profile.Id, Is.EqualTo(ProfileId));
        Assert.That(profile.IsLinked, Is.EqualTo(linked));
        var request = Handler.Requests.Single(r => r.Url.EndsWith("/rpc/hms_admin_patient_role_profiles", StringComparison.Ordinal));
        using var json = JsonDocument.Parse(request.Body!);
        Assert.That(json.RootElement.GetProperty("p_id").GetGuid(), Is.EqualTo(AccountId));
    }

    [Test]
    public async Task AssignPatientRole_SendsTheAccountAndTheProfileInOneRpc()
    {
        await SignInAdminAsync();
        Handler.RpcResponses["hms_admin_assign_patient_role"] =
            $$"""[{"id":"{{AccountId}}","email":"account@example.test","role":"patient","is_locked":true}]""";

        var result = await new AdminService(Client, () => Task.CompletedTask).AssignPatientRoleAsync(AccountId, ProfileId);

        Assert.That(result.Role, Is.EqualTo("patient"));
        Assert.That(result.IsLocked, Is.True);
        var request = Handler.Requests.Single(r => r.Url.Contains("/rpc/", StringComparison.Ordinal));
        Assert.That(request.Url, Does.EndWith("/rpc/hms_admin_assign_patient_role"));
        using var json = JsonDocument.Parse(request.Body!);
        Assert.That(json.RootElement.GetProperty("p_id").GetGuid(), Is.EqualTo(AccountId));
        Assert.That(json.RootElement.GetProperty("p_profile_id").GetGuid(), Is.EqualTo(ProfileId));
    }
}
