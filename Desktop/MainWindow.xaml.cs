using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml;
using Microsoft.Win32;
using UnattendLocal.Core;
using UnattendLocal.Localization;
namespace UnattendLocal.Desktop;
public partial class MainWindow : Window {
 private readonly MainViewModel vm=new(); private bool loading; 
 public MainWindow()
 {
  InitializeComponent();
  Rect workArea = SystemParameters.WorkArea;
  Width = Math.Clamp(workArea.Width, MinWidth, Width);
  Height = Math.Clamp(workArea.Height, MinHeight, Height);
  DataContext = vm;
  InitializeSidebar();
  InitializeSettingsSearch();
  _ = new WindowScrollPosition(this, Pages);
  SourceInitialized += WatchWindowsDisplay;
  ContentRendered += RefreshStartupIcon;
  Activated += (_, _) => RefreshSystemDisplay();
  InitializeConfigurationDrop();
  InitializeDisplayMenus();
  Language = System.Windows.Markup.XmlLanguage.GetLanguage(UiText.Language);
  if (App.LanguageWarning is string warning) vm.Status = UiText.Source(warning);
 }

 // Keep the XAML icon for startup. Publish a fresh multi-size frame once the
 // native window is visible, so the shell can pick up both window icon sizes.
 private void RefreshStartupIcon(object? sender, EventArgs args)
 {
  ContentRendered -= RefreshStartupIcon;
  if (!IsLoaded || !ShowInTaskbar) return;
  try
  {
   var resource = new Uri("/UnattendLocal;component/Assets/App.ico", UriKind.Relative);
   using var stream = Application.GetResourceStream(resource)?.Stream;
   if (stream == null) return;
   var decoder = new IconBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
   var frame = decoder.Frames.MaxBy(f => f.PixelWidth * (long)f.PixelHeight);
   if (frame == null) return;
   frame.Freeze();
   SetCurrentValue(IconProperty, frame);
  }
  catch (Exception ex) when (ex is IOException or NotSupportedException or InvalidOperationException)
  {
   // A failed refresh must not remove the original icon or interrupt startup.
   System.Diagnostics.Debug.WriteLine(ex);
  }
 }

 private void PlanPageScrollChanged(object sender, ScrollChangedEventArgs e)
 {
  if (!ReferenceEquals(e.OriginalSource, PlanPageScroll) || !PlanPageScroll.IsVisible)
   return;

  // Keep the opening view between paragraphs without changing the scroll extent.
  UpdateRecommendationVisibility(NetworkRecommendationDescription);
  UpdateRecommendationVisibility(SharedRecommendationDescription);
  UpdateRecommendationVisibility(WindowsRecommendationDescription);
 }

 private void UpdateRecommendationVisibility(TextBlock paragraph)
 {
  if (PlanPageScroll.VerticalOffset > 0 || !paragraph.IsVisible)
  {
   paragraph.Opacity = 1;
   return;
  }

  double top = paragraph.TranslatePoint(new Point(), PlanPageScroll).Y;
  double bottom = top + paragraph.ActualHeight;
  double viewport = PlanPageScroll.ViewportHeight;
  paragraph.Opacity = top < viewport && bottom > viewport ? 0 : 1;
 }

 private System.Windows.Interop.HwndSource? displaySource;
 private void WatchWindowsDisplay(object? sender, EventArgs args)
 {
  UiTheme.UpdateTitleBar(this);
  displaySource = System.Windows.Interop.HwndSource.FromHwnd(new System.Windows.Interop.WindowInteropHelper(this).Handle);
  displaySource?.AddHook(WindowsSettingsChanged);
  Closed += (_, _) => displaySource?.RemoveHook(WindowsSettingsChanged);
 }

