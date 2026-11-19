import fs from 'node:fs/promises';
// Có thể chỉ định module PGlite đã cài khi chạy ở môi trường kiểm tra riêng.
const { PGlite } = await import(process.env.HMS_PGLITE_MODULE ?? '@electric-sql/pglite');
const db = new PGlite();
let checks = 0;
const check = (condition, message) => { if (!condition) throw new Error(message); checks++; console.log('PASS:', message); };
const p1='11111111-1111-4111-8111-111111111111', p2='22222222-2222-4222-8222-222222222222';
const legacy='33333333-3333-4333-8333-333333333333', missing='44444444-4444-4444-8444-444444444444';
const du='55555555-5555-4555-8555-555555555555';
const d1='aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa', d2='bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb';
await db.exec(`
create role anon; create role authenticated;
create schema auth;
create function auth.uid() returns uuid language sql stable as $$ select nullif(current_setting('request.jwt.claim.sub',true),'')::uuid $$;
grant usage on schema auth,public to authenticated,anon;
grant execute on function auth.uid() to authenticated,anon;
create table auth.users(id uuid primary key,email text,raw_user_meta_data jsonb,deleted_at timestamptz);
create table public.user_accounts(id uuid primary key references auth.users,role text not null default 'patient',is_locked boolean not null default false,created_at timestamptz default now());
create table public.patients(id uuid primary key default gen_random_uuid(),user_id uuid unique references auth.users,patient_code text unique,full_name text not null,date_of_birth date not null,gender text not null,phone text unique not null,email text unique,address text,medical_history text);
create table public.doctors(id uuid primary key default gen_random_uuid(),user_id uuid unique references auth.users,doctor_code text unique not null,full_name text not null,specialty text not null,phone text unique not null,email text);
create table public.receptionists(id uuid primary key default gen_random_uuid(),user_id uuid unique references auth.users,employee_code text not null unique,full_name text not null,phone text not null,email text,work_shift text);
create table public.doctor_schedules(id uuid primary key default gen_random_uuid(),doctor_id uuid not null references doctors,day_of_week integer not null check(day_of_week between 1 and 7),start_time time not null,end_time time not null check(end_time>start_time));
create table public.appointments(id uuid primary key default gen_random_uuid(),patient_id uuid not null references patients,doctor_id uuid not null references doctors,appointment_date date not null,appointment_time time not null,reason text,status text not null default 'pending',cancellation_reason text,confirmed_by uuid references receptionists,created_at timestamptz default now());
create table public.medical_records(id uuid primary key default gen_random_uuid(),patient_id uuid not null references patients,appointment_id uuid not null unique references appointments,doctor_id uuid not null references doctors,diagnosis text,prescription text,treatment_notes text,status text not null default 'draft',created_at timestamptz default now(),updated_at timestamptz default now());
create table public.audit_logs(id uuid primary key default gen_random_uuid(),medical_record_id uuid references medical_records,patient_id uuid references patients,changed_by uuid references auth.users,action text not null,details jsonb,created_at timestamptz default now());
`);
const sql = async name => fs.readFile(new URL('../../database/'+name,import.meta.url),'utf8');
await db.exec(await sql('001_client_access.sql'));
await db.exec(await sql('002_password_recovery.sql'));
await db.query('insert into auth.users values ($1,$2,$3,null)',[legacy,'legacy@example.test',{full_name:'Bệnh nhân cũ',date_of_birth:'1995-05-12',gender:'Nam',phone:'0900000003'}]);
await db.exec(await sql('003_patient_module.sql'));
await db.exec(await sql('003_patient_module.sql'));
check(true,'Migration chạy được và chạy lại được');
for(const [id,email,name,phone] of [[p1,'one@example.test','Nguyễn Văn An','0900000001'],[p2,'two@example.test','Trần Thị Bình','0900000002']])
 await db.query('insert into auth.users values ($1,$2,$3,null)',[id,email,{full_name:name,date_of_birth:'2000-01-15',gender:'Nam',phone}]);
