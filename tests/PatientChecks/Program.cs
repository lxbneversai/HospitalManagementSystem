using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Controls.Primitives;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using HospitalManagementSystem.Models.Patient;
using HospitalManagementSystem.Services;
using HospitalManagementSystem.Views.Patient;
using Supabase;

internal static class Program
{
    private static int _checks;
    [STAThread]
    public static int Main(string[] args)
    {
        var dispatcher=Dispatcher.CurrentDispatcher;
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
        // The harness renders its own views and loads the same styles as the application.
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        foreach (var resource in new[] { "Shared/Branding", "Auth/AuthStyles", "Shared/WorkspaceStyles", "Patient/PatientStyles", "Patient/PatientArtwork" })
        {
            app.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri($"pack://application:,,,/HospitalManagementSystem;component/Views/{resource}.xaml")
            });
        }
        var task=RunAsync(args);
        task.ContinueWith(_=>dispatcher.BeginInvokeShutdown(DispatcherPriority.Background),TaskScheduler.Default);
        Dispatcher.Run();
        try { task.GetAwaiter().GetResult(); return 0; }
        catch(Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
    private static async Task RunAsync(string[] args)
    {
        using var handler=new PatientHandler(); using var http=new HttpClient(handler);
        var client=new Client("https://patient-test.invalid","sb_publishable_test",
            new SupabaseOptions{HttpClient=http,AutoConnectRealtime=false,AutoRefreshToken=false});
        var service=new PatientService(client,()=>client.InitializeAsync(),()=>new SupabasePasswordAuthApi(new Supabase.Gotrue.Api(
            "https://patient-test.invalid/auth/v1",new Dictionary<string,string>{{"apikey","sb_publishable_test"}},http)));
        await Reject<InvalidOperationException>(()=>service.GetProfileAsync(),"Chưa đăng nhập không gọi RPC");
        Check(handler.Requests.Count==0,"Không gửi HTTP khi thiếu phiên");
        await client.Auth.SignIn(PatientHandler.Email,"old-password");
        var profile=await service.GetProfileAsync();
        Check(profile.FullName=="Nguyễn Văn An"&&profile.Id==Guid.Parse(PatientHandler.PatientId),"Đọc đúng JSON hồ sơ và UUID");
        var request=handler.Requests[^1];
        Check(request.Path=="/rest/v1/rpc/hms_patient_ensure_profile"&&request.Authorization=="Bearer "+PatientHandler.Token,
            "RPC gửi access token của người đăng nhập");
        await service.UpdateProfileAsync("090 000 0001","contact@example.test"," Địa chỉ mới ");
        using(var body=JsonDocument.Parse(handler.Requests[^1].Body!))
        {
            Check(body.RootElement.GetProperty("p_phone").GetString()=="0900000001","Chuẩn hóa điện thoại khi lưu");
            Check(!body.RootElement.TryGetProperty("patient_id",out _)&&!body.RootElement.TryGetProperty("user_id",out _),"Client không chọn chủ hồ sơ khi cập nhật");
        }
        var count=handler.Requests.Count;
        await Reject<ArgumentException>(()=>service.UpdateProfileAsync("123","a@b.com",""),"Chặn điện thoại sai trước mạng");
        await Reject<ArgumentException>(()=>service.UpdateProfileAsync("0900000001","invalid",""),"Chặn email sai trước mạng");
        await Reject<ArgumentException>(()=>service.BookAsync(Guid.NewGuid(),HospitalClock.Today.AddDays(-1),TimeSpan.FromHours(8),""),"Chặn ngày quá khứ");
        await Reject<ArgumentException>(()=>service.BookAsync(Guid.NewGuid(),HospitalClock.Today.AddDays(91),TimeSpan.FromHours(8),""),"Chặn ngoài 90 ngày");
        await Reject<ArgumentException>(()=>service.CancelAsync(Guid.NewGuid()," "),"Bắt buộc lý do hủy");
        Check(handler.Requests.Count==count,"Các dữ liệu sai không gửi yêu cầu HTTP");
        var doctors=await service.GetDoctorsAsync();
        var slots=await service.GetSlotsAsync(doctors[0].Id,HospitalClock.Today.AddDays(1));
        Check(slots[0].Time==TimeSpan.FromHours(8.5)&&slots[0].Label=="08:30–09:00","Đọc đúng giờ khám và nhãn khung 30 phút");
        await service.BookAsync(doctors[0].Id,HospitalClock.Today.AddDays(1),slots[0].Time," Khám định kỳ ");
        using(var body=JsonDocument.Parse(handler.Requests[^1].Body!))
        {
            Check(body.RootElement.GetProperty("p_time").GetString()=="08:30:00","Gửi TIME theo định dạng cố định");
            Check(body.RootElement.GetProperty("p_reason").GetString()=="Khám định kỳ"&&!body.RootElement.TryGetProperty("patient_id",out _),"Đặt lịch không gửi patient_id tùy ý");
        }
        var appointments=await service.GetAppointmentsAsync();
        Check(appointments.Count==4&&appointments[0].CanCancel&&appointments[2].StatusLabel=="Đã hủy","Đọc lịch và ánh xạ trạng thái");
        var past=new PatientAppointment{Status="confirmed",Date=HospitalClock.Today.AddDays(-1),Time=TimeSpan.FromHours(8)};
        Check(!past.CanCancel&&!appointments[2].CanCancel,"Ẩn hủy lịch quá giờ hoặc đã hủy");
        await service.CancelAsync(appointments[0].Id,"Thay đổi kế hoạch");
        Check(handler.Requests[^1].Path.EndsWith("hms_patient_cancel"),"Hủy lịch qua RPC có kiểm tra chủ sở hữu trên server");
        var records=await service.GetRecordsAsync();
        Check(records.Count==2&&records[0].Diagnosis=="Viêm họng cấp","Đọc bệnh án tiếng Việt");
        var mainSession=client.Auth.CurrentSession;
        await service.ChangePasswordAsync("old-password","new-password","new-password");
        var update=handler.Requests.Last(x=>x.Method==HttpMethod.Put);
        Check(update.Path=="/auth/v1/user"&&update.Authorization=="Bearer "+PatientHandler.Token,"Đổi mật khẩu bằng phiên chính sau khi kiểm tra mật khẩu cũ");
        Check(ReferenceEquals(mainSession,client.Auth.CurrentSession),"Xác minh mật khẩu cũ không thay thế session chính");
        Check(handler.Requests[^1].Path=="/auth/v1/logout?scope=local"&&handler.Requests[^1].Authorization=="Bearer verification-token","Thu hồi riêng phiên xác minh mật khẩu cũ");
        count=handler.Requests.Count;
        await Reject<ArgumentException>(()=>service.ChangePasswordAsync("old-password","new-password","different"),"Mật khẩu xác nhận sai bị từ chối");
        Check(handler.Requests.Count==count,"Mật khẩu xác nhận sai không gọi mạng");
        handler.WrongPassword=true;
        await Reject<InvalidOperationException>(()=>service.ChangePasswordAsync("wrong-password","new-password","new-password"),"Mật khẩu hiện tại sai không được đổi");
        Check(handler.Requests[^1].Method!=HttpMethod.Put,"Không gọi UpdateUser sau khi mật khẩu cũ sai");
        handler.WrongPassword=false;
        handler.RpcError=true;
        try { await service.GetAppointmentsAsync(); throw new Exception("Phải báo lỗi server"); }
        catch(Supabase.Postgrest.Exceptions.PostgrestException ex)
        { Check(PatientErrors.GetMessage(ex)=="Tài khoản đang bị khóa.","Thông báo nghiệp vụ tiếng Việt từ server"); }
        handler.RpcError=false;

        var bookingShell = new PatientShell(service);
        await bookingShell.NavigateAsync("booking");
        var bookingHost = (ContentControl)bookingShell.FindName("PageHost");
        var bookingPage = (BookingPage)bookingHost.Content;
        var doctorPicker = (ComboBox)bookingPage.FindName("DoctorInput");
        var timePicker = (ComboBox)bookingPage.FindName("TimeInput");
        var bookButton = (Button)bookingPage.FindName("BookButton");
        doctorPicker.SelectedIndex = 0;
        await Dispatcher.CurrentDispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        timePicker.SelectedIndex = 0;
        Check(bookButton.IsEnabled, "Chọn giờ của bác sĩ đầu tiên bật nút đặt lịch");

        handler.DoctorScheduleError = true;
        doctorPicker.SelectedIndex = 1;
        await Dispatcher.CurrentDispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        Check(doctorPicker.SelectedIndex == 1 && timePicker.Items.Count == 0 && !bookButton.IsEnabled,
            "Lỗi tải lịch bác sĩ mới xóa giờ cũ và tắt nút đặt lịch");

        handler.DoctorScheduleError = false;
        var slotActions = (DockPanel)((TextBlock)bookingPage.FindName("SlotMessage")).Parent;
        var reloadSlots = slotActions.Children.OfType<Button>().Single();
        reloadSlots.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, reloadSlots));
        await Dispatcher.CurrentDispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        Check(timePicker.Items.Count == 2 && timePicker.SelectedIndex == -1 && !bookButton.IsEnabled,
            "Tải lại giờ bác sĩ mới yêu cầu chọn lại giờ khám");

        if(args.Contains("--preview"))
        {
            var index=Array.IndexOf(args,"--preview"); var output=Path.GetFullPath(args.Length>index+1?args[index+1]:"previews"); Directory.CreateDirectory(output);
            var shell=new PatientShell(service);
            foreach(var route in new[]{"home","profile","booking","appointments","history"})
            {
                await shell.NavigateAsync(route);
                await Dispatcher.CurrentDispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
                shell.Measure(new Size(1320,820));shell.Arrange(new Rect(0,0,1320,820));shell.UpdateLayout();
                await Dispatcher.CurrentDispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
                shell.UpdateLayout();
                SaveVisual(shell,1320,820,Path.Combine(output,route+".png"));
                Check(true,"Render màn hình "+route);
                if(route=="booking")
                {
                    var host=(ContentControl)shell.FindName("PageHost"); var booking=(BookingPage)host.Content;
                    var doctor=(ComboBox)booking.FindName("DoctorInput"); var time=(ComboBox)booking.FindName("TimeInput");
                    doctor.SelectedIndex=0;
                    await Dispatcher.CurrentDispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
                    Check(time.Items.Count==2,"Chọn bác sĩ thực sự tải lại giờ trống trên màn hình");
                    time.SelectedIndex=0;
                    Check(((Button)booking.FindName("BookButton")).IsEnabled,"Chọn giờ hợp lệ bật nút đặt lịch");
                    shell.UpdateLayout(); await Dispatcher.CurrentDispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
                    SaveVisual(shell,1320,820,Path.Combine(output,"booking-ready.png"));
                    ((TextBox)booking.FindName("SearchInput")).Text="Không có bác sĩ này";
                    Check(doctor.SelectedItem==null&&time.Items.Count==0&&!((Button)booking.FindName("BookButton")).IsEnabled,
                        "Đổi bộ lọc xóa bác sĩ và giờ cũ, không đặt nhầm lịch");
                }
                // Kiểm tra bố cục tại kích thước cửa sổ nhỏ nhất của project.
                shell.Measure(new Size(1040,680));shell.Arrange(new Rect(0,0,1040,680));shell.UpdateLayout();
                await Dispatcher.CurrentDispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
                SaveVisual(shell,1040,680,Path.Combine(output,route+"-small.png"));
            }
            var helper=typeof(PatientShell).Assembly.GetType("HospitalManagementSystem.Views.Patient.PatientUi")!;
            var method=helper.GetMethod("CreateRecordDocument",BindingFlags.Static|BindingFlags.NonPublic)!;
            records[0].TreatmentNotes=string.Join("\n",Enumerable.Repeat("Uống thuốc đúng hướng dẫn. Tái khám theo lịch hẹn của bác sĩ. Theo dõi triệu chứng và nghỉ ngơi đầy đủ.",80));
            var doc=(FlowDocument)method.Invoke(null,new object[]{profile,records[0]})!;
            doc.PageWidth=794; doc.PageHeight=1123;
            var paginator=((IDocumentPaginatorSource)doc).DocumentPaginator;paginator.PageSize=new Size(794,1123);paginator.ComputePageCount();
            Check(paginator.PageCount>=2,"Phiếu in tự phân trang khi ghi chú dài");
            foreach(var (page,name) in new[]{(0,"print-first-page.png"),(paginator.PageCount-1,"print-last-page.png")})
            {
                var view=new DocumentPageView{DocumentPaginator=paginator,PageNumber=page};
                view.Measure(new Size(794,1123));view.Arrange(new Rect(0,0,794,1123));view.UpdateLayout();
                await Dispatcher.CurrentDispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
                SaveVisual(view,794,1123,Path.Combine(output,name));
            }
        }
        Console.WriteLine($"PASS: {_checks} kiểm tra Bệnh nhân. Không kết nối Supabase thật.");
    }
    private static void SaveVisual(Visual visual,int width,int height,string path)
    {
        var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        var background=new DrawingVisual();using(var drawing=background.RenderOpen())drawing.DrawRectangle(Brushes.White,null,new Rect(0,0,width,height));
        image.Render(background);image.Render(visual);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
        using var stream=File.Create(path);encoder.Save(stream);
    }
    private static void Check(bool condition,string message) {if(!condition)throw new Exception(message);_checks++;Console.WriteLine("PASS: "+message);}
    private static async Task Reject<T>(Func<Task> action,string label) where T:Exception
    {try{await action();}catch(T){Check(true,label);return;}throw new Exception("Expected rejection: "+label);}
}

