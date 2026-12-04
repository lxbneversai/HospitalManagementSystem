using Supabase;
using HospitalManagementSystem.Services;

namespace HospitalManagementSystem.NUnitTests;

/// <summary>Thiết lập chung: mọi request trong các test đi qua HTTP giả.</summary>
[NonParallelizable]
public abstract class Lab2TestBase
{
    private protected FakeSupabaseHandler Handler = null!;
    protected HttpClient TestHttpClient = null!;
    protected Client Client = null!;

    [SetUp]
    public void SetUpFakeSupabase()
    {
        Handler = new FakeSupabaseHandler();
        TestHttpClient = new HttpClient(Handler, disposeHandler: false);
        Client = new Client("https://supabase.test", "test-publishable-key",
            new SupabaseOptions { HttpClient = TestHttpClient, AutoConnectRealtime = false, AutoRefreshToken = false });
        SupabaseService.ConfigureForTests(Client);
    }

    [TearDown]
    public void TearDownFakeSupabase()
    {
        TestHttpClient.Dispose();
        Handler.Dispose();
    }

    protected async Task SignInPatientAsync()
    {
        Handler.AuthEmail = "patient@example.test";
        _ = await AuthenticationService.SignInAsync("patient@example.test", "TestPass#123");
    }

    protected async Task SignInDoctorAsync()
    {
        Handler.AuthEmail = "doctor@example.test";
        _ = await AuthenticationService.SignInAsync("doctor@example.test", "TestPass#123");
    }

    protected async Task SignInReceptionistAsync()
    {
        Handler.AuthEmail = "reception.test@example.com";
        _ = await AuthenticationService.SignInAsync("reception.test@example.com", "TestPass#123");
    }

    protected async Task SignInAdminAsync()
    {
        Handler.AuthEmail = "admin.test@example.com";
        _ = await AuthenticationService.SignInAsync("admin.test@example.com", "TestPass#123");
    }
}