check((await db.query('select * from patients')).rows.length===2,'Đăng ký tạo hồ sơ patients trong trigger');
try {
 await db.query('insert into auth.users values ($1,$2,$3,null)',['99999999-9999-4999-8999-999999999999','duplicate@example.test',{full_name:'Trùng điện thoại',date_of_birth:'2000-01-15',gender:'Nam',phone:'0900000001'}]);
 throw new Error('Phải từ chối điện thoại trùng');
} catch(e) { if(!String(e).includes('Điện thoại hoặc email')) throw e; checks++; }
check((await db.query("select * from auth.users where email='duplicate@example.test'")).rows.length===0,'Đăng ký lỗi rollback cả Auth user');
await db.query('insert into auth.users values ($1,$2,$3,null)',[missing,'missing@example.test',{}]);
await db.query('insert into auth.users values ($1,$2,$3,null)',[du,'doctor@example.test',{}]);
await db.query("update user_accounts set role='doctor' where id=$1",[du]);
await db.query('insert into doctors(id,user_id,doctor_code,full_name,specialty,phone) values($1,$2,$3,$4,$5,$6),($7,null,$8,$9,$10,$11)',
 [d1,du,'BS001','Bác sĩ Lê Minh','Nội tổng quát','0901000001',d2,'BS002','Bác sĩ Mai Lan','Da liễu','0901000002']);
const tomorrow=(await db.query("select ((now() at time zone 'Asia/Ho_Chi_Minh')::date+1)::text d")).rows[0].d;
for(const d of [d1,d2]) await db.query('insert into doctor_schedules(doctor_id,day_of_week,start_time,end_time) values($1,extract(isodow from $2::date),$3,$4)',[d,tomorrow,'08:00','10:00']);
const pid1=(await db.query('select id from patients where user_id=$1',[p1])).rows[0].id;
const pid2=(await db.query('select id from patients where user_id=$1',[p2])).rows[0].id;
// Policy rộng giả định từ module khác: policy restrictive vẫn phải chặn truy vấn trực tiếp.
for(const table of ['patients','doctors','doctor_schedules','appointments','medical_records','audit_logs','receptionists'])
 await db.exec(`grant select,insert,update,delete on ${table} to authenticated,anon; create policy test_broad on ${table} for all to authenticated,anon using(true) with check(true);`);