 private IntPtr WindowsSettingsChanged(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
 {
  const int WmSettingChange = 0x001A, WmThemeChanged = 0x031A;
  if (message is WmSettingChange or WmThemeChanged)
   Dispatcher.InvokeAsync(RefreshSystemDisplay);
  return IntPtr.Zero;
 }

 private void RefreshSystemDisplay()
 {
  if (!IsLoaded) return;
  UiTheme.RefreshSystemTheme();
  if (UiText.LanguagePreference == DisplayLanguage.SystemDefault)
  {
   string language = WindowsDisplay.Language;
   if (UiText.Language != DisplayLanguage.Resolve(DisplayLanguage.SystemDefault, language))
    ChangeLanguage(DisplayLanguage.SystemDefault, language);
  }
 }

 private void InitializeDisplayMenus()
 {
  void Add(ContextMenu menu, string code, RoutedEventHandler click)
  {
   var item = new MenuItem { Tag = code, IsCheckable = false };
   item.Click += click;
   menu.Items.Add(item);
  }
  Add(LanguagePickerMenu, DisplayLanguage.SystemDefault, LanguageMenuItemClick);
  foreach (var language in UiText.Languages) Add(LanguagePickerMenu, language.Code, LanguageMenuItemClick);
  foreach (string choice in new[] { UiPreferences.SystemTheme, "Light", "Dark" })
   Add(ThemePickerMenu, choice, ThemeMenuItemClick);
  LanguagePickerMenu.Opened += (_, _) => RefreshDisplayMenus();
  ThemePickerMenu.Opened += (_, _) => RefreshDisplayMenus();
  RefreshDisplayMenus();
 }

 private void LanguageMenuItemClick(object sender, RoutedEventArgs e)
 {
  if (sender is not MenuItem { Tag: string choice } || !UiPreferences.ValidLanguage(choice)) return;
  ChangeLanguage(choice, WindowsDisplay.Language);
  if (!UiPreferences.SaveLanguage(choice)) vm.Status = UiText.Source("text.971741bbc9ca");
 }

 private void ChangeLanguage(string choice, string windowsLanguage)
 {
  var code = DisplayLanguage.Resolve(choice, windowsLanguage);
  bool changed = code != UiText.Language;
  var pack = Path.Combine(AppContext.BaseDirectory, "Languages", code + ".json");
  bool rejected = changed && File.Exists(pack) && !UiText.LoadExternalPack(code, pack, out _);
  UiText.SetLanguagePreference(choice, windowsLanguage);
  RefreshDisplayMenus();
  if (changed)
  {
   Language = System.Windows.Markup.XmlLanguage.GetLanguage(code);
   vm.RefreshPreviewLanguage();
  }
  if (rejected) vm.Status = UiText.Source("language.packRejected");
 }

 private void ThemeMenuItemClick(object sender, RoutedEventArgs e)
 {
  if (sender is not MenuItem { Tag: string theme } || !UiPreferences.ValidTheme(theme)) return;
  if (!UiTheme.Apply(theme)) vm.Status = UiText.Source("text.7e775a45f5e6");
  RefreshDisplayMenus();
 }

 private void RefreshDisplayMenus()
 {
  string automatic = UiText.Get("appearance.system");
  foreach (var item in LanguagePickerMenu.Items.OfType<MenuItem>())
  {
   if (item.Tag is not string code) continue;
   item.Header = code == DisplayLanguage.SystemDefault ? automatic :
    UiText.Languages.First(l => l.Code == code).MenuLabel();
   item.IsChecked = code == UiText.LanguagePreference;
  }
  foreach (var item in ThemePickerMenu.Items.OfType<MenuItem>())
  {
   item.Header = item.Tag switch
   {
    "Light" => UiText.Get("text.aa0819dfc4d8"),
    "Dark" => UiText.Get("text.a6b75d068032"),
    _ => automatic
   };
   item.IsChecked = Equals(item.Tag, UiTheme.Preference);
  }
  ThemeSystem.Visibility = UiTheme.Preference == UiPreferences.SystemTheme ? Visibility.Visible : Visibility.Collapsed;
  ThemeSun.Visibility = UiTheme.Preference == "Light" ? Visibility.Visible : Visibility.Collapsed;
  ThemeMoon.Visibility = UiTheme.Preference == "Dark" ? Visibility.Visible : Visibility.Collapsed;
 }
 private void OpenToolbarMenu(object sender, RoutedEventArgs e)
 {
  if (sender is not Button { ContextMenu: { } menu } button) return;
  menu.PlacementTarget = button;
  menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
  menu.IsOpen = true;
 }
 private void AboutSectionClick(object s,RoutedEventArgs e){if(s is MenuItem {Tag:string section}&&int.TryParse(section,out var index))Run(()=>new AboutWindow(index){Owner=this}.ShowDialog());}
 private void Run(Action action){try{action();}catch(Exception e){
  vm.Status=global::UnattendLocal.Localization.UiText.Source("text.63026f42b636");
  var location=ConfigurationErrorLocation.FromException(e);
  if(ErrorDialog.Show(this,e,location:location?.Path,actionText:location?.ActionText??global::UnattendLocal.Localization.UiText.Source("text.90e01acb5c9e"))&&location is not null){
   if(location.UserIndex is int index&&index>=0&&index<vm.Plan.Users.Count)vm.SelectedUser=vm.Plan.Users[index];
   if(location.ScriptIndex is int scriptIndex&&scriptIndex>=0&&scriptIndex<vm.Plan.Scripts.Count)vm.SelectedScript=vm.Plan.Scripts[scriptIndex];
   NavigateToSetting(location.Setting, SettingNavigationMode.ValidationError);
  }
 }}
 private void UserPasswordChanged(object s,RoutedEventArgs e){if(!loading&&!vm.IsLoadingPlan&&s is PasswordBox b&&b.DataContext is UserEntry u){u.Password=b.Password;u.NeedsPassword=false;}}
 private void UserContextChanged(object s,DependencyPropertyChangedEventArgs e){SyncUserPassword((PasswordBox)s);}
 private void UserPasswordLoaded(object s,RoutedEventArgs e){SyncUserPassword((PasswordBox)s);}
 private void SyncUserPassword(PasswordBox b){var previous=loading;loading=true;try{b.Password=(b.DataContext as UserEntry)?.Password??"";}finally{loading=previous;}}
 private void BuiltinPasswordChanged(object s,RoutedEventArgs e){if(!loading&&!vm.IsLoadingPlan){vm.Plan.BuiltinAdministratorPassword=((PasswordBox)s).Password;vm.Plan.NeedsBuiltinAdministratorPassword=false;}}
 private void BuiltinPasswordLoaded(object s,RoutedEventArgs e){var previous=loading;loading=true;try{((PasswordBox)s).Password=vm.Plan.BuiltinAdministratorPassword;}finally{loading=previous;}}
 private void WifiPasswordChanged(object s,RoutedEventArgs e){if(!loading&&!vm.IsLoadingPlan){vm.Plan.WifiPassword=((PasswordBox)s).Password;vm.Plan.NeedsWifiPassword=false;}}
 private void AddUser(object s,RoutedEventArgs e){int i=1;while(vm.Plan.Users.Any(u=>u.Name.Equals("User"+i,StringComparison.OrdinalIgnoreCase)))i++;var u=new UserEntry{Name=vm.Plan.ConfigurationMode==global::UnattendLocal.Localization.UiText.Source("text.cb1e0e22c7de")&&vm.Plan.CustomStartingPoint==global::UnattendLocal.Localization.UiText.Source("text.12a6c9d91dc8")?"":"User"+i,Administrator=vm.Plan.Users.Count==0};vm.Plan.Users.Add(u);vm.SelectedUser=u;}
 private void RemoveUser(object s,RoutedEventArgs e){if(vm.SelectedUser is {} u)vm.Plan.Users.Remove(u);vm.SelectedUser=vm.Plan.Users.FirstOrDefault();}
 private bool Discard()=>LocalizedMessageBox.Show(this,global::UnattendLocal.Localization.UiText.Source("text.b4357b2f2197"),global::UnattendLocal.Localization.UiText.Source("text.f3d0cbb84a11"),MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes;
 private void Load(InstallPlan p){var previous=loading;loading=true;try{vm.Plan=p;vm.SelectedUser=p.Users.FirstOrDefault();WifiPassword.Password=p.WifiPassword;BuiltinAdministratorPassword.Password=p.BuiltinAdministratorPassword;vm.Preview=global::UnattendLocal.Localization.UiText.Source("text.752e25c039af");vm.Status=p.XmlComponents.Any(row=>row.Enabled&&string.IsNullOrWhiteSpace(row.Content))?global::UnattendLocal.Localization.UiText.Source("text.e3f69b9966a6"):p.Scripts.Any(row=>row.IsRemovedType)?global::UnattendLocal.Localization.UiText.Source("text.e3dd9f9604bc"):global::UnattendLocal.Localization.UiText.Source("text.c8e08c93e59a");}finally{loading=previous;}}
 private void AddXmlComponentClick(object s,RoutedEventArgs e)=>Run(()=>{if(vm.Plan.XmlComponents.Count>=AdditionalXmlSettings.MaxCount)throw new ArgumentException(global::UnattendLocal.Localization.UiText.Source("text.e0be0678cd02"));var row=new XmlComponentEntry();vm.Plan.XmlComponents.Add(row);vm.SelectedXmlComponent=row;});
 private void RemoveXmlComponentClick(object s,RoutedEventArgs e){if(vm.SelectedXmlComponent is {} row)vm.Plan.XmlComponents.Remove(row);}
 private void DuplicateXmlComponentClick(object sender, RoutedEventArgs e) =>
  Run(vm.DuplicateSelectedXmlComponent);
 private void MoveXmlComponentClick(object sender, RoutedEventArgs e)
 {
  if (sender is Button { Tag: string direction })
   vm.MoveSelectedXmlComponent(up: direction == "up");
 }
 private void ImportXmlComponentClick(object sender, RoutedEventArgs e) => Run(() =>
 {
  if (vm.Plan.XmlComponents.Count >= AdditionalXmlSettings.MaxCount)
   throw new ArgumentException(global::UnattendLocal.Localization.UiText.Source("text.e0be0678cd02"));
  var dialog = new OpenFileDialog
  {
   Title = global::UnattendLocal.Localization.UiText.Get("xml.importDraft"),
   Filter = global::UnattendLocal.Localization.UiText.Get("xml.draftFilter")
  };
  if (dialog.ShowLocalized(this) != true) return;
  var target = new XmlFragmentImportWindow(dialog.FileName, vm.SelectedXmlComponent) { Owner = this };
  if (target.ShowDialog() != true || target.Draft is not {} draft) return;
  vm.Plan.XmlComponents.Add(draft);
  vm.SelectedXmlComponent = draft;
  vm.Status = global::UnattendLocal.Localization.UiText.Source("xml.draftImported");
 });
 private void SaveXmlComponentClick(object sender, RoutedEventArgs e)
 {
  if (vm.SelectedXmlComponent is not {} row) return;
  try
  {
   var dialog = new SaveFileDialog
   {
    Title = UiText.Get("xml.saveDraft"),
    Filter = UiText.Get("xml.draftFilter"),
    DefaultExt = ".xml",
    AddExtension = true,
    OverwritePrompt = true,
    FileName = "fragment.xml"
   };
   if (dialog.ConfirmSave(this) is not bool overwrite) return;
   AdditionalXmlSettings.WriteDraft(dialog.FileName, row, overwrite);
   vm.Status = UiText.Source("xml.draftSaved");
  }
  catch (Exception error)
  {
   vm.Status = UiText.Source("xml.draftSaveFailed");
   ErrorDialog.Show(this, error, vm.Status);
  }
 }
 private void XmlComponentExampleClick(object s,RoutedEventArgs e)=>Run(()=>{if(vm.Plan.XmlComponents.Count>=AdditionalXmlSettings.MaxCount)throw new ArgumentException(global::UnattendLocal.Localization.UiText.Source("text.e0be0678cd02"));var row=new XmlComponentEntry{Content=AdditionalXmlSettings.LocalizedExample()};vm.Plan.XmlComponents.Add(row);vm.SelectedXmlComponent=row;vm.Status=global::UnattendLocal.Localization.UiText.Source("text.fbe871ae011e");});
 private void AddOemSupportClick(object sender, RoutedEventArgs e) => Run(() =>
 {
  if (vm.Plan.XmlComponents.Count >= AdditionalXmlSettings.MaxCount)
   throw new ArgumentException(UiText.Source("text.e0be0678cd02"));
  var draft = AdditionalXmlSettings.CreateOemSupportDraft(OemSupportProvider.Text, OemSupportWebsite.Text);
  vm.Plan.XmlComponents.Add(draft);
  vm.SelectedXmlComponent = draft;
  OemSupportProvider.Clear();
  OemSupportWebsite.Clear();
  OemSupportForm.IsExpanded = false;
  vm.Status = UiText.Source("xml.oem.added");
 });
 private void AddOfflineDriverClick(object sender, RoutedEventArgs e) => Run(() =>
 {
  if (vm.Plan.XmlComponents.Count >= AdditionalXmlSettings.MaxCount)
   throw new ArgumentException(UiText.Source("text.e0be0678cd02"));
  var draft = AdditionalXmlSettings.CreateOfflineDriverDraft(OfflineDriverPaths.Text);
  vm.Plan.XmlComponents.Add(draft);
  vm.SelectedXmlComponent = draft;
  OfflineDriverPaths.Clear();
  OfflineDriverForm.IsExpanded = false;
  vm.Status = UiText.Source("xml.offlineDrivers.added");
 });
 private void SetupLogsClick(object sender, RoutedEventArgs e) =>
  Run(() => new SetupLogWindow { Owner = this }.ShowDialog());

 private void CheckXmlComponentClick(object s,RoutedEventArgs e)=>Run(()=>{if(vm.SelectedXmlComponent is not {} row)throw new ArgumentException(global::UnattendLocal.Localization.UiText.Source("text.d9c31bccd272"));_=AdditionalXmlSettings.Parse(row);vm.Status=global::UnattendLocal.Localization.UiText.Source("text.57e53e8bea9e");});
 private void QuickPresetClick(object s,RoutedEventArgs e){
  if(s is not FrameworkElement {Tag:string kind})return;
  var plan=QuickPresets.Create(kind);
  string details=kind==QuickPresets.LocalAccount
   ? global::UnattendLocal.Localization.UiText.Source("text.c70dfacdd3e8")
   : global::UnattendLocal.Localization.UiText.Source("text.89a00025649c");
  if(LocalizedMessageBox.Show(this,global::UnattendLocal.Localization.UiText.Concat(new object?[] { details, global::UnattendLocal.Localization.UiText.Source("text.8066a4f44651") },new bool[]{false,false}),UiText.Format("v167.presetTitle",kind),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  Load(plan);Pages.SelectedIndex=0;vm.Status=UiText.Format("v167.presetDone",kind);
 }
 private void NewCustomClick(object s,RoutedEventArgs e){if(Discard()){Load(InstallPlan.NewCustom());vm.Status=global::UnattendLocal.Localization.UiText.Source("text.bf343d68e487");}}
 private void NewClick(object s,RoutedEventArgs e){if(Discard())Load(InstallPlan.New());}
 private void ConfigurationModeChanged(object s,SelectionChangedEventArgs e){
  if(loading||vm.IsLoadingPlan||s is not ComboBox b||e.RemovedItems.Count==0||b.SelectedItem is not ComboBoxItem item||item.Content?.ToString()!=global::UnattendLocal.Localization.UiText.Source("text.cb1e0e22c7de"))return;
  var dialog=new Window{Owner=this,Title=global::UnattendLocal.Localization.UiText.Translate(global::UnattendLocal.Localization.UiText.Source("text.ceb0a769892d")),SizeToContent=SizeToContent.WidthAndHeight,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false};
  var panel=new StackPanel{Margin=new Thickness(24),Width=480};panel.Children.Add(new TextBlock{Text=global::UnattendLocal.Localization.UiText.Translate(global::UnattendLocal.Localization.UiText.Source("text.f5e9b8f55f20")),TextWrapping=TextWrapping.Wrap});
  var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,16,0,0)};
  bool? choice=null;
  var reset=new Button{Content=UiText.Get("text.e4804b0350c5")};reset.Click+=(_,_)=>{choice=true;dialog.DialogResult=true;};
  var keep=new Button{Content=UiText.Get("text.f0866be5e5a3")};keep.Click+=(_,_)=>{choice=false;dialog.DialogResult=true;};
  var cancel=new Button{Content=UiText.Get("text.2cd0f3be8738"),IsCancel=true};buttons.Children.Add(reset);buttons.Children.Add(keep);buttons.Children.Add(cancel);panel.Children.Add(buttons);dialog.Content=panel;
  dialog.SourceInitialized+=(_,_)=>UiTheme.UpdateTitleBar(dialog);
  dialog.ShowDialog();var result=choice;if(result==true){Load(InstallPlan.NewCustom());vm.Status=global::UnattendLocal.Localization.UiText.Source("text.bd3484eaffe7");}
  else if(result==false){vm.Plan.ConfigurationMode=global::UnattendLocal.Localization.UiText.Source("text.cb1e0e22c7de");vm.Plan.CustomStartingPoint=global::UnattendLocal.Localization.UiText.Source("text.f0866be5e5a3");}
  else{loading=true;try{vm.Plan.ConfigurationMode=global::UnattendLocal.Localization.UiText.Source("text.933c2fd10345");}finally{loading=false;}}
 }
 private void OpenClick(object s,RoutedEventArgs e)=>Run(()=>{
  var dialog=new OpenFileDialog{Filter=UiText.Get("plan.open.filter"),Title=UiText.Get("plan.open")};
  if(dialog.ShowLocalized(this)==true)ImportConfigurationFile(dialog.FileName);
  else vm.Status=UiText.Source("plan.open.cancel");
 });
 private void ImportWifiProfileClick(object s,RoutedEventArgs e)=>Run(()=>{var d=new OpenFileDialog{Filter=global::UnattendLocal.Localization.UiText.Translate(global::UnattendLocal.Localization.UiText.Source("text.b05d59acd5ff")),Title=global::UnattendLocal.Localization.UiText.Translate(global::UnattendLocal.Localization.UiText.Source("text.83662e044811"))};if(d.ShowLocalized(this)!=true)return;var text=TextFileImport.Read(d.FileName,2L*1024*1024,global::UnattendLocal.Localization.UiText.Source("text.4d8c95c9efd6"));_=WifiSettings.ReadProfile(text);vm.Plan.WifiProfileXml=text;vm.Status=global::UnattendLocal.Localization.UiText.Source("text.21910a5ae514");});
 private void ValidateWifiProfileClick(object s,RoutedEventArgs e)=>Run(()=>{_=ConfigurationValidationException.Read(nameof(InstallPlan.WifiProfileXml),()=>WifiSettings.ReadProfile(vm.Plan.WifiProfileXml));vm.Status=global::UnattendLocal.Localization.UiText.Source("text.2143ae1d0ce3");});
 private void ImportAppLockerClick(object s,RoutedEventArgs e)=>Run(()=>{var d=new OpenFileDialog{Filter=global::UnattendLocal.Localization.UiText.Translate(global::UnattendLocal.Localization.UiText.Source("text.ab7f0e83ac46")),Title=global::UnattendLocal.Localization.UiText.Translate(global::UnattendLocal.Localization.UiText.Source("text.cc905c3b5184"))};if(d.ShowLocalized(this)!=true)return;var text=TextFileImport.Read(d.FileName,AppControlSettings.MaxLength*4L,global::UnattendLocal.Localization.UiText.Source("text.e2f2859ef687"));_=AppControlSettings.ReadPolicy(text);if(!string.IsNullOrWhiteSpace(vm.Plan.AppLockerPolicyXml)&&LocalizedMessageBox.Show(this,global::UnattendLocal.Localization.UiText.Source("text.cb4f9f9d7056"),global::UnattendLocal.Localization.UiText.Source("text.cc905c3b5184"),MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;vm.Plan.AppLockerPolicyXml=text;vm.Status=global::UnattendLocal.Localization.UiText.Source("text.f4eb02fd233e");});
 private void ValidateAppLockerClick(object sender, RoutedEventArgs e) => Run(() =>
 {
  var review = ConfigurationValidationException.Read(nameof(InstallPlan.AppLockerPolicyXml),()=>AppControlSettings.ReviewPolicy(vm.Plan.AppLockerPolicyXml));
  vm.Status = global::UnattendLocal.Localization.UiText.Source("text.5c1b434854ec");
  LocalizedMessageBox.Show(this, review.Message, global::UnattendLocal.Localization.UiText.Source("applocker.review.title"),
   image: review.HasWarnings ? MessageBoxImage.Warning : MessageBoxImage.Information);
 });
 private void AppLockerExampleClick(object s,RoutedEventArgs e)=>Run(()=>{if(!string.IsNullOrWhiteSpace(vm.Plan.AppLockerPolicyXml)&&LocalizedMessageBox.Show(this,global::UnattendLocal.Localization.UiText.Source("text.589d0d4463c8"),global::UnattendLocal.Localization.UiText.Source("text.f5ea8a3828c8"),MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;vm.Plan.AppLockerPolicyXml=AppControlSettings.Example;vm.Status=global::UnattendLocal.Localization.UiText.Source("text.f5864e089baf");});
 private void SaveClick(object s,RoutedEventArgs e)=>Run(()=>{
  var dialog=new SaveFileDialog{Title=UiText.Get("plan.saveJson"),Filter=UiText.Get("text.7fba054e9c5b"),
   FileName=UiText.Source("text.8552e8eed1a1")};
  if(dialog.ConfirmSave(this) is not bool overwrite)return;
  var answer=LocalizedMessageBox.Show(this,UiText.Source("text.8bacde0493a7"),UiText.Source("text.47c61ce5cda2"),
   MessageBoxButton.YesNoCancel,MessageBoxImage.Question,MessageBoxResult.No);
  if(answer==MessageBoxResult.Cancel)return;
  AtomicFile.WriteAllText(dialog.FileName,PlanStore.SerializeForFile(vm.Plan,answer==MessageBoxResult.Yes),new UTF8Encoding(false),overwrite);
  vm.Status=UiText.Source("text.9a986abbc474");
 });
 // An unfinished numeric draft only blocks generation when its protocol is selected.
 private bool HasBlockingInputError(FrameworkElement field) =>
  field.IsEnabled && (field != StaticIPv6PrefixEditor || vm.IsStaticIPv6)
  && System.Windows.Controls.Validation.GetHasError(field);
 private FrameworkElement? Invalid(DependencyObject root){
  if(root is UIElement element&&!element.IsEnabled)return null;
  if(root is FrameworkElement field&&HasBlockingInputError(field))return field;
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){var invalid=Invalid(VisualTreeHelper.GetChild(root,i));if(invalid is not null)return invalid;}
  return null;
 }
 private FrameworkElement? FindInvalidConfigurationInput(){
  // Named controls retain binding errors even when their tab is not in the visual tree.
  return SettingsSearchCatalog.All.Select(setting=>FindName(setting.Target)).OfType<FrameworkElement>().Append(InitialVolumeEditor)
   .FirstOrDefault(HasBlockingInputError)??Invalid(this);
 }
 private byte[] Generate(){
  if(FindInvalidConfigurationInput() is {} invalid)throw new ConfigurationValidationException(invalid.Name,global::UnattendLocal.Localization.UiText.Source("text.4f7678afdc63"));return vm.Service.Generate(vm.Plan);}
 private void PreviewClick(object s,RoutedEventArgs e)=>Run(()=>{var review=vm.ShowXmlPreview(Generate());vm.Status=global::UnattendLocal.Localization.UiText.Concat(new object?[] { global::UnattendLocal.Localization.UiText.Source("text.66c560c48e92"), review.Target },new bool[]{false,false});ExportPage.IsSelected=true;});
 private void ApplyRecommendationClick(object s,RoutedEventArgs e)=>Run(()=>{
  if(LocalizedMessageBox.Show(this,global::UnattendLocal.Localization.UiText.Source("text.e99546b2272a"),global::UnattendLocal.Localization.UiText.Source("text.a9087ee41397"),MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
  Recommendations.Apply(vm.Plan,vm.PendingRecommendation);vm.Preview=global::UnattendLocal.Localization.UiText.Source("text.142f2839b283");vm.Status=global::UnattendLocal.Localization.UiText.Source("text.9c12b69de53e");
 });
 private void RestoreRecommendationClick(object s,RoutedEventArgs e)=>Run(()=>{if(s is Button b&&b.Tag is string name){Recommendations.Restore(vm.Plan,name);vm.Preview=global::UnattendLocal.Localization.UiText.Source("text.79acf4fd8d44");vm.Status=global::UnattendLocal.Localization.UiText.Source("text.a9ab54c48804");}});
 private void InstallationOptionsClick(object s,RoutedEventArgs e){OobePage.IsSelected=true;Dispatcher.BeginInvoke(new Action(()=>InstallationOptions.BringIntoView()),System.Windows.Threading.DispatcherPriority.Loaded);}
 private void SelectDesktopItemsClick(object s,RoutedEventArgs e)=>Run(()=>{if(s is Button {Tag:string tag}){var icons=tag.StartsWith("icons:");DesktopSettings.SelectAll(vm.Plan,icons,tag.EndsWith(":all"));}});
 private void SelectVisualEffectsClick(object s,RoutedEventArgs e)=>Run(()=>{if(vm.IsCustomVisualEffects&&s is Button {Tag:string tag}&&tag is "all" or "none")VisualEffectsSettings.SelectAll(vm.Plan,tag=="all");});
 private string LayoutContent(string kind)=>kind switch {"taskbar"=>vm.Plan.TaskbarIconsXml,"tiles"=>vm.Plan.StartTilesXml,"pins"=>vm.Plan.StartPinsJson,_=>throw new ArgumentException(global::UnattendLocal.Localization.UiText.Source("text.041423d2ccdd"))};
 private void SetLayoutContent(string kind,string content){switch(kind){case "taskbar":vm.Plan.TaskbarIconsXml=content;break;case "tiles":vm.Plan.StartTilesXml=content;break;case "pins":vm.Plan.StartPinsJson=content;break;default:throw new ArgumentException(global::UnattendLocal.Localization.UiText.Source("text.041423d2ccdd"));}}
 private void ImportLayoutClick(object s,RoutedEventArgs e)=>Run(()=>{
  if(s is not Button {Tag:string kind})return;
  var d=new OpenFileDialog{Title=UiText.Get("text.f535358de46d"),Filter=global::UnattendLocal.Localization.UiText.Translate(kind=="pins"?global::UnattendLocal.Localization.UiText.Source("text.0488d9c42a3d"):global::UnattendLocal.Localization.UiText.Source("text.a65466e1a097"))};
  if(d.ShowLocalized(this)!=true)return;
  var content=TextFileImport.Read(d.FileName,ShellSettings.MaxDocumentLength*4L,global::UnattendLocal.Localization.UiText.Source("text.3500d767caae"));ShellSettings.ValidateDocument(kind,content);
  if(!string.IsNullOrWhiteSpace(LayoutContent(kind))&&LocalizedMessageBox.Show(this,global::UnattendLocal.Localization.UiText.Source("text.abd2dd56b959"),global::UnattendLocal.Localization.UiText.Source("text.f535358de46d"),MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
  SetLayoutContent(kind,content);vm.Status=global::UnattendLocal.Localization.UiText.Source("text.0f393bde48a4");
 });
 private void LayoutExampleClick(object s,RoutedEventArgs e)=>Run(()=>{
  if(s is not Button {Tag:string kind})return;
  if(!string.IsNullOrWhiteSpace(LayoutContent(kind))&&LocalizedMessageBox.Show(this,global::UnattendLocal.Localization.UiText.Source("text.7e265d8b7e73"),global::UnattendLocal.Localization.UiText.Source("text.8393b1190e6f"),MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
  SetLayoutContent(kind,kind switch {"taskbar"=>ShellSettings.TaskbarExample,"tiles"=>ShellSettings.TilesExample,"pins"=>ShellSettings.PinsExample,_=>throw new ArgumentException(global::UnattendLocal.Localization.UiText.Source("text.041423d2ccdd"))});vm.Status=global::UnattendLocal.Localization.UiText.Source("text.26582afc8a94");
 });
 private void ImportScriptFileClick(object s,RoutedEventArgs e){
  try{
   var d=new OpenFileDialog{Title=UiText.Get("script.import.title"),Filter=UiText.Get("text.2eacfaccc5f3"),Multiselect=true};
   if(d.ShowLocalized(this)!=true){vm.Status=global::UnattendLocal.Localization.UiText.Source("text.0686968bdaaa");return;}
   var drafts = vm.ImportScriptFiles(d.FileNames);
   vm.Status = UiText.Format("script.import.added", UiText.Arg(drafts.Count));
  }
  catch(Exception error){vm.Status=global::UnattendLocal.Localization.UiText.Source("text.cfe65a0b90d3");ErrorDialog.Show(this,error,global::UnattendLocal.Localization.UiText.Source("text.18c5568b93d5"),importing:true);}
 }
 private void ImportDefaultAppAssociationsClick(object sender, RoutedEventArgs e) => Run(() =>
 {
  if (vm.Plan.Scripts.Count >= 60)
   throw new ArgumentException(UiText.Source("script.import.capacity"));
  var dialog = new OpenFileDialog
  {
   Title = UiText.Get("appAssociations.import"),
   Filter = UiText.Get("xml.draftFilter"),
   CheckFileExists = true
  };
  if (dialog.ShowLocalized(this) != true) return;
  vm.SelectedScript = ScriptFiles.Append(vm.Plan, DefaultAppAssociations.ReadDraft(dialog.FileName));
  vm.Status = UiText.Source("appAssociations.added");
 });

 private void SaveScriptFileClick(object s,RoutedEventArgs e){
  if(vm.SelectedScript is not {} row){vm.Status=global::UnattendLocal.Localization.UiText.Source("text.83cabd7a568f");return;}
  try{
   string ext=ScriptFiles.Extension(row.Type);
   var d=new SaveFileDialog{Title=global::UnattendLocal.Localization.UiText.Translate(global::UnattendLocal.Localization.UiText.Source("text.8d0e77ce53ba")),Filter=global::UnattendLocal.Localization.UiText.Translate(global::UnattendLocal.Localization.UiText.Format("message.c12ca29aaaf7", new string[] { global::UnattendLocal.Localization.UiText.Arg((ext), 0, null), global::UnattendLocal.Localization.UiText.Arg((ext), 0, null) })),DefaultExt=ext,AddExtension=true,OverwritePrompt=true,FileName="script"+ext};
   if(d.ConfirmSave(this) is not bool overwrite){vm.Status=global::UnattendLocal.Localization.UiText.Source("text.7349f02b9d4e");return;}
   ScriptFiles.Write(row,d.FileName,overwrite);
   vm.Status=global::UnattendLocal.Localization.UiText.Concat(new object?[] { global::UnattendLocal.Localization.UiText.Source("text.245524589836"), ScriptFiles.EncodingHint(row.Type) },new bool[]{false,false});
  }catch(Exception error){vm.Status=global::UnattendLocal.Localization.UiText.Source("text.79a660a9296f");ErrorDialog.Show(this,error,global::UnattendLocal.Localization.UiText.Source("text.3fb76b0a450a"));}
 }
 private void DuplicateScriptClick(object s,RoutedEventArgs e)=>Run(()=>{if(vm.DuplicateSelectedScript()!=null)vm.Status=global::UnattendLocal.Localization.UiText.Source("text.49d7d75f75cb");});
 private void SelectFilteredAppsClick(object s,RoutedEventArgs e)=>Run(()=>{if(s is not Button {Tag:string mode})return;var count=vm.FilteredAppRemovalChoices.Count;if(count==0){vm.Status=global::UnattendLocal.Localization.UiText.Source("text.af62195e1dff");return;}bool selected=mode=="select";if(selected&&LocalizedMessageBox.Show(this,global::UnattendLocal.Localization.UiText.Format("message.6713a8dff22c", new string[] { global::UnattendLocal.Localization.UiText.Arg((count), 0, null) }),global::UnattendLocal.Localization.UiText.Source("text.a5db3d650007"),MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;vm.SelectFilteredApps(selected);vm.Status=global::UnattendLocal.Localization.UiText.Format("message.fdb4c317e78a", new string[] { global::UnattendLocal.Localization.UiText.Arg(((selected?global::UnattendLocal.Localization.UiText.Source("text.c6cdcd00b6a5"):global::UnattendLocal.Localization.UiText.Source("text.2cd0f3be8738"))), 0, null), global::UnattendLocal.Localization.UiText.Arg((count), 0, null) });});
 private void TemplatePreviewChanged(object sender, TextChangedEventArgs e)
 {
  if(sender is TextBox preview)preview.ScrollToHome();
 }
 private void RevealAddedScript()
 {
  if(vm.SelectedScript is not {} row)return;
  ScriptList.ScrollIntoView(row);
  Dispatcher.InvokeAsync(() =>
  {
   if(!ReferenceEquals(vm.SelectedScript,row)||!ScriptExampleEditor.IsVisible)return;
   ScriptExampleEditor.ScrollToHome();
   ScriptExampleEditor.BringIntoView();
  }, System.Windows.Threading.DispatcherPriority.Loaded);
 }
 private void AddScriptTemplateClick(object s,RoutedEventArgs e)=>Run(()=>{
  vm.AddSelectedScriptTemplate();
  RevealAddedScript();
 });
 private void AddScriptClick(object s,RoutedEventArgs e)=>Run(()=>{
  vm.AddBlankScript();
  RevealAddedScript();
 });
 private void RemoveScriptClick(object s,RoutedEventArgs e){if(vm.SelectedScript is {} row)vm.Plan.Scripts.Remove(row);}
 private void MoveScriptClick(object s,RoutedEventArgs e){if(vm.SelectedScript is {} row&&s is Button {Tag:string direction}){var index=vm.Plan.Scripts.IndexOf(row);var target=index+(direction=="up"?-1:1);if(target>=0&&target<vm.Plan.Scripts.Count)vm.Plan.Scripts.Move(index,target);vm.SelectedScript=row;}}
 private void CustomScriptExampleClick(object s,RoutedEventArgs e)=>Run(()=>{if(vm.Plan.Scripts.Count>=60)throw new ArgumentException(global::UnattendLocal.Localization.UiText.Source("text.bca97a516f08"));var network=s is Button {Tag:"network"};var row=new ScriptEntry{Enabled=false,Phase=network?"FirstLogon":"System",Type=network?"Ps1":"Cmd",Content=network?CustomScripts.NetworkExample:CustomScripts.DirectoryExample};vm.Plan.Scripts.Add(row);vm.SelectedScript=row;vm.Status=global::UnattendLocal.Localization.UiText.Source("text.011496a027e6");});
 private void EmbedBackgroundImageClick(object sender, RoutedEventArgs e) => Run(() =>
 {
  bool wallpaper = sender is Button { Tag: "wallpaper" };
  var dialog = new OpenFileDialog { Title = UiText.Get("image.embed.button"), Filter = UiText.Get("image.embed.filter") };
  if (dialog.ShowLocalized(this) != true) return;
  string script = ImageBackgroundSettings.ReadEmbeddedImage(dialog.FileName);
  string current = wallpaper ? vm.Plan.WallpaperImageScript : vm.Plan.LockScreenImageScript;
  if (!string.IsNullOrWhiteSpace(current) &&
      LocalizedMessageBox.Show(this, UiText.Source("image.embed.replace"), UiText.Source("image.embed.button"),
          MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;

  if (wallpaper)
  {
   vm.Plan.WallpaperImageScript = script;
   vm.Plan.WallpaperMode = WallpaperSettings.Script;
  }
  else
  {
   vm.Plan.LockScreenImageScript = script;
   vm.Plan.LockScreenMode = ImageBackgroundSettings.LockScript;
  }
  vm.Status = UiText.Source("image.embed.success");
 });
 private void ImageScriptExampleClick(object s,RoutedEventArgs e)=>Run(()=>{
  if(s is not Button {Tag:string kind}||kind is not ("wallpaper" or "lockscreen"))return;
  string current=kind=="wallpaper"?vm.Plan.WallpaperImageScript:vm.Plan.LockScreenImageScript;
  if(!string.IsNullOrWhiteSpace(current)&&LocalizedMessageBox.Show(this,global::UnattendLocal.Localization.UiText.Source("text.2878115cdb8d"),global::UnattendLocal.Localization.UiText.Source("text.a146f0457cab"),MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
  if(kind=="wallpaper")vm.Plan.WallpaperImageScript=ImageBackgroundSettings.DesktopExample;
  else vm.Plan.LockScreenImageScript=ImageBackgroundSettings.LockExample;
  vm.Status=global::UnattendLocal.Localization.UiText.Source("text.3fc478dffcf4");
 });
 private void DiskScriptExampleClick(object s,RoutedEventArgs e)=>Run(()=>{
  if(!string.IsNullOrWhiteSpace(vm.Plan.DiskPartScript)&&LocalizedMessageBox.Show(this,global::UnattendLocal.Localization.UiText.Source("text.09aa7388671d"),global::UnattendLocal.Localization.UiText.Source("text.79226b2f898e"),MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
  vm.Plan.DiskPartScript=DiskScriptSettings.Example;vm.Plan.ClearDiskConsent();vm.Status=global::UnattendLocal.Localization.UiText.Source("text.49f5ba2b6d7a");
 });
 private void ValidateLayoutClick(object s,RoutedEventArgs e)=>Run(()=>{if(s is Button {Tag:string kind}){ShellSettings.ValidateEditor(kind,LayoutContent(kind));vm.Status=global::UnattendLocal.Localization.UiText.Source("text.6fabc8fd41e7");}});
 private void StartFoldersIllustrationClick(object s,RoutedEventArgs e)=>Run(()=>new StartFoldersIllustrationWindow{Owner=this}.ShowDialog());
 private void ColorPickerClick(object s,RoutedEventArgs e)=>Run(()=>{
  bool accent=s is Button {Tag:"accent"};
  var dialog=new ColorPickerWindow(accent?global::UnattendLocal.Localization.UiText.Source("text.6dc739b4e978"):global::UnattendLocal.Localization.UiText.Source("text.8efdfa24f05f"),accent?vm.Plan.AccentColorHex:vm.Plan.WallpaperColorHex){Owner=this};
  if(dialog.ShowDialog()!=true)return;
  if(dialog.RestoreWindowsDefault){if(accent)vm.Plan.ColorSettingsMode=ColorSettings.Default;else vm.Plan.WallpaperMode=WallpaperSettings.Default;}
  else if(accent)vm.Plan.AccentColorHex=dialog.SelectedHex;else vm.Plan.WallpaperColorHex=dialog.SelectedHex;
 });
 private void ExportClick(object s,RoutedEventArgs e)=>ExportAnswerFile(false);
 private void ExportIsoClick(object s,RoutedEventArgs e)=>ExportAnswerFile(true);
 private void UndoImportedRegistryEditClick(object sender, RoutedEventArgs e)
 {
  if (sender is Button { Tag: string property }) Run(() => XmlPlanImport.TryUndoRegistryEdit(vm.Plan, property));
 }
 private void ComparePlanClick(object sender, RoutedEventArgs e) => Run(() =>
 {
  var dialog = new OpenFileDialog
  {
   Title = UiText.Get("plan.compare.title"),
   Filter = UiText.Get("plan.open.filter")
  };
  if (dialog.ShowLocalized(this) != true) return;

  var kind = PlanFileImport.Kind(dialog.FileName);
  var reference = PlanFileImport.Read(dialog.FileName);
  if (kind == PlanFileKind.AnswerXml)
  {
   var sections = PlanComparison.FindChangedAnswerSections(Encoding.UTF8.GetString(Generate()), reference);
   var xmlLines = new List<string>
   {
    UiText.Source(sections.Count == 0 ? "plan.compare.equalXml" : "plan.compare.changedXml"),
    UiText.Source("plan.compare.scopeXml")
   };
   foreach (var section in sections) xmlLines.Add(UiText.Concat(["• ", section], [true, false]));
   LocalizedMessageBox.Show(this, UiText.Join("\n", xmlLines), UiText.Source("plan.compare.title"));
   return;
  }

  var fields = vm.CompareSavedPlan(reference);
  var lines = new List<string>
  {
   fields.Count == 0 ? UiText.Source("plan.compare.equal") : UiText.Format("plan.compare.count", UiText.Arg(fields.Count)),
   UiText.Source("plan.compare.scope")
  };
  foreach (string field in fields)
  {
   var location = ConfigurationErrorLocation.FromField(field);
   var label = location?.Path ?? Recommendations.FindSettingLabel(field) ?? field;
   lines.Add(UiText.Concat(["• ", label], [true, false]));
  }
  LocalizedMessageBox.Show(this, UiText.Join("\n", lines), UiText.Source("plan.compare.title"));
 });

 private void ExportAnswerFile(bool iso) => Run(() =>
 {
  var bytes = Generate();
  var review = InstallationReview.ForExport(bytes, vm.Plan);
  bool diskRisk = InstallationSettings.Destructive(vm.Plan) || vm.HasImportedXmlRisk;
  bool policyRisk = review.AppLocker?.HasWarnings == true;
  var sections = new List<string>();
  if (diskRisk)
  {
   sections.Add(UiText.Concat([review.Target, "\n", InstallationSettings.DiskSummary(vm.Plan),
    vm.HasImportedXmlRisk ? UiText.Source("text.c4357e3b2c27") : ""], [false, false, false, false]));
   sections.Add(DiskSafety.Risk);
   sections.Add(DiskSafety.Preparation);
   sections.Add(DiskSafety.Responsibility);
  }
  else sections.Add(review.Target);
  if (review.AppLocker is {} policy) sections.Add(policy.Message);
  if (review.Preferences.Length != 0) sections.Add(review.Preferences);
  sections.Add(review.CopyScope);
  sections.Add(review.Phases);
  if (review.OfflinePackages.Length > 0) sections.Add(review.OfflinePackages);
  sections.Add(UiText.Source(diskRisk ? "text.52007b38f82f" :
   policyRisk ? "applocker.export.confirm" : "review.phases.confirm"));
  var caption = UiText.Source(diskRisk ? "text.74dff760c77e" : "review.phases.title");
  var image = diskRisk || policyRisk ? MessageBoxImage.Warning : MessageBoxImage.Question;
  if (LocalizedMessageBox.Show(this, UiText.Join("\n\n", sections), caption,
    MessageBoxButton.YesNo, image, MessageBoxResult.No,
    exportRedactedXml: owner => ExportRedactedAnswerFile(owner, bytes)) != MessageBoxResult.Yes) return;

  bool manual = vm.Plan.ExportNonAutomaticFilename;
  var dialog = new SaveFileDialog
  {
   Title = UiText.Translate(UiText.Source(iso ? "text.c6c90fe1aedd" : "text.fd7a9b584e6d")),
   Filter = UiText.Translate(UiText.Source(iso ? "text.893861008ab4" : "text.d5d85641e8a3")),
   DefaultExt = iso ? ".iso" : ".xml",
   AddExtension = true,
   OverwritePrompt = true,
   FileName = iso ? AnswerFileExport.IsoName(manual) : AnswerFileExport.FileName(manual)
  };
  if (dialog.ConfirmSave(this) is not bool overwrite) return;
  if (iso) AnswerFileExport.WriteIso(dialog.FileName, bytes, manual, overwrite);
  else AnswerFileExport.WriteXml(dialog.FileName, bytes, overwrite);
  vm.Status = UiText.Concat([UiText.Source(iso ? "text.c1b71c21eff7" : "text.bc67c530f6df"), review.Target], [false, false]);
 });

 private void ExportImportedDraftClick(object sender, RoutedEventArgs e) => Run(() =>
 {
  bool unapplied = FindInvalidConfigurationInput() != null;
  var draft = vm.Service.GenerateImportedDraft(vm.Plan, unapplied);
  var dialog = new SaveFileDialog
  {
   Title = UiText.Get(draft.OriginalOnly ? "import.draft.exportOriginal" : "import.draft.export"),
   Filter = UiText.Get("text.d5d85641e8a3"),
   DefaultExt = ".xml",
   AddExtension = true,
   FileName = draft.OriginalOnly ? "unattend-original-draft.xml" : "unattend-draft.xml"
  };
  if (dialog.ConfirmSave(this) is not bool overwrite) return;
  AnswerFileExport.WriteXml(dialog.FileName,draft.Bytes,overwrite);
  vm.Status = draft.OriginalOnly ? UiText.Source("import.draft.original")
   : draft.RetainedSettings.Length > 0 || unapplied ? UiText.Source("import.draft.savedReview")
   : UiText.Source("import.draft.saved");
 });

 private bool ExportRedactedAnswerFile(Window owner, byte[] bytes)
 {
  var dialog = new SaveFileDialog
  {
   Title = UiText.Source("review.diagnostic.export"),
   Filter = UiText.Source("text.d5d85641e8a3"),
   DefaultExt = ".xml",
   AddExtension = true,
   FileName = RedactedAnswerFile.FileName
  };
  if (dialog.ConfirmSave(owner) is not bool overwrite) return false;
  AnswerFileExport.WriteXml(dialog.FileName, RedactedAnswerFile.Create(bytes, vm.Service), overwrite);
  return true;
 }
}
