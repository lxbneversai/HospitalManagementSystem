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
    const full_name = field("full_name");
    const phone = field("phone").replace(/[\s().-]/g, "");
    if (email.length > 254 || !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email))
      return reply({ error: "Email không hợp lệ." }, 400);
    if (password.length < 8 || password.length > 72)
      return reply({ error: "Mật khẩu phải có từ 8 đến 72 ký tự." }, 400);
    if (role !== "doctor" && role !== "receptionist" && role !== "patient")
      return reply({ error: "Chọn vai trò Bác sĩ, Lễ tân hoặc Bệnh nhân." }, 400);
    if (full_name.length < 2 || full_name.length > 150)
      return reply({ error: "Nhập họ tên từ 2 đến 150 ký tự." }, 400);
    if (!/^(0[0-9]{9,10}|\+84[0-9]{9,10})$/.test(phone))
      return reply({ error: "Số điện thoại không hợp lệ." }, 400);

    let user_metadata: Record<string, string> = { full_name, phone };
    let app_metadata: Record<string, unknown>;
    const isPatient = role === "patient";
    if (isPatient) {
      const date_of_birth = field("date_of_birth");
      const birth = new Date(date_of_birth);
      if (!/^[0-9]{4}-[0-9]{2}-[0-9]{2}$/.test(date_of_birth) || !Number.isFinite(birth.getTime()) ||
          birth.toISOString().slice(0, 10) !== date_of_birth)
        return reply({ error: "Ngày sinh không hợp lệ." }, 400);
      const gender = field("gender");
      if (gender !== "Nam" && gender !== "Nữ") return reply({ error: "Vui lòng chọn giới tính." }, 400);
      user_metadata = { full_name, phone, date_of_birth, gender };
      app_metadata = { hms_admin_patient: { created_by: identity.user.id } };
    } else {
      const specialty = field("specialty");
      const work_shift = field("work_shift");
      if (role === "doctor" && (specialty.length < 2 || specialty.length > 120))
        return reply({ error: "Nhập chuyên khoa từ 2 đến 120 ký tự." }, 400);
      if (work_shift.length > 100) return reply({ error: "Ca làm việc tối đa 100 ký tự." }, 400);
      app_metadata = { hms_staff: { created_by: identity.user.id, role, full_name, phone, specialty, work_shift } };
    }

    const readinessRpc = isPatient ? "hms_admin_patient_creation_ready" : "hms_admin_creation_ready";
    const { data: ready, error: readinessError } = await server.rpc(readinessRpc);
    if (readinessError || ready !== true)
      return reply({ error: isPatient
        ? "Chưa cài chức năng tạo tài khoản bệnh nhân. Chạy database/013_admin_create_patient_accounts.sql trên Supabase."
        : "Chưa cài chức năng tạo tài khoản. Cần các migration 006, 010 và 011 để tự cấp mã nhân viên."
      }, 503);

    const { data, error } = await server.auth.admin.createUser({
      email, password, email_confirm: true,
      user_metadata, app_metadata,
    });
    if (error) {
      if (["email_exists", "user_already_exists"].includes(error.code ?? ""))
        return reply({ error: "Email đã có tài khoản. Hãy tìm tài khoản đó trong danh sách." }, 409);
      if (error.code === "weak_password")
        return reply({ error: "Mật khẩu chưa đáp ứng cấu hình bảo mật. Hãy chọn mật khẩu mạnh hơn." }, 400);
      return reply({ error: isPatient
        ? "Không tạo được tài khoản bệnh nhân. Kiểm tra ngày sinh, số điện thoại hoặc email đã có trong hồ sơ và cấu hình Supabase."
        : "Không tạo được tài khoản. Kiểm tra số điện thoại hoặc email trùng và cấu hình Supabase."
      }, 409);
    }
    if (!data.user) return reply({ error: "Chưa xác nhận được kết quả. Tải lại danh sách và tìm email vừa tạo." }, 502);
    const verified = isPatient
      ? await server.rpc("hms_admin_patient_profile_ready", { p_user_id: data.user.id })
      : await server.rpc("hms_admin_staff_profile_ready", { p_user_id: data.user.id, p_role: role });
    if (verified.error || verified.data !== true)
      return reply({ error: "Chưa xác nhận được tài khoản và hồ sơ đã liên kết. Tải lại danh sách và liên hệ quản trị viên trước khi thử lại." }, 502);
    return reply({ id: data.user.id, email: data.user.email, role });
  } catch {
    return reply({ error: "Kết nối bị gián đoạn. Tải lại danh sách và tìm email vừa tạo trước khi thử lại." }, 502);
  }
});
