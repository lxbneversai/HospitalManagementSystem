import { createClient } from "npm:@supabase/supabase-js@2.49.8";

const reply = (body: Record<string, unknown>, status = 200) =>
  new Response(JSON.stringify(body), {
    status,
    headers: { "Content-Type": "application/json; charset=utf-8", "Cache-Control": "no-store" },
  });

Deno.serve(async (req: Request) => {
  if (req.method !== "POST") return reply({ error: "Chỉ chấp nhận POST." }, 405);
  const url = Deno.env.get("SUPABASE_URL");
  const key = Deno.env.get("SUPABASE_SERVICE_ROLE_KEY");
  if (!url || !key) return reply({ error: "Chưa cấu hình dịch vụ tạo tài khoản trên Supabase." }, 503);
  const server = createClient(url, key, {
    auth: { persistSession: false, autoRefreshToken: false },
  });
  const bearer = req.headers.get("Authorization")?.match(/^Bearer (.+)$/i)?.[1];
  if (!bearer) return reply({ error: "Vui lòng đăng nhập lại." }, 401);

  try {
    const { data: identity, error: authError } = await server.auth.getUser(bearer);
    if (authError || !identity.user) return reply({ error: "Phiên đăng nhập đã hết." }, 401);
    const { data: account, error: accountError } = await server
      .from("user_accounts").select("role,is_locked").eq("id", identity.user.id).single();
    if (accountError || account?.role !== "admin" || account.is_locked !== false)
      return reply({ error: "Tài khoản không có quyền quản trị hoặc đang bị khóa." }, 403);

    // Refuse to create Auth users until atomic staff provisioning is installed.
    const { data: ready, error: readinessError } = await server.rpc("hms_admin_creation_ready");
    if (readinessError || ready !== true)
      return reply({ error: "Chưa cài chức năng tạo tài khoản. Chạy database/006_admin_create_accounts.sql và database/010_admin_staff_metadata_update.sql trên Supabase." }, 503);

    let input: Record<string, unknown>;
    try {
      const parsed = await req.json();
      if (!parsed || typeof parsed !== "object" || Array.isArray(parsed)) throw new Error();
      input = parsed;
    } catch {
      return reply({ error: "Dữ liệu tạo tài khoản không hợp lệ." }, 400);
    }
    const field = (name: string) => typeof input[name] === "string" ? (input[name] as string).trim() : "";
    const email = field("email").toLowerCase();
    const password = typeof input.password === "string" ? input.password : "";
    const role = field("role");
    const code = field("code");
    const full_name = field("full_name");
    const phone = field("phone").replace(/[\s().-]/g, "");
    const specialty = field("specialty");
    const work_shift = field("work_shift");
    if (email.length > 254 || !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email))
      return reply({ error: "Email không hợp lệ." }, 400);
    if (password.length < 8 || password.length > 72)
      return reply({ error: "Mật khẩu phải có từ 8 đến 72 ký tự." }, 400);
    if (role !== "doctor" && role !== "receptionist")
      return reply({ error: "Chọn vai trò Bác sĩ hoặc Lễ tân." }, 400);
    if (full_name.length < 2 || full_name.length > 150 || code.length < 2 || code.length > 30)
      return reply({ error: "Họ tên hoặc mã nhân viên không hợp lệ." }, 400);
    if (!/^(0[0-9]{9,10}|\+84[0-9]{9,10})$/.test(phone))
      return reply({ error: "Số điện thoại không hợp lệ." }, 400);
    if (role === "doctor" && (specialty.length < 2 || specialty.length > 120))
      return reply({ error: "Nhập chuyên khoa từ 2 đến 120 ký tự." }, 400);
    if (work_shift.length > 100) return reply({ error: "Ca làm việc tối đa 100 ký tự." }, 400);

    const { data, error } = await server.auth.admin.createUser({
      email, password, email_confirm: true,
      user_metadata: { full_name, phone },
      app_metadata: {
        hms_staff: { created_by: identity.user.id, role, code, full_name, phone, specialty, work_shift },
      },
    });
    if (error) {
      if (["email_exists", "user_already_exists"].includes(error.code ?? ""))
        return reply({ error: "Email đã có tài khoản. Hãy tìm tài khoản đó trong danh sách." }, 409);
      if (error.code === "weak_password")
        return reply({ error: "Mật khẩu chưa đáp ứng cấu hình bảo mật. Hãy chọn mật khẩu mạnh hơn." }, 400);
      return reply({ error: "Không tạo được tài khoản. Kiểm tra mã nhân viên, điện thoại hoặc email trùng và cấu hình Supabase." }, 409);
    }
    if (!data.user) return reply({ error: "Chưa xác nhận được kết quả. Tải lại danh sách và tìm email vừa tạo." }, 502);
    const { data: staffReady, error: verifyError } = await server.rpc("hms_admin_staff_profile_ready", {
      p_user_id: data.user.id,
      p_role: role,
    });
    if (verifyError || staffReady !== true)
      return reply({ error: "Tài khoản Auth đã được tạo nhưng hệ thống chưa xác nhận được vai trò và hồ sơ nhân viên. Hãy tải lại danh sách và liên hệ quản trị viên để xử lý trước khi tạo lại." }, 502);
    return reply({ id: data.user.id, email: data.user.email, role });
  } catch {
    return reply({ error: "Kết nối bị gián đoạn. Tải lại danh sách và tìm email vừa tạo trước khi thử lại." }, 502);
  }
});