async function asUser(id,fn) {
 await db.query("select set_config('request.jwt.claim.sub',$1,false)",[id??'']); await db.exec('set role authenticated');
 try{return await fn();}finally{await db.exec('reset role');}
}
async function reject(fn,expected,label) {
 try{await fn();}catch(e){check(String(e).includes(expected),label);return;}
 throw new Error('Expected rejection: '+label);
}
await asUser(legacy,async()=>{
 const profile=(await db.query('select * from hms_patient_ensure_profile()')).rows[0];
 check(profile.user_id===legacy,'Bổ sung hồ sơ cho tài khoản cũ có metadata');
});
await asUser(missing,()=>reject(()=>db.query('select * from hms_patient_ensure_profile()'),'thiếu thông tin','Tài khoản thiếu metadata được yêu cầu liên hệ lễ tân'));
await asUser(p1,async()=>{
 check((await db.query('select * from hms_patient_ensure_profile()')).rows[0].user_id===p1,'Hồ sơ luôn theo auth.uid');
 check((await db.query('select * from patients')).rows.length===0,'Policy rộng không làm lộ patients qua truy vấn trực tiếp');
 check((await db.query('select * from doctors')).rows.length===0,'Danh bạ bác sĩ chỉ qua RPC');
 await reject(()=>db.query("insert into patients(full_name,date_of_birth,gender,phone) values('Giả mạo','2000-01-01','Nam','0900000011')"),'row-level security','Chặn tự tạo hồ sơ qua bảng trực tiếp');
 check((await db.query('select * from hms_patient_doctors()')).rows.length===2,'RPC danh bạ chỉ trả trường công khai');
 check((await db.query('select * from hms_patient_available_slots($1,$2)',[d1,tomorrow])).rows.length===4,'Lịch 08:00–10:00 có bốn khung 30 phút');
 const updated=(await db.query('select * from hms_patient_update_profile($1,$2,$3)',['090 000 0001','contact@example.test','Địa chỉ mới'])).rows[0];
 check(updated.phone==='0900000001'&&updated.email==='contact@example.test','Cập nhật và chuẩn hóa thông tin liên hệ');
 await reject(()=>db.query('select * from hms_patient_update_profile($1,$2,$3)',['0900000002','','']),'duplicate key','Điện thoại trùng bị từ chối');
 await reject(()=>db.query('select * from hms_patient_update_profile($1,$2,$3)',['0900000001','bad email','']),'Email liên hệ','Email sai định dạng bị từ chối');
 const booking=(await db.query('select * from hms_patient_book($1,$2,$3,$4)',[d1,tomorrow,'08:00','Khám sức khỏe'])).rows[0];
 check(booking?.status==='pending'&&booking.doctor_id===d1,'Đặt lịch trả về lịch pending của chính bệnh nhân');
 await reject(()=>db.query('select * from hms_patient_book($1,$2,$3,$4)',[d1,tomorrow,'08:00','']),'Khung giờ','Không đặt trùng bác sĩ');
 await reject(()=>db.query('select * from hms_patient_book($1,$2,$3,$4)',[d2,tomorrow,'08:00','']),'Khung giờ','Không đặt hai bác sĩ cùng giờ cho một bệnh nhân');
 await reject(()=>db.query('select * from hms_patient_book($1,$2,$3,$4)',[d1,tomorrow,'08:15','']),'Khung giờ','Không tự gửi giờ ngoài khung được sinh');
 check((await db.query('select * from hms_patient_book($1,$2,$3,$4)',[d1,tomorrow,'08:30',''])).rows.length===1,'Cho phép hai khung giờ liền kề');
 await db.query('select * from hms_patient_cancel($1,$2)',[booking.id,'Thay đổi kế hoạch']);
 check((await db.query('select * from hms_patient_appointments()')).rows.find(x=>x.id===booking.id).status==='cancelled','Hủy lịch cập nhật trạng thái và lý do');
 await reject(()=>db.query('select * from hms_patient_cancel($1,$2)',[booking.id,'Hủy lại']),'Chỉ được hủy','Không hủy lại lịch đã hủy');
});
let p2booking;
await asUser(p2,async()=>{
 await reject(()=>db.query('select * from hms_patient_book($1,$2,$3,$4)',[d1,tomorrow,'08:30','']),'Khung giờ','Bệnh nhân khác không đặt giờ bác sĩ đã bận');
 p2booking=(await db.query('select * from hms_patient_book($1,$2,$3,$4)',[d1,tomorrow,'08:00',''])).rows[0];
 check(Boolean(p2booking),'Giờ được giải phóng sau khi hủy');
 check((await db.query('select * from hms_patient_appointments()')).rows.length===1,'Không đọc được lịch người khác');
});
await asUser(p1,()=>reject(()=>db.query('select * from hms_patient_cancel($1,$2)',[p2booking.id,'Không được phép']),'Không tìm thấy','Không hủy lịch người khác qua id'));
for(const [patient,day,status,time] of [[pid1,-1,'final','08:00'],[pid1,-2,'draft','08:00'],[pid2,-1,'final','09:00']]) {
 const a=(await db.query("insert into appointments(patient_id,doctor_id,appointment_date,appointment_time,status) values($1,$2,(now() at time zone 'Asia/Ho_Chi_Minh')::date+$3::int,$4,'completed') returning id",[patient,d1,day,time])).rows[0];
 await db.query('insert into medical_records(patient_id,doctor_id,appointment_id,status,diagnosis,prescription) values($1,$2,$3,$4,$5,$6)',[patient,d1,a.id,status,'Chẩn đoán thử','Đơn thuốc thử']);
}
await asUser(p1,async()=>{
 const records=(await db.query('select * from hms_patient_records()')).rows;
 check(records.length===1&&records[0].diagnosis==='Chẩn đoán thử','Chỉ xem bệnh án final của chính mình, không thấy nháp/người khác');
 const past=(await db.query('select * from hms_patient_appointments()')).rows.find(x=>x.status==='completed');
 await reject(()=>db.query('select * from hms_patient_cancel($1,$2)',[past.id,'Đã khám']),'Chỉ được hủy','Không hủy lịch đã khám');
 await reject(()=>db.query("select * from hms_patient_available_slots($1,(now() at time zone 'Asia/Ho_Chi_Minh')::date-1)",[d1]),'90 ngày','Không chọn ngày trong quá khứ');
});
// Trigger áp dụng cho cả các module có quyền ghi trực tiếp.
await reject(()=>db.query('insert into appointments(patient_id,doctor_id,appointment_date,appointment_time) values($1,$2,$3,$4)',[pid2,d1,tomorrow,'08:45']),'trùng lịch','Ghi trực tiếp cũng bị chặn nếu chồng khung giờ');
check((await db.query("select * from audit_logs where action='patient_profile_updated'")).rows.length===1,'Cập nhật hồ sơ ghi audit log');
check((await db.query("select * from audit_logs where action='patient_appointment_cancelled'")).rows.length===1,'Hủy lịch ghi audit log');
await db.query('update user_accounts set is_locked=true where id=$1',[p1]);
await asUser(p1,async()=>{
 await reject(()=>db.query('select * from hms_patient_ensure_profile()'),'bị khóa','Tài khoản khóa không truy cập hồ sơ');
 await reject(()=>db.query('select * from hms_patient_appointments()'),'bị khóa','Tài khoản khóa không truy cập lịch');
});
await asUser(du,()=>reject(()=>db.query('select * from hms_patient_appointments()'),'không có quyền','Vai trò bác sĩ không gọi RPC bệnh nhân'));
await asUser(null,()=>reject(()=>db.query('select * from hms_patient_appointments()'),'đăng nhập','Không có auth.uid không gọi được RPC'));
await db.exec('set role anon');
check((await db.query('select * from patients')).rows.length===0,'Ẩn bảng bệnh nhân với người chưa đăng nhập dù có policy rộng');
await reject(()=>db.query('select * from hms_patient_doctors()'),'permission denied','Người chưa đăng nhập không thực thi được RPC');
await db.exec('reset role');

