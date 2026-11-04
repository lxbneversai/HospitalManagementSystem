using Supabase;
using HospitalManagementSystem.Services;

namespace HospitalManagementSystem.NUnitTests;

/// <summary>Thiết lập chung: mọi request trong các test đi qua HTTP giả.</summary>
[NonParallelizable]
public abstract class Lab2TestBase
{
    private protected FakeSupabaseHandler Handler = null!;
    private HttpClient _http = null!;
    protected Client Client = null!;

    [SetUp]
    public void SetUpFakeSupabase()
    {
        Handler = new FakeSupabaseHandler();
        _http = new HttpClient(Handler, disposeHandler: false);
        Client = new Client("https://supabase.test", "test-publishable-key",
            new SupabaseOptions { HttpClient = _http, AutoConnectRealtime = false, AutoRefreshToken = false });
        SupabaseService.ConfigureForTests(Client);
    }

    [TearDown]
    public void TearDownFakeSupabase()
    {
        _http.Dispose();
        Handler.Dispose();
    }

    protected async Task SignInPatientAsync()
    {
        Handler.AuthEmail = "patient@example.test";
        _ = await AuthenticationService.SignInAsync("patient@example.test", "TestPass#123");
    }
}
