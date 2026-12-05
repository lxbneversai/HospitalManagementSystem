using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace HospitalManagementSystem.Models;

/// <summary>public.user_accounts; Id bằng auth.users.id. Server tạo role=patient khi đăng ký.</summary>
[Table("user_accounts")]
public class UserAccount : BaseModel
{
    [PrimaryKey("id", true)]
    public Guid Id { get; set; }

    // Giá trị trong C# không phải cơ chế cấp quyền; trigger + RLS mới kiểm soát quyền.
    [Column("role")]
    public string Role { get; set; } = "patient";

    [Column("account_code")]
    public string? AccountCode { get; set; }

    [Column("is_locked")]
    public bool IsLocked { get; set; }

    // Bỏ qua khi ghi để giữ DEFAULT NOW() và thời điểm gốc trên server.
    [Column("created_at", ignoreOnInsert: true, ignoreOnUpdate: true)]
    public DateTimeOffset? CreatedAt { get; set; }
}
