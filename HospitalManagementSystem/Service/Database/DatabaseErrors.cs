using System.Net.Http;
using System.Text.Json;
using Supabase.Postgrest.Exceptions;

namespace HospitalManagementSystem.Services;

public static class DatabaseErrors
{
    public static string GetMessage(Exception exception)
    {
        if (exception is HttpRequestException) return "Không kết nối được Supabase. Kiểm tra mạng và URL project.";
        if (exception is TaskCanceledException) return "Truy vấn quá thời gian chờ. Vui lòng thử lại.";
        if (exception is InvalidOperationException) return exception.Message;
        if (exception is not PostgrestException database) return "Không tải được tài khoản. Vui lòng thử lại hoặc liên hệ quản trị viên.";

        // Chỉ hiển thị lỗi đã ánh xạ, tránh lộ thông tin tài khoản trong phản hồi thô.
        string? code = null;
        try
        {
            using var json = JsonDocument.Parse(database.Content ?? "{}");
            if (json.RootElement.TryGetProperty("code", out var c)) code = c.GetString();
        }
        catch (JsonException) { }

        return code switch
        {
            "42501" => "Tài khoản chưa có quyền truy cập dữ liệu hoặc đang bị khóa. Kiểm tra GRANT và policy RLS.",
            "PGRST205" or "42P01" => "Không tìm thấy bảng. Kiểm tra cấu trúc database và schema public.",
            "PGRST204" or "42703" => "Tên cột trên Supabase chưa khớp cấu trúc bảng trong project.",
            _ => "Không truy cập được dữ liệu. Vui lòng liên hệ quản trị viên kiểm tra cấu hình Supabase."
        };
    }
}
