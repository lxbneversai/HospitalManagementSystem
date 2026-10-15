using Supabase;

namespace HospitalManagementSystem.Services;

// Chỉ dùng trong chương trình kiểm thử; mọi yêu cầu Auth đi qua RecordingHandler.
public static class SupabaseService
{
    public static Client Client { get; set; } = null!;
    public static Task InitializeAsync() => Client.InitializeAsync();
}
