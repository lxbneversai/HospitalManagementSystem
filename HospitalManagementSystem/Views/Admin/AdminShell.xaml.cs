using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using HospitalManagementSystem.Models.Admin;
using HospitalManagementSystem.Services;
using HospitalManagementSystem.Views.Auth;
using HospitalManagementSystem.Views.Shared;
namespace HospitalManagementSystem.Views.Admin;
public partial class AdminShell : UserControl
{
 public event Action? SignedOut;
 public AdminService Service { get; }
 private bool _started,_busy;
 private string _route="home";
 private static readonly HashSet<string> DemoAccountEmails = new(StringComparer.OrdinalIgnoreCase)
 {
  "helloagain2@gmail.com",
  "letan.test01@example.com"
 };
 public AdminShell(AdminService? service=null){Service=service??AdminService.Default;InitializeComponent();}
 private async void View_Loaded(object sender,RoutedEventArgs e){if(_started)return;_started=true;await NavigateAsync("home");}
 private async void Navigate_Click(object sender,RoutedEventArgs e)=>await NavigateAsync((string)((Button)sender).Tag);
 private async void Reload_Click(object sender,RoutedEventArgs e)=>await NavigateAsync(_route);
 private async void SignOut_Click(object sender,RoutedEventArgs e)=>await RunAsync(async()=>{await AuthenticationService.SignOutAsync();SignedOut?.Invoke();});
 private async Task NavigateAsync(string route)=>await RunAsync(async()=>
 {
  bool isHome = route == "home";
  if (route == "profile")
  {
   var (id, email) = await PersonalAccountService.GetCurrentAsync();
   var currentAccount = (await Service.GetAccountsAsync()).FirstOrDefault(account => account.Id == id);
   UserNameText.Text = email;
   PageHost.ContentTemplate = null;
   PageHost.Content = PersonalProfileView.Build("Thông tin quản trị viên",
    [("Vai trò", "Quản trị viên"), ("Email đăng nhập", email), ("Mã tài khoản", currentAccount?.AccountCodeDisplay ?? "—")], Notify);
  }
  else
  {
  UserNameText.Text = "Quản trị viên";
  object content = route switch
  {
   "accounts" => await BuildAccountsAsync(),
   "doctors" => await BuildDoctorsAsync(),
   "receptionists" => await BuildReceptionistsAsync(),
   _ => new AdminHomeContent(await Service.GetOverviewAsync(), BuildHomeCards())
  };
  PageHost.ContentTemplate = isHome ? (DataTemplate)FindResource("AdminHome") : null;
  PageHost.Content = content;
  }
  _route = route;
  PageTitle.Text = route == "profile" ? "Thông tin cá nhân" : route == "accounts" ? "Quản lý tài khoản" : route == "doctors" ? "Quản lý bác sĩ" : route == "receptionists" ? "Quản lý lễ tân" : "Trang chủ";
  PageSubtitle.Text = route == "profile" ? "Xem thông tin tài khoản và cập nhật mật khẩu đăng nhập" : route == "accounts" ? "Phân quyền và cập nhật trạng thái tài khoản nhân viên" : route == "doctors" ? "Xem, thêm mới và cập nhật thông tin bác sĩ" : route == "receptionists" ? "Xem, thêm mới và cập nhật thông tin nhân viên lễ tân" : "";
  PageTitle.Visibility = PageSubtitle.Visibility = isHome ? Visibility.Collapsed : Visibility.Visible;
  ReloadButton.Visibility = Visibility.Visible;
  Workspace.ScrollToTop();
  foreach(Button b in NavigationPanel.Children){bool active=(string)b.Tag==route;b.Background=active?(Brush)FindResource("WorkspaceSelectionBrush"):Brushes.Transparent;b.Foreground=(Brush)FindResource(active?"WorkspaceAccentBrush":"WorkspaceNavTextBrush");b.BorderBrush=active?(Brush)FindResource("WorkspaceAccentBrush"):Brushes.Transparent;}
 });
 private sealed record AdminHomeCard(string Route, string Title, string Description, Geometry Icon, Brush Tint, Brush Accent);
 private sealed record AdminHomeContent(AdminOverview Overview, AdminHomeCard[] Cards);