// Dùng chung schema với bệnh nhân để kiểm tra đổi trạng thái và giải phóng giờ khám giữa hai vai trò.
await db.exec(await sql('004_doctor_module.sql'));
await db.exec(await sql('005_receptionist_module.sql'));
await db.exec(await sql('005_receptionist_module.sql'));
const receptionistUser = '66666666-6666-4666-8666-666666666666';
const unlinkedUser = '77777777-7777-4777-8777-777777777777';
const staff = 'cccccccc-cccc-4ccc-8ccc-cccccccccccc';
for (const user of [receptionistUser, unlinkedUser]) {
 await db.query("insert into auth.users(id,raw_user_meta_data) values($1,'{}')",[user]);
 await db.query("update user_accounts set role='receptionist' where id=$1",[user]);
}
await db.query("insert into receptionists(id,user_id,employee_code,full_name,phone) values($1,$2,'LT001','Lễ tân thử','0902000001')",[staff,receptionistUser]);
const appointmentList = 'select * from hms_receptionist_appointments()';
await asUser(p2,()=>reject(()=>db.query(appointmentList),'không có quyền','Bệnh nhân không tra cứu lịch tổng hợp của lễ tân'));
await asUser(du,()=>reject(()=>db.query(appointmentList),'không có quyền','Bác sĩ không tra cứu lịch tổng hợp của lễ tân'));
await asUser(unlinkedUser,()=>reject(()=>db.query(appointmentList),'chưa được liên kết','Lễ tân cần liên kết hồ sơ nhân viên'));
await db.exec('set role anon');
await reject(()=>db.query(appointmentList),'permission denied','Người chưa đăng nhập không thực thi được RPC lễ tân');
await db.exec('reset role');

const createPatient = 'select * from hms_receptionist_create_patient($1,$2,$3,$4,$5,$6,$7)';
const updatePatient = 'select * from hms_receptionist_update_patient($1,$2,$3,$4,$5,$6,$7,$8)';
const change = (ids, target, reason = null) =>
 db.query('select * from hms_receptionist_change_appointments($1::uuid[],$2,$3)',[ids,target,reason]);
