
using Supabase;

namespace HospitalManagementSystem.Services
{
    public static class SupabaseService
    {
        public static Client Client { get; } =
            new Client(
                "https://gmiduxebwzjdkbaiyuvu.supabase.co",
                "sb_publishable_t9CYOHcnsVLT1_tj5SlV8Q_WgTHSBTr",
                new SupabaseOptions
                {
                    AutoConnectRealtime = false
                }
            );
    }
}