 private AdminHomeCard[] BuildHomeCards() =>
 [
  new("profile", "Thông tin cá nhân", "Xem tài khoản và cập nhật mật khẩu",
   (Geometry)FindResource("ProfileIcon"), new SolidColorBrush(Color.FromRgb(225, 239, 255)), new SolidColorBrush(Color.FromRgb(24, 119, 230))),
  new("accounts", "Quản lý tài khoản", "Gán vai trò và khóa hoặc mở khóa tài khoản",
   (Geometry)FindResource("AccountIcon"), new SolidColorBrush(Color.FromRgb(225, 239, 255)), new SolidColorBrush(Color.FromRgb(24, 119, 230))),
  new("doctors", "Quản lý bác sĩ", "Xem và cập nhật thông tin bác sĩ",
   (Geometry)FindResource("DoctorIcon"), new SolidColorBrush(Color.FromRgb(225, 248, 237)), new SolidColorBrush(Color.FromRgb(24, 173, 112))),
  new("receptionists", "Quản lý lễ tân", "Xem và cập nhật thông tin nhân viên lễ tân",
   (Geometry)FindResource("ReceptionistIcon"), new SolidColorBrush(Color.FromRgb(242, 231, 255)), new SolidColorBrush(Color.FromRgb(137, 65, 220)))
 ];
 private async Task<UIElement> BuildAccountsAsync()
 {
  var accounts=await Service.GetAccountsAsync();
  accounts.RemoveAll(account => DemoAccountEmails.Contains(account.Email));
  var card=Card();var content=new StackPanel();content.Children.Add(TitleRow("Danh sách tài khoản","Tạo tài khoản nhân viên",()=>_ = CreateStaffAccountAsync()));
  var search=Input("Tìm theo mã, tên đăng nhập hoặc email");search.Margin=new Thickness(0,0,0,12);content.Children.Add(search);
  var grid=BuildTable();AddCol(grid,"Mã tài khoản","AccountCodeDisplay",.85);AddCol(grid,"Tên đăng nhập","LoginName",1.1);AddCol(grid,"Email","Email",1.5);AddCol(grid,"Vai trò","RoleLabel",1.05);AddCol(grid,"Trạng thái","StatusLabel",1.05);
  grid.Columns.Add(new DataGridTemplateColumn
  {
   Header = "Thao tác", Width = DataGridLength.Auto,
   CellTemplate = (DataTemplate)FindResource("AdminAccountActions")
  });
  grid.ItemsSource=accounts;
  search.TextChanged+=(_,_)=>grid.ItemsSource=accounts.Where(a=>Match(a.AccountCode,search.Text)||Match(a.LoginName,search.Text)||Match(a.Email,search.Text)||Match(a.FullName,search.Text)).ToList();content.Children.Add(grid);
  content.Children.Add(Note("Chỉ quản trị viên mới được thay đổi quyền truy cập. Tài khoản bác sĩ và lễ tân cần có hồ sơ tương ứng."));card.Child=content;return card;
 }
 private async Task<UIElement> BuildDoctorsAsync()
 {
  var doctors=await Service.GetDoctorsAsync();var card=Card();var content=new StackPanel();content.Children.Add(TitleRow("Danh sách bác sĩ","Thêm mới bác sĩ",()=>_ = EditDoctorAsync(null)));
  var filters=new Grid{Margin=new Thickness(0,0,0,12)};filters.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1.2,GridUnitType.Star)});filters.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(12)});filters.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(.7,GridUnitType.Star)});
  var search=Input("Tìm theo tên hoặc mã bác sĩ");var specialty=new ComboBox{Style=(Style)FindResource("WorkspaceSelect"),Margin=new Thickness(0,0,0,0)};specialty.Items.Add("Tất cả chuyên khoa");foreach(var s in doctors.Select(d=>d.Specialty).Where(s=>!string.IsNullOrWhiteSpace(s)).Distinct().OrderBy(s=>s))specialty.Items.Add(s);specialty.SelectedIndex=0;Grid.SetColumn(search,0);Grid.SetColumn(specialty,2);filters.Children.Add(search);filters.Children.Add(specialty);content.Children.Add(filters);
  var grid=BuildTable();AddCol(grid,"Mã bác sĩ","DoctorCode",.8);AddCol(grid,"Họ và tên","FullName",1.3);AddCol(grid,"Chuyên khoa","Specialty",1.1);AddCol(grid,"Số điện thoại","Phone",1);AddCol(grid,"Email","Email",1.2);
  AddActions<AdminDoctor>(grid, ("Xem chi tiết", doctor => { ShowDoctorDetails(doctor); return Task.CompletedTask; }),
    ("Cập nhật", EditDoctorAsync), ("Lịch làm việc", EditDoctorScheduleAsync), ("Xóa", DeleteDoctorAsync));
  grid.ItemsSource=doctors;
  void Filter(){var q=search.Text;var sp=specialty.SelectedIndex<=0?"":specialty.SelectedItem?.ToString()??"";grid.ItemsSource=doctors.Where(d=>(string.IsNullOrWhiteSpace(sp)||d.Specialty==sp)&&(Match(d.FullName,q)||Match(d.DoctorCode,q)||Match(d.Specialty,q))).ToList();}
  search.TextChanged+=(_,_)=>Filter();specialty.SelectionChanged+=(_,_)=>Filter();content.Children.Add(grid);card.Child=content;return card;
 }
 private async Task<UIElement> BuildReceptionistsAsync()
 {
  var staff=await Service.GetReceptionistsAsync();var card=Card();var content=new StackPanel();content.Children.Add(TitleRow("Danh sách nhân viên lễ tân","Thêm mới nhân viên",()=>_ = EditReceptionistAsync(null)));
  var search=Input("Tìm theo tên hoặc mã nhân viên lễ tân");search.Margin=new Thickness(0,0,0,12);content.Children.Add(search);var grid=BuildTable();AddCol(grid,"Mã nhân viên","EmployeeCode",.9);AddCol(grid,"Họ và tên","FullName",1.2);AddCol(grid,"Số điện thoại","Phone",1);AddCol(grid,"Email","Email",1.2);AddCol(grid,"Ca làm việc","WorkShift",1);
  AddActions<AdminReceptionist>(grid, ("Xem chi tiết", receptionist => { ShowReceptionistDetails(receptionist); return Task.CompletedTask; }),
    ("Cập nhật", EditReceptionistAsync), ("Xóa", DeleteReceptionistAsync));
  grid.ItemsSource=staff;
  search.TextChanged+=(_,_)=>grid.ItemsSource=staff.Where(r=>Match(r.FullName,search.Text)||Match(r.EmployeeCode,search.Text)||Match(r.Phone,search.Text)||Match(r.Email,search.Text)).ToList();content.Children.Add(grid);card.Child=content;return card;
 }
 private Border TitleRow(string title,string? action=null,Action? onClick=null)
 {
  var grid = new Grid();
  grid.ColumnDefinitions.Add(new ColumnDefinition());
  grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
  grid.Children.Add(new TextBlock
  {
   Text = title,
   Style = (Style)FindResource("WorkspaceSection"),
   Margin = new Thickness(0, 0, 12, 0),
   VerticalAlignment = VerticalAlignment.Center
  });
  if (!string.IsNullOrWhiteSpace(action) && onClick is not null)
  {
   var button = PrimaryButton(action, onClick);
   Grid.SetColumn(button, 1);
   grid.Children.Add(button);
  }
  return new Border
  {
   BorderBrush = (Brush)FindResource("WorkspaceDividerBrush"),
   BorderThickness = new Thickness(0, 0, 0, 1),
   Padding = new Thickness(0, 0, 0, 12),
   Margin = new Thickness(0, 0, 0, 14),
   Child = grid
  };
 }
 private async Task EditDoctorAsync(AdminDoctor? item)
 {
  var form=new StackPanel();var code=FormField(form,"Mã bác sĩ",item?.DoctorCode??"Tự động tạo khi lưu");code.IsReadOnly=true;var name=FormField(form,"Họ và tên",item?.FullName);var specialty=FormField(form,"Chuyên khoa",item?.Specialty);var phone=FormField(form,"Số điện thoại",item?.Phone);var email=FormField(form,"Email",item?.Email);
  var dialog=Dialog(item is null?"Thêm mới bác sĩ":"Cập nhật bác sĩ");dialog.Content=DialogContent(form,async()=>{await Service.SaveDoctorAsync(item?.Id,item?.DoctorCode??"",name.Text,specialty.Text,phone.Text,email.Text);dialog.DialogResult=true;});
  if(dialog.ShowDialog()==true){await NavigateAsync("doctors");Notify(item is null?"Đã thêm bác sĩ.":"Đã cập nhật bác sĩ.");}
 }
 private async Task CreateStaffAccountAsync()
 {
  var form = new StackPanel();
  var role = new ComboBox { Style = (Style)FindResource("WorkspaceSelect"), Margin = new Thickness(0, 0, 0, 8) };
  role.Items.Add(new ComboBoxItem { Content = "Bác sĩ", Tag = "doctor" });
  role.Items.Add(new ComboBoxItem { Content = "Nhân viên lễ tân", Tag = "receptionist" });
  role.Items.Add(new ComboBoxItem { Content = "Bệnh nhân", Tag = "patient" });
  AddFormLabel(form, "Vai trò");
  form.Children.Add(role);
  var email = FormField(form,"Email đăng nhập",null);
  var name = FormField(form,"Họ và tên",null);
  var staffFields = new StackPanel();
  form.Children.Add(staffFields);
  FormField(staffFields,"Mã nhân viên","Tự sinh khi lưu").IsReadOnly = true;
  var phone = FormField(form,"Số điện thoại",null);
  var doctorFields = new StackPanel();
  var receptionistFields = new StackPanel();
  var patientFields = new StackPanel();
  form.Children.Add(doctorFields);
  form.Children.Add(receptionistFields);
  form.Children.Add(patientFields);
  var specialty = FormField(doctorFields,"Chuyên khoa",null);
  var shift = FormField(receptionistFields,"Ca làm việc (nếu có)",null);
  var birth = FormField(patientFields,"Ngày sinh (dd/MM/yyyy)",null);
  AddFormLabel(patientFields, "Giới tính");
  var gender = new ComboBox { Style = (Style)FindResource("WorkspaceSelect"), ItemsSource = new[] { "Nam", "Nữ" } };
  patientFields.Children.Add(gender);
  var password = AddPasswordField(form,"Mật khẩu khởi tạo");
  var confirmation = AddPasswordField(form,"Xác nhận mật khẩu");
  string SelectedRole() => (role.SelectedItem as ComboBoxItem)?.Tag as string ?? "";
  role.SelectionChanged += (_,_) =>
  {
   var selected = SelectedRole();
   staffFields.Visibility = selected == "patient" ? Visibility.Collapsed : Visibility.Visible;
   doctorFields.Visibility = selected == "doctor" ? Visibility.Visible : Visibility.Collapsed;
   receptionistFields.Visibility = selected == "receptionist" ? Visibility.Visible : Visibility.Collapsed;
   patientFields.Visibility = selected == "patient" ? Visibility.Visible : Visibility.Collapsed;
  };
  role.SelectedIndex = 0;
  var dialog=Dialog("Tạo tài khoản nhân viên");
  dialog.Content=DialogContent(form,async()=>
  {
   if(password.Password != confirmation.Password) throw new ArgumentException("Mật khẩu xác nhận không khớp.");
   var selected = SelectedRole();
   DateOnly? dateOfBirth = null;
   if (selected == "patient")
   {
    if (!DateOnly.TryParseExact(birth.Text.Trim(), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
     throw new ArgumentException("Nhập ngày sinh hợp lệ theo định dạng dd/MM/yyyy.");
    dateOfBirth = date;
   }
   await Service.CreateStaffAccountAsync(new StaffAccountCreation
   {
    Email=email.Text, Password=password.Password,
    Role=selected,
    FullName=name.Text, Phone=phone.Text,
    Specialty=specialty.Text, WorkShift=shift.Text,
    DateOfBirth=dateOfBirth, Gender=gender.SelectedItem as string ?? ""
   });
   password.Clear(); confirmation.Clear();
   dialog.DialogResult=true;
  }, scrollForm: true);
  if(dialog.ShowDialog()==true)
  {
   await NavigateAsync("accounts");
   Notify(SelectedRole() == "patient"
    ? "Đã tạo tài khoản đăng nhập và liên kết hồ sơ bệnh nhân."
    : "Đã tạo tài khoản và hồ sơ nhân viên. Hãy gửi email đăng nhập và mật khẩu khởi tạo cho nhân viên.");
  }
 }
 private async Task EditDoctorScheduleAsync(AdminDoctor doctor)
 {
  var schedules = await Service.GetDoctorSchedulesAsync(doctor.Id);
  var rows = new System.Collections.ObjectModel.ObservableCollection<ScheduleEditRow>(
   schedules.Select(s=>new ScheduleEditRow { DayOfWeek=s.DayOfWeek,StartTime=s.StartLabel,EndTime=s.EndLabel }));
  var grid = new DataGrid
  {
   ItemsSource=rows, AutoGenerateColumns=false, CanUserAddRows=false, CanUserDeleteRows=false,
   CanUserResizeColumns=true, HeadersVisibility=DataGridHeadersVisibility.Column,
   MinHeight=220, MaxHeight=440, Margin=new Thickness(0,0,0,12),
   GridLinesVisibility=DataGridGridLinesVisibility.Horizontal
  };
  var days = new[] { new DayChoice(1,"Thứ Hai"),new DayChoice(2,"Thứ Ba"),new DayChoice(3,"Thứ Tư"),new DayChoice(4,"Thứ Năm"),new DayChoice(5,"Thứ Sáu"),new DayChoice(6,"Thứ Bảy"),new DayChoice(7,"Chủ Nhật") };
  grid.Columns.Add(new DataGridComboBoxColumn { Header="Ngày trong tuần", ItemsSource=days, DisplayMemberPath=nameof(DayChoice.Label), SelectedValuePath=nameof(DayChoice.Value), SelectedValueBinding=new Binding(nameof(ScheduleEditRow.DayOfWeek)), Width=new DataGridLength(1.2,DataGridLengthUnitType.Star) });
  grid.Columns.Add(new DataGridTextColumn { Header="Bắt đầu (HH:mm)", Binding=new Binding(nameof(ScheduleEditRow.StartTime)) { UpdateSourceTrigger=UpdateSourceTrigger.PropertyChanged }, Width=new DataGridLength(1,DataGridLengthUnitType.Star) });
  grid.Columns.Add(new DataGridTextColumn { Header="Kết thúc (HH:mm)", Binding=new Binding(nameof(ScheduleEditRow.EndTime)) { UpdateSourceTrigger=UpdateSourceTrigger.PropertyChanged }, Width=new DataGridLength(1,DataGridLengthUnitType.Star) });
  var buttons = new StackPanel { Orientation=Orientation.Horizontal, HorizontalAlignment=HorizontalAlignment.Right };
  var dialog=Dialog("Lịch làm việc · "+doctor.FullName); dialog.Width=650;
  buttons.Children.Add(SecondaryButton("Xóa khung giờ",()=>{if(grid.SelectedItem is ScheduleEditRow selected)rows.Remove(selected);}));
  buttons.Children.Add(SecondaryButton("Thêm khung giờ",()=>rows.Add(new ScheduleEditRow { DayOfWeek=1,StartTime="08:00",EndTime="17:00" })));
  buttons.Children.Add(PrimaryButton("Lưu lịch",()=>_ = SaveAsync()));
  var body=new StackPanel { Margin=new Thickness(24) };
  body.Children.Add(new TextBlock { Text="Nhập lịch theo ngày ISO: Thứ Hai = 1, Chủ Nhật = 7. Mỗi ngày có thể có nhiều khung giờ không chồng lấn.", TextWrapping=TextWrapping.Wrap, Foreground=new SolidColorBrush(Color.FromRgb(103,130,162)), Margin=new Thickness(0,0,0,12) });
  body.Children.Add(grid); body.Children.Add(buttons); dialog.Content=body;
  dialog.ShowDialog();
  async Task SaveAsync()
  {
   grid.CommitEdit(DataGridEditingUnit.Cell,true); grid.CommitEdit(DataGridEditingUnit.Row,true);
   try
   {
    var converted=rows.Select(r=>new AdminDoctorSchedule
    {
     DayOfWeek=r.DayOfWeek,
     StartTime=TimeSpan.ParseExact(r.StartTime.Trim(),@"hh\:mm",System.Globalization.CultureInfo.InvariantCulture),
     EndTime=TimeSpan.ParseExact(r.EndTime.Trim(),@"hh\:mm",System.Globalization.CultureInfo.InvariantCulture)
    }).ToList();
    await Service.SaveDoctorSchedulesAsync(doctor.Id,converted);
    dialog.DialogResult=true;
   }
   catch(Exception ex) { MessageBox.Show(ex is FormatException ? "Nhập giờ theo định dạng 24 giờ HH:mm, ví dụ 08:30." : AdminService.GetMessage(ex),"Không thể lưu lịch",MessageBoxButton.OK,MessageBoxImage.Warning); }
  }
  if(dialog.DialogResult==true)
  {
   await NavigateAsync("doctors");
   Notify("Đã cập nhật lịch làm việc của bác sĩ.");
  }
 }
 private async Task EditReceptionistAsync(AdminReceptionist? item)
 {
  var form=new StackPanel();var code=FormField(form,"Mã nhân viên",item?.EmployeeCode??"Tự động tạo khi lưu");code.IsReadOnly=true;var name=FormField(form,"Họ và tên",item?.FullName);var phone=FormField(form,"Số điện thoại",item?.Phone);var email=FormField(form,"Email",item?.Email);var shift=FormField(form,"Ca làm việc",item?.WorkShift);
  var dialog=Dialog(item is null?"Thêm nhân viên lễ tân":"Cập nhật nhân viên lễ tân");dialog.Content=DialogContent(form,async()=>{await Service.SaveReceptionistAsync(item?.Id,item?.EmployeeCode??"",name.Text,phone.Text,email.Text,shift.Text);dialog.DialogResult=true;});
  if(dialog.ShowDialog()==true){await NavigateAsync("receptionists");Notify(item is null?"Đã thêm nhân viên lễ tân.":"Đã cập nhật nhân viên lễ tân.");}
 }
 private async Task DeleteDoctorAsync(AdminDoctor item)
 {
  var dialog = Dialog("Xác nhận xóa bác sĩ");
  var body = new StackPanel { Margin = new Thickness(24) };
  body.Children.Add(new TextBlock
  {
   Text = $"Xóa hồ sơ bác sĩ {item.FullName} ({item.DoctorCode})?",
   TextWrapping = TextWrapping.Wrap
  });
  var actions = new StackPanel
  {
   Orientation = Orientation.Horizontal,
   HorizontalAlignment = HorizontalAlignment.Right,
   Margin = new Thickness(0, 16, 0, 0)
  };
  actions.Children.Add(SecondaryButton("Hủy", () => dialog.Close()));
  actions.Children.Add(PrimaryButton("Xóa hồ sơ", () => dialog.DialogResult = true));
  body.Children.Add(actions);
  dialog.Content = body;
  if (dialog.ShowDialog() != true) return;

  await RunAsync(async () =>
  {
   await Service.DeleteDoctorAsync(item.Id);
   PageHost.Content = await BuildDoctorsAsync();
   Notify("Đã xóa hồ sơ bác sĩ.");
  });
 }
 private async Task DeleteReceptionistAsync(AdminReceptionist item)
 {if(MessageBox.Show($"Xóa hồ sơ lễ tân {item.FullName}?","Xác nhận xóa",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;await RunAsync(async()=>{await Service.DeleteReceptionistAsync(item.Id);Notify("Đã xóa hồ sơ lễ tân.");PageHost.Content=await BuildReceptionistsAsync();});}
 private async Task ChangeAccountRoleAsync(AdminAccount item)
 {
  if (item.Id == Service.CurrentUserId)
  {
   Notify("Không thể thay đổi vai trò của admin đang đăng nhập.", false);
   return;
  }
  var dialog = new AccountRoleDialog(Service, item) { Owner = Window.GetWindow(this) };
  if (dialog.ShowDialog() != true) return;
  await RunAsync(() => RefreshAccountsAfterChangeAsync("Đã cập nhật vai trò."));
 }

 private async void AccountRole_Click(object sender, RoutedEventArgs e)
 {
  if (_busy || (sender as FrameworkElement)?.DataContext is not AdminAccount item) return;
  try { await ChangeAccountRoleAsync(item); }
  catch (Exception ex) { Notify(AdminService.GetMessage(ex), false); }
 }

 private async void AccountLock_Click(object sender, RoutedEventArgs e)
 {
  if (_busy || (sender as FrameworkElement)?.DataContext is not AdminAccount item) return;
  if (item.Id == Service.CurrentUserId)
  {
   Notify("Không thể khóa tài khoản admin đang đăng nhập.", false);
   return;
  }
  bool locked = !item.IsLocked;
  if (MessageBox.Show($"{(locked ? "Khóa" : "Mở khóa")} tài khoản {item.Email}?",
      "Xác nhận", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
  await RunAsync(async () =>
  {
   await Service.SetAccountLockAsync(item.Id, locked);
   await RefreshAccountsAfterChangeAsync(locked ? "Đã khóa tài khoản." : "Đã mở khóa tài khoản.");
  });
 }

 private async Task RefreshAccountsAfterChangeAsync(string message)
 {
  try
  {
   PageHost.Content = await BuildAccountsAsync();
   Notify(message);
  }
  catch (Exception ex)
  {
   // The mutation already succeeded. A failed refresh must not invite another mutation.
   PageHost.Content = null;
   Notify(message + " Chưa tải lại được danh sách. Bấm Tải lại. " + AdminService.GetMessage(ex), false);
  }
 }
 private void ShowDoctorDetails(AdminDoctor d)=>MessageBox.Show($"Mã bác sĩ: {d.DoctorCode}\nHọ tên: {d.FullName}\nChuyên khoa: {d.Specialty}\nSố điện thoại: {d.Phone}\nEmail: {d.Email??"—"}","Thông tin bác sĩ",MessageBoxButton.OK,MessageBoxImage.Information);
 private void ShowReceptionistDetails(AdminReceptionist r)=>MessageBox.Show($"Mã nhân viên: {r.EmployeeCode}\nHọ tên: {r.FullName}\nSố điện thoại: {r.Phone}\nEmail: {r.Email??"—"}\nCa làm: {r.WorkShift??"—"}","Thông tin lễ tân",MessageBoxButton.OK,MessageBoxImage.Information);
 private static void AddFormLabel(Panel panel,string label) => panel.Children.Add(new TextBlock
 {
  Text=label, FontSize=12, FontWeight=FontWeights.SemiBold,
  Foreground=new SolidColorBrush(Color.FromRgb(82,111,148)), Margin=new Thickness(0,8,0,5)
 });
 private TextBox FormField(Panel panel,string label,string? value){AddFormLabel(panel,label);var box=Input("",value);panel.Children.Add(box);return box;}
 private static PasswordField AddPasswordField(Panel panel,string label){AddFormLabel(panel,label);var box=new PasswordField{Placeholder="Nhập "+label.ToLowerInvariant()};panel.Children.Add(box);return box;}
 private UIElement DialogContent(Panel form, Func<Task> save, bool scrollForm = false)
 {
  var root = new DockPanel { Margin = new Thickness(24) };
  var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0,14,0,0) };
  var cancel = SecondaryButton("Hủy", () => Window.GetWindow(root)?.Close());
  var ok = PrimaryButton("Lưu", () => _ = SaveAsync());
  actions.Children.Add(cancel);
  actions.Children.Add(ok);
  DockPanel.SetDock(actions, Dock.Bottom);
  root.Children.Add(actions);
  root.Children.Add(scrollForm ? new ScrollViewer { Content = form, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } : form);
  return root;

  async Task SaveAsync()
  {
   if (!actions.IsEnabled) return;
   actions.IsEnabled = false;
   form.IsEnabled = false;
   var window = Window.GetWindow(root);
   void PreventClose(object? sender, System.ComponentModel.CancelEventArgs args) => args.Cancel = window?.DialogResult != true;
   if (window != null) window.Closing += PreventClose;
   try { await save(); }
   catch (Exception ex) { MessageBox.Show(AdminService.GetMessage(ex),"Không thể lưu",MessageBoxButton.OK,MessageBoxImage.Warning); }
   finally
   {
    if (window != null) window.Closing -= PreventClose;
    form.IsEnabled = true;
    actions.IsEnabled = true;
   }
  }
 }
 private static Window Dialog(string title)=>new(){Title=title,Width=500,SizeToContent=SizeToContent.Height,MaxHeight=SystemParameters.WorkArea.Height-60,WindowStartupLocation=WindowStartupLocation.CenterOwner,Owner=Application.Current.MainWindow,ResizeMode=ResizeMode.CanResize,Background=Brushes.White,FontFamily=new FontFamily("Segoe UI")};
 private DataGrid BuildTable()=>new(){Style=(Style)FindResource("WorkspaceTable"),MinHeight=220,MaxHeight=430,CanUserResizeColumns=true};
 private void AddCol(DataGrid grid, string header, string path, double star) => grid.Columns.Add(new DataGridTextColumn
 {
  Header = header,
  HeaderTemplate = (DataTemplate)FindResource("AdminColumnHeader"),
  ElementStyle = (Style)FindResource("AdminTableText"),
  Binding = new Binding(path),
  Width = new DataGridLength(star, DataGridLengthUnitType.Star)
 });
 private void AddActions<T>(DataGrid grid, params (string Label, Func<T, Task> Execute)[] actions) where T : class
 {
  var column=new DataGridTemplateColumn{Header="Thao tác",Width=DataGridLength.Auto};var panelFactory=new FrameworkElementFactory(typeof(StackPanel));panelFactory.SetValue(StackPanel.OrientationProperty,Orientation.Horizontal);
  foreach (var (label, execute) in actions) AddActionButton(panelFactory, label, execute);
  column.CellTemplate=new DataTemplate{VisualTree=panelFactory};grid.Columns.Add(column);
  void AddActionButton(FrameworkElementFactory parent,string label,Func<T,Task> action){var f=new FrameworkElementFactory(typeof(Button));f.SetValue(ContentControl.ContentProperty,label);f.SetValue(FrameworkElement.MarginProperty,new Thickness(3,0,3,0));f.SetValue(Control.PaddingProperty,new Thickness(8,5,8,5));f.SetValue(FrameworkElement.MinHeightProperty,30d);f.SetValue(FrameworkElement.StyleProperty,(Style)FindResource("WorkspaceSecondary"));f.AddHandler(Button.ClickEvent,new RoutedEventHandler(async(_,e)=>{if((e.Source as FrameworkElement)?.DataContext is T row){try{await action(row);}catch(Exception ex){Notify(AdminService.GetMessage(ex),false);}}}));parent.AppendChild(f);}
 }
 private TextBox Input(string hint,string? value=null)=>new(){Text=value??"",Tag=hint,Style=(Style)FindResource("WorkspaceInput"),Margin=new Thickness(0)};
 private Button PrimaryButton(string text, Action action)
 {
  var button = new Button
  {
   Content = text,
   Style = (Style)FindResource("PrimaryButton"),
   Padding = new Thickness(18, 10, 18, 10),
   MinHeight = 43,
   FontSize = 14
  };
  button.Click += (_, _) => action();
  return button;
 }
 private Button SecondaryButton(string text,Action action){var b=new Button{Content=text,Style=(Style)FindResource("WorkspaceSecondary"),Padding=new Thickness(12,7,12,7),Margin=new Thickness(4,0,0,0),MinHeight=30,FontSize=11};b.Click+=(_,_)=>action();return b;}
 private Border Card()=>new(){Style=(Style)FindResource("WorkspaceCard")};
 private static TextBlock Note(string text)=>new(){Text="ⓘ  "+text,Foreground=new SolidColorBrush(Color.FromRgb(123,151,185)),FontSize=11,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(2,12,0,0)};
 private static bool Match(string? source,string? query)=>string.IsNullOrWhiteSpace(query)|| (source??"").Contains(query.Trim(),StringComparison.CurrentCultureIgnoreCase);
 private sealed class ScheduleEditRow { public int DayOfWeek { get; set; } public string StartTime { get; set; }="08:00"; public string EndTime { get; set; }="17:00"; }
 private sealed record DayChoice(int Value,string Label);
 private void Notify(string text,bool success=true){StatusText.Text=text;StatusText.Foreground=new SolidColorBrush(success?Color.FromRgb(35,124,83):Color.FromRgb(180,55,55));StatusBar.Visibility=string.IsNullOrEmpty(text)?Visibility.Collapsed:Visibility.Visible;}
 private async Task RunAsync(Func<Task> action){if(_busy)return;_busy=true;NavigationPanel.IsEnabled=PageHost.IsEnabled=SignOutButton.IsEnabled=ReloadButton.IsEnabled=false;Notify("Đang xử lý...");try{await action();if(StatusText.Text=="Đang xử lý...")Notify("");}catch(Exception ex){Notify(AdminService.GetMessage(ex),false);}finally{_busy=false;NavigationPanel.IsEnabled=PageHost.IsEnabled=SignOutButton.IsEnabled=ReloadButton.IsEnabled=true;}}
}