const patientInput = [' Bệnh nhân tại quầy ','2000-01-01','Nữ','090 200 0002',' ','','Tiền sử ban đầu'];
const stillPending = '00000000-0000-4000-8000-000000000001';
const pastConfirmed = '00000000-0000-4000-8000-000000000002';
const withDraft = '00000000-0000-4000-8000-000000000003';
await db.query(`insert into appointments(id,patient_id,doctor_id,appointment_date,appointment_time,status)
 values($1,$2,$3,$4,'09:00','pending'),
       ($5,$2,$3,$4::date-10,'08:00','confirmed'),
       ($6,$2,$3,$4::date-10,'09:00','confirmed')`,
 [stillPending,pid2,d1,tomorrow,pastConfirmed,withDraft]);
await db.query("insert into medical_records(patient_id,doctor_id,appointment_id,status) values($1,$2,$3,'draft')",[pid2,d1,withDraft]);

let walkIn;
await asUser(receptionistUser,async()=>{
 check((await db.query('select id from hms_receptionist_ensure_profile()')).rows[0].id===staff,'Hồ sơ lễ tân dùng liên kết auth.uid');
 check((await db.query('select * from patients')).rows.length===0,'Policy rộng không cấp lễ tân đọc bảng patients trực tiếp');
 check((await db.query('select * from medical_records')).rows.length===0,'Lễ tân không đọc được bệnh án dù có policy rộng');
 await reject(()=>db.query("update appointments set status='confirmed' where id=$1 returning id",[stillPending]).then(result=>{
  if (result.rows.length===0) throw new Error('RLS');
 }),'RLS','Lễ tân không ghi lịch trực tiếp bỏ qua RPC');
 walkIn=(await db.query(createPatient,patientInput)).rows[0];
 check(walkIn.user_id===null&&walkIn.phone==='0902000002'&&walkIn.email===null&&walkIn.patient_code.startsWith('BN-'),
  'Tạo hồ sơ tại quầy, sinh mã và chuẩn hóa dữ liệu');
 await reject(()=>db.query(createPatient,patientInput.with(3,'+84 902 000 002')),'đã thuộc một hồ sơ',
  'Kiểm tra số điện thoại trùng ở cả dạng đầu 0 và +84');
 await reject(()=>db.query(createPatient,patientInput.with(1,tomorrow)),'Ngày sinh','RPC từ chối ngày sinh trong tương lai');
 await reject(()=>db.query(createPatient,patientInput.with(3,'123')),'điện thoại','RPC từ chối số điện thoại sai');
 const edited=(await db.query(updatePatient,[walkIn.id,...patientInput.with(6,'Tiền sử cập nhật')])).rows[0];
 check(edited.medical_history==='Tiền sử cập nhật'&&edited.patient_code===walkIn.patient_code,'Sửa hồ sơ và giữ nguyên mã bệnh nhân');

 const matching=(await db.query(`select * from hms_receptionist_appointments(
  p_query=>'tran thi binh', p_doctor=>'bs001', p_status=>'pending',p_from=>$1,p_to=>$1)`,[tomorrow])).rows;
 check(matching.length===2&&matching.some(x=>x.id===stillPending),'Tra cứu kết hợp tên không dấu, mã bác sĩ, ngày và trạng thái');
 check((await db.query("select * from hms_receptionist_appointments(p_query=>'+84 900 000 002')")).rows.some(x=>x.id===stillPending),
  'Tra cứu lịch theo số điện thoại với mã quốc gia');
 await reject(()=>db.query("select * from hms_receptionist_appointments(p_from=>'2030-02-01',p_to=>'2030-01-01')"),
  'Ngày kết thúc','Từ chối khoảng ngày bị đảo ngược');
 check((await change([p2booking.id],'confirmed')).rows[0].id===p2booking.id,'Lễ tân xác nhận được lịch chờ');
 await reject(()=>change([stillPending,p2booking.id],'confirmed'),'đã được xác nhận','Xử lý hàng loạt từ chối lịch đã đổi trạng thái');
 check((await db.query(appointmentList)).rows.find(x=>x.id===stillPending).status==='pending',
  'Lỗi một lịch hoàn tác trạng thái cả nhóm');
 await reject(()=>change([p2booking.id],'cancelled',' \t\n'),'nhập lý do','Hủy lịch phải có lý do');
 await reject(()=>change([withDraft],'cancelled','Bác sĩ nghỉ'),'đã có hồ sơ bệnh án','Không hủy lịch đã có bệnh án nháp');
 const cancellable=(await db.query("select * from hms_receptionist_appointments(p_status=>'cancellable')")).rows;
 check(cancellable.some(x=>x.id===pastConfirmed)&&!cancellable.some(x=>x.id===withDraft),'Danh sách có thể hủy khớp quy tắc của RPC');
 check((await change([p2booking.id,pastConfirmed],'cancelled',' Bác sĩ nghỉ ')).rows.length===2,'Hủy hàng loạt cả lịch đã xác nhận');
 const cancelled=(await db.query("select * from hms_receptionist_appointments(p_status=>'cancelled')")).rows
  .find(x=>x.id===p2booking.id);
 check(cancelled?.cancellation_reason==='Bác sĩ nghỉ'&&cancelled.confirmed_by===staff&&!cancelled.can_cancel,
  'Lưu lý do hủy, giữ người xác nhận và ẩn thao tác hủy lại');
 await reject(()=>change([p2booking.id],'confirmed'),'đã bị hủy','Không xác nhận lịch đã hủy');
});
check((await db.query(`select * from audit_logs where action='receptionist_patient_updated' and changed_by=$1 and patient_id=$2
 and details->'medical_history'=jsonb_build_object('before','Tiền sử ban đầu','after','Tiền sử cập nhật')`,[receptionistUser,walkIn.id])).rows.length===1,
 'Ghi nhận người sửa và giá trị cũ/mới của tiền sử');