internal sealed class PatientHandler : HttpMessageHandler
{
    public const string UserId="11111111-1111-4111-8111-111111111111",PatientId="22222222-2222-4222-8222-222222222222",Email="patient@example.test";
    private const string DoctorId="aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa";
    public static readonly string Token=Encode(new{alg="HS256",typ="JWT"})+"."+Encode(new{sub=UserId,role="authenticated",exp=DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds()})+".test";
    public bool WrongPassword {get;set;}
    public bool RpcError {get;set;}
    public bool DoctorScheduleError {get;set;}
    public List<(HttpMethod Method,string Path,string? Body,string? Authorization)> Requests {get;}=[];
    private static string Encode(object value)=>Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(value)).TrimEnd('=').Replace('+','-').Replace('/','_');
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancellationToken)
    {
        var path=request.RequestUri!.PathAndQuery;var body=request.Content==null?null:await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add((request.Method,path,body,request.Headers.Authorization?.ToString()));
        var status=HttpStatusCode.OK;object response;
        if(path.Contains("/token"))
        {
            if(WrongPassword) {status=HttpStatusCode.BadRequest;response=new{code=400,error_code="invalid_credentials",msg="Invalid login credentials"};}
            else response=new{access_token=Requests.Count==1?Token:"verification-token",token_type="bearer",expires_in=3600,refresh_token="test-refresh",user=new{id=UserId,email=Email,aud="authenticated",role="authenticated"}};
        }
        else if(path.Contains("/logout")) {status=HttpStatusCode.NoContent;response=new{};}
        else if(path=="/auth/v1/user") response=new{id=UserId,email=Email};
        else if(RpcError) {status=HttpStatusCode.BadRequest;response=new{code="P0001",message="HMS: Tài khoản đang bị khóa.",details=(string?)null,hint=(string?)null};}
        else if(path.EndsWith("hms_patient_ensure_profile")||path.EndsWith("hms_patient_update_profile"))
            response=new[]{new{id=PatientId,user_id=UserId,patient_code="BN-00123",full_name="Nguyễn Văn An",date_of_birth="2000-01-15",gender="Nam",phone="0900000001",email=Email,address="Quận 1, Thành phố Hồ Chí Minh",medical_history="Dị ứng hải sản"}};
        else if(path.EndsWith("hms_patient_doctors"))
            response=new[]{new{id=DoctorId,full_name="Lê Minh Quân",specialty="Nội tổng quát"},new{id="bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb",full_name="Trần Ngọc Mai",specialty="Da liễu"}};
        else if(path.EndsWith("hms_patient_doctor_schedule"))
        {
            if (DoctorScheduleError)
            {
                status = HttpStatusCode.ServiceUnavailable;
                response = new { code = "P0001", message = "HMS: Không tải được lịch bác sĩ." };
            }
            else response = new[] { new { day_of_week = 1, start_time = "08:00:00", end_time = "10:00:00" } };
        }
        else if(path.EndsWith("hms_patient_available_slots"))response=new[]{new{slot_time="08:30:00"},new{slot_time="09:00:00"}};
        else if(path.EndsWith("hms_patient_records"))
            response=Enumerable.Range(0,2).Select(i=>new{id=Guid.NewGuid(),appointment_id=Guid.NewGuid(),doctor_name=i==0?"Lê Minh Quân":"Trần Ngọc Mai",specialty=i==0?"Nội tổng quát":"Da liễu",appointment_date=HospitalClock.Today.AddDays(-i-3).ToString("yyyy-MM-dd"),diagnosis="Viêm họng cấp",prescription="Thuốc theo đơn bác sĩ. Uống sau ăn.\nKhông tự ý tăng liều.",treatment_notes="Nghỉ ngơi, uống đủ nước. Tái khám nếu triệu chứng kéo dài."}).ToArray();
        else if(path.EndsWith("hms_patient_appointments")||path.EndsWith("hms_patient_book")||path.EndsWith("hms_patient_cancel"))
            response=new[]{"pending","confirmed","cancelled","completed"}.Select((s,i)=>new{id=Guid.NewGuid(),doctor_id=DoctorId,doctor_name=i%2==0?"Lê Minh Quân":"Trần Ngọc Mai",specialty=i%2==0?"Nội tổng quát":"Da liễu",appointment_date=HospitalClock.Today.AddDays(i+1).ToString("yyyy-MM-dd"),appointment_time="08:30:00",reason="Khám sức khỏe định kỳ",status=s,cancellation_reason=s=="cancelled"?"Thay đổi kế hoạch":null}).ToArray();
        else throw new InvalidOperationException("Unexpected request: "+path);
        return new HttpResponseMessage(status){Content=new StringContent(JsonSerializer.Serialize(response),Encoding.UTF8,"application/json"),RequestMessage=request};
    }
}