check((await db.query(`select * from audit_logs where action='receptionist_appointment_confirmed' and changed_by=$1`,[receptionistUser])).rows.length===1,
 'Chỉ lịch xác nhận thành công có nhật ký, thao tác rollback không để lại log');
check((await db.query(`select * from audit_logs where action='receptionist_appointment_cancelled' and changed_by=$1
 and details->>'reason'='Bác sĩ nghỉ'`,[receptionistUser])).rows.length===2,'Ghi người hủy và lý do cho từng lịch');
await asUser(p2,async()=>{
 const slots=(await db.query('select * from hms_patient_available_slots($1,$2)',[d1,tomorrow])).rows;
 check(slots.some(x=>x.slot_time==='08:00:00'),'Lễ tân hủy giúp bệnh nhân đặt lại giờ đã giải phóng');
});
const newPending = (await db.query(`insert into appointments(patient_id,doctor_id,appointment_date,appointment_time)
 values($1,$2,$3,'11:00') returning id`,[pid2,d2,tomorrow])).rows[0].id;
await asUser(receptionistUser,async()=>{
 const confirmed = await change([stillPending,newPending],'confirmed');
 check(confirmed.rows.length===2,'Xác nhận hàng loạt cập nhật đủ các lịch hợp lệ');
});
await db.query(`insert into appointments(patient_id,doctor_id,appointment_date,appointment_time)
 select $1,$2,$3::date+n,'08:00' from generate_series(1,58) n`,[pid2,d2,tomorrow]);
await asUser(receptionistUser,async()=>{
 const first = (await db.query("select * from hms_receptionist_appointments(p_doctor=>'BS002')")).rows;
 const second = (await db.query("select * from hms_receptionist_appointments(p_doctor=>'BS002',p_offset=>50)")).rows;
 check(first.length===51&&second.length===9&&first[50].id===second[0].id
  &&new Set([...first.slice(0,50),...second].map(item=>item.id)).size===59,
  'Phân trang giữ đúng thứ tự và không bỏ qua lịch cuối trang');
});
await db.query('update user_accounts set is_locked=true where id=$1',[receptionistUser]);
await asUser(receptionistUser,()=>reject(()=>change([stillPending],'confirmed'),'bị khóa','Tài khoản lễ tân bị khóa không cập nhật lịch'));
await db.close();
console.log(`PASS: ${checks} kiểm tra SQL trên PostgreSQL cục bộ (PGlite). Không kết nối Supabase thật.`);
