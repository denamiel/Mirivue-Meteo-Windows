using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace MeteoWindows;
internal static class Program
{
    [STAThread] public static int Main(string[] args)
    {
        bool smoke=args.Length>0&&args[0]=="--smoke";
        using var mutex=new Mutex(true,smoke?"Local\\MeteoWindows.Smoke":"Local\\MeteoWindows",out bool unique);
        if(!unique){if(!smoke)MessageBox.Show(L.T("Mirivue Météo est déjà ouverte. Retrouve-la dans la zone de notification.","Mirivue Météo is already running. Find it in the notification area."),"Mirivue Météo");return 0;}
        L.Apply(smoke?"fr":"auto");
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        var folder=smoke?Path.Combine(Path.GetTempPath(),"MeteoWindows-smoke-"+Guid.NewGuid().ToString("N")):PackageSupport.Folder();
        using var controller=new Controller(app,folder,smoke);
        app.Startup+=async (_,_)=>{
            try {
                controller.Start();
                if(smoke) {
                    var path=args.Length>1?args[1]:Path.Combine(folder,"smoke.png");
                    await controller.Smoke(path);
                    if(PackageSupport.HasIdentity)File.AppendAllText(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!,"meteo-glass-test.txt"),"; MSIX identity: "+Windows.ApplicationModel.Package.Current.Id.Name);
                    app.Shutdown(0);
                }
            } catch(Exception e) {
                if(smoke) {if(args.Length>2)File.WriteAllText(args[2],e.ToString());app.Shutdown(1);}
                else {MessageBox.Show(e.Message,"Mirivue Météo",MessageBoxButton.OK,MessageBoxImage.Error);app.Shutdown(1);}
            }
        };
        return app.Run();
    }
}
internal sealed class Controller:IDisposable
{
    readonly Application app;readonly string folder;readonly bool demo; readonly WeatherClient client;
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMinutes(1)};
    readonly CancellationTokenSource lifetime=new();Forms.NotifyIcon? tray; Card? card; bool quitting,busy;
    WeatherResult? result; bool hourly; DateTimeOffset nextRefresh=DateTimeOffset.MinValue;
    public Preferences P {get;private set;}
    public Controller(Application app,string folder,bool demo) {
        this.app=app;this.folder=folder;this.demo=demo;P=demo?new Preferences{Language="fr"}:Preferences.Load(folder);L.Apply(P.Language);client=new WeatherClient(folder);
        timer.Tick+=async (_,_)=>{if(card?.IsSettingsOpen==true)return;card?.Render(result,busy,hourly);if(DateTimeOffset.UtcNow>=nextRefresh)await Refresh();};
    }
    public void Start() {
        CreateCard();
        if(demo)return;
        var icon=System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        tray=new Forms.NotifyIcon{Text="Mirivue Météo",Icon=icon??System.Drawing.SystemIcons.Application,Visible=true};
        BuildTrayMenu();tray.DoubleClick+=(_,_)=>app.Dispatcher.Invoke(Show);
        timer.Start();if(P.Configured)_=Refresh();else app.Dispatcher.BeginInvoke(new Action(Configure));
    }
    void BuildTrayMenu(){
        if(tray==null)return;var previous=tray.ContextMenuStrip;var menu=new Forms.ContextMenuStrip();
        menu.Items.Add(L.T("Afficher","Show"),null,(_,_)=>app.Dispatcher.Invoke(Show));
        menu.Items.Add(L.T("Configurer…","Settings…"),null,(_,_)=>app.Dispatcher.Invoke(Configure));
        menu.Items.Add(L.T("Aide…","Help…"),null,(_,_)=>app.Dispatcher.Invoke(Help));
        menu.Items.Add(L.T("À propos…","About…"),null,(_,_)=>app.Dispatcher.Invoke(About));
        menu.Items.Add(L.T("Quitter","Exit"),null,(_,_)=>app.Dispatcher.Invoke(Quit));
        tray.ContextMenuStrip=menu;previous?.Dispose();
    }
    void RememberLocation() {
        if(card==null)return;P.Left=card.Left;P.Top=card.Top;
    }
    void CreateCard() {
        var old=card;var left=P.Left;var top=P.Top;
        var next=new Card(P,Show,Configure,Help,About,Quit,()=>_=Refresh(),value=>{hourly=value;card?.Render(result,busy,hourly);},demo);
        card=next;app.MainWindow=next;
        next.Render(result,busy,hourly);
        next.Closing+=(_,e)=>{if(!quitting&&ReferenceEquals(card,next)){e.Cancel=true;RememberLocation();next.Hide();TrySave();}};
        next.LocationChanged+=(_,_)=>{if(ReferenceEquals(card,next)&&next.IsVisible)RememberLocation();};
        next.Show();next.Place(left,top);next.SendToDesktop();
        if(old!=null)old.Close();
    }
    void Show() {if(card==null)return;card.Show();card.WindowState=WindowState.Normal;card.Activate();}
    void TrySave(){if(!demo)try{P.Save(folder);}catch(IOException){}catch(UnauthorizedAccessException){}}
    void Configure() {
        if(card==null||busy||card.IsSettingsOpen)return;
        Show();RememberLocation();var w=new SettingsWindow(P){Owner=card};card.IsSettingsOpen=true;bool? accepted;try{accepted=w.ShowDialog();}finally{card.IsSettingsOpen=false;}if(accepted!=true){card.SendToDesktop();return;}
        bool locationChanged=!P.Configured||P.Key!=w.Result!.Key||P.TimeZoneId!=w.Result.TimeZoneId;bool languageChanged=P.Language!=w.Result.Language;P=w.Result!;L.Apply(P.Language);if(languageChanged)BuildTrayMenu();
        if(locationChanged||languageChanged)result=null;TrySave();CreateCard();if(locationChanged||languageChanged)_=Refresh();
    }
    void Help() {
        if(card==null||card.IsSettingsOpen)return;
        Show();card.IsSettingsOpen=true;
        try{new HelpWindow(PackageSupport.HasIdentity){Owner=card}.ShowDialog();}
        finally{card.IsSettingsOpen=false;card.SendToDesktop();}
    }
    void About() {
        if(card==null||card.IsSettingsOpen)return;
        Show();card.IsSettingsOpen=true;
        try{new AboutWindow(){Owner=card}.ShowDialog();}
        finally{card.IsSettingsOpen=false;card.SendToDesktop();}
    }
    async Task Refresh() {
        if(busy||quitting||!P.Configured)return;
        if(demo){var now=DateTimeOffset.Now;result=new(WeatherData.Parse(WeatherData.Fixture(now),now,P.Zone),now,"");card?.Render(result,false,hourly);return;}
        busy=true;card?.Render(result,true,hourly);
        nextRefresh=DateTimeOffset.UtcNow.AddMinutes(5);
        try{result=await client.Refresh(P,lifetime.Token);}
        catch(OperationCanceledException){}catch(Exception){result=new(result?.Forecast,result?.Updated??DateTimeOffset.MinValue,L.T("Météo indisponible","Weather unavailable"));}
        finally{busy=false;if(!quitting)card?.Render(result,false,hourly);}
    }
    public async Task Smoke(string path) {
        await Refresh();if(result?.Forecast?.Daily.Count!=6||result.Forecast.Hourly.Count!=6)throw new InvalidOperationException("Modèle incomplet");
        card!.UpdateLayout();await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        string glassReport=FrostedWallpaper.Validate();
        DesktopWindowStyle.Validate(card);
        glassReport += "; outil Alt+Tab et ordre arrière-plan OK"; File.WriteAllText(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, "meteo-glass-test.txt"), glassReport+" ; API papier peint runner : "+(new WallpaperReader().Read()!=null?"image disponible":"aucune image disponible")); card.RefreshWallpaper();
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        await Task.Delay(250);card.UpdateLayout();
        if (!card.GlassReady) throw new InvalidOperationException("Vrai fond flouté non chargé");
        if(card.LayoutRows<10||card.ActualWidth<400||card.ActualHeight<300)throw new InvalidOperationException("Taille du panneau incorrecte");
        string expectedSun=WeatherData.DaylightWithTimes(TimeZoneInfo.ConvertTime(DateTimeOffset.Now,P.Zone).DateTime,P.Latitude,P.Longitude,P.Zone);
        if(card.SolarLabel!=expectedSun||!expectedSun.Contains("(de ")||!card.SolarFits)throw new InvalidOperationException("Horaires solaires absents ou rognés");
        double originalWidth=card.Width;card.Width=400;await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);card.UpdateLayout();
        if(Math.Abs(card.ActualWidth-400)>1||card.SolarLabel!=expectedSun||!card.SolarFits)throw new InvalidOperationException("Horaires solaires rognés en largeur minimale");
        card.Width=originalWidth;await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);card.UpdateLayout();card.RefreshWallpaper();
        File.AppendAllText(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, "meteo-glass-test.txt"),"; horaires solaires OK (400 et "+originalWidth+" DIP) : "+expectedSun);
        var png=new PngBitmapEncoder();var bitmap=new RenderTargetBitmap((int)Math.Ceiling(card.ActualWidth),(int)Math.Ceiling(card.ActualHeight),96,96,PixelFormats.Pbgra32);
        bitmap.Render(card);
        // Verify the visible card, not only the standalone sampler. In the
        // synthetic blue wallpaper the bottom margin must be blue-tinted, not
        // the gray fallback. Measure several empty border-adjacent points.
        var pixels=new byte[bitmap.PixelWidth*bitmap.PixelHeight*4];bitmap.CopyPixels(pixels,bitmap.PixelWidth*4,0);
        int blue=0;for(int y=bitmap.PixelHeight-12;y<bitmap.PixelHeight-5;y++)for(int x=20;x<bitmap.PixelWidth-20;x++){int i=(y*bitmap.PixelWidth+x)*4;if(pixels[i]>pixels[i+2]+15)blue++;}
        if(blue<100)throw new InvalidOperationException("Le fond flouté n’apparaît pas dans la fenêtre WPF : "+blue);
        File.AppendAllText(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, "meteo-glass-test.txt"),"; fenêtre visible, pixels bleus="+blue);
        png.Frames.Add(BitmapFrame.Create(bitmap));Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);using(var stream=File.Create(path))png.Save(stream);
        hourly=true; card.Render(result,false,hourly);card.UpdateLayout();if(card.ForecastCount!=6)throw new InvalidOperationException("Vue horaire");
        int originalRows=card.LayoutRows; P.ShowDetails=false;P.ShowDaylight=false;P.ShowDecimals=true;card.Render(result,false,false);if(card.SolarLabel!=null||card.LayoutRows>originalRows-4)throw new InvalidOperationException("Configuration non appliquée");
        var catalog=PlaceWindow.Catalog.Value;if(catalog.Count<100000||!catalog.Search("Albertville").Any(x=>x.InseeCode=="73011"&&x.Label=="Albertville (73) – Savoie, France"&&x.Zone=="Europe/Paris"&&x.Altitude==null)||catalog.Search("Albertville").Count(x=>x.Country=="FR"&&!x.IsLocality)!=1||!catalog.Search("Albertville").Any(x=>x.Country=="US")||!catalog.Search("Rochefourchat").Any(x=>x.InseeCode=="26274")||!catalog.Search("sainte clotilde").Any(x=>x.Country=="RE"&&x.IsLocality&&x.ParentCommune=="Saint-Denis")||!catalog.Search("Saint-Denis").Any(x=>x.InseeCode=="97411"&&x.Zone=="Indian/Reunion"))throw new InvalidOperationException("Index des communes et villes absent ou incomplet");
        // Real WPF modal dialog: exercise explicit search, selection, and switching to the local catalogue.
        using(var geocoding=new GeocodingClient(new SmokeGeocodingHandler())){
            var picker=new PlaceWindow(geocoding){Owner=card};Exception? failure=null;
            picker.Loaded+=async (_,_)=>{
                try{
                    picker.QueryBox.Text="Conflans";picker.SearchButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    var deadline=DateTime.UtcNow.AddSeconds(10);
                    while(!picker.SearchButton.IsEnabled&&DateTime.UtcNow<deadline)await Task.Delay(50);
                    if(picker.Results.Items.Count!=1||picker.Results.Items[0] is not Place online||online.Altitude!=337||!online.Label.Contains("Albertville"))throw new InvalidOperationException("Online WPF search");
                    picker.Mode.SelectedIndex=1;picker.QueryBox.Text="Sainte-Clotilde";
                    picker.SearchButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    deadline=DateTime.UtcNow.AddSeconds(10);
                    while(!picker.SearchButton.IsEnabled&&DateTime.UtcNow<deadline)await Task.Delay(50);
                    var offline=picker.Results.Items.OfType<Place>().FirstOrDefault(x=>x.Country=="RE"&&x.IsLocality);
                    if(offline is null)throw new InvalidOperationException("Offline WPF search");
                    picker.Results.SelectedItem=offline;
                    if(!picker.SelectButton.IsEnabled)throw new InvalidOperationException("Selection disabled");
                    picker.SelectButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }catch(Exception e){failure=e;picker.Close();}
            };
            bool? accepted=picker.ShowDialog();
            if(failure is not null)throw failure;
            if(accepted!=true||picker.Selected?.Country!="RE")throw new InvalidOperationException("Location selection missing");
        }
        File.AppendAllText(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, "meteo-glass-test.txt"),"; METEO_GEOCODING_WPF_OK");
        var settings=new SettingsWindow(P); if(!settings.BlurLabel.Text.Contains("65 %")) throw new InvalidOperationException("Pourcentage initial absent"); settings.BlurSlider.Value=35; if(!settings.BlurLabel.Text.Contains("35 %")) throw new InvalidOperationException("Pourcentage non actualisé"); settings.BlurSlider.Value=100; if(!settings.BlurLabel.Text.Contains("100 %")) throw new InvalidOperationException("Pourcentage maximum absent"); settings.Close();
        if(!card.ContextMenu.Items.OfType<MenuItem>().Any(item=>Equals(item.Header,L.T("Aide…","Help…")))||!Equals(settings.HelpButton.Content,L.T("Aide…","Help…")))throw new InvalidOperationException("Entrée Aide absente");
        if(!card.ContextMenu.Items.OfType<MenuItem>().Any(item=>Equals(item.Header,"À propos…")))throw new InvalidOperationException("Entrée À propos absente");
        var about=new AboutWindow(){Owner=card};bool aboutShown=false;
        about.Loaded+=(_,_)=>{aboutShown=about.Title.StartsWith("À propos")&&about.PortalLink.NavigateUri.AbsoluteUri=="https://github.com/denamiel/Mirivue-Meteo";about.Dispatcher.BeginInvoke(new Action(about.Close));};
        about.ShowDialog();if(!aboutShown)throw new InvalidOperationException("Lien du portail À propos absent");
        File.AppendAllText(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, "meteo-glass-test.txt"),"; À propos FR et lien du portail OK");
        var help=new HelpWindow(true){Owner=card};bool helpShown=false;
        help.Loaded+=(_,_)=>{helpShown=help.Body.Text.Contains("Applications → Démarrage")&&help.Body.Text.Contains("Mirivue Météo");help.Dispatcher.BeginInvoke(new Action(help.Close));};
        help.ShowDialog();if(!helpShown)throw new InvalidOperationException("Aide Store non affichée");
        var portableHelp=new HelpWindow(false);if(!portableHelp.Body.Text.Contains("shell:startup"))throw new InvalidOperationException("Aide portable absente");portableHelp.Close();
        File.AppendAllText(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, "meteo-glass-test.txt"),"; aide démarrage Store et portable OK");
        P.ShowDaylight=true;L.Apply("en");await Refresh();card.Render(result,false,false);card.UpdateLayout();
        if(card.SolarLabel==null||!card.SolarLabel.Contains(" to ")||!card.SolarFits||WeatherData.Condition("cloudy")!="Cloudy")throw new InvalidOperationException("English forecast missing or clipped");
        double englishWidth=card.Width;card.Width=400;card.UpdateLayout();if(!card.SolarFits)throw new InvalidOperationException("English solar text clipped at minimum width");card.Width=englishWidth;card.UpdateLayout();
        var englishAbout=new AboutWindow();if(!englishAbout.Title.StartsWith("About")||englishAbout.PortalLink.NavigateUri.AbsoluteUri!="https://github.com/denamiel/Mirivue-Meteo")throw new InvalidOperationException("English About portal missing");englishAbout.Close();
        var englishHelp=new HelpWindow(true);if(!englishHelp.Body.Text.Contains("Apps → Startup"))throw new InvalidOperationException("English help missing");englishHelp.Close();
        var englishSettings=new SettingsWindow(P);if(!Equals(englishSettings.HelpButton.Content,"Help…"))throw new InvalidOperationException("English settings missing");englishSettings.Close();
        L.Apply("fr");await Refresh();card.Render(result,false,false);
        File.AppendAllText(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, "meteo-glass-test.txt"),"; English forecast and help OK");
        card.ForceFallbackForTest();if(card.GlassReady)throw new InvalidOperationException("Repli fond incorrect");
        P.Background=1;CreateCard();await Dispatcher.Yield(DispatcherPriority.ApplicationIdle); DesktopWindowStyle.AssertToolWindow(card!);
        if(!card!.AllowsTransparency)throw new InvalidOperationException("Fond transparent");
        P.Background=0;CreateCard();DesktopWindowStyle.AssertToolWindow(card!);if(card!.AllowsTransparency)throw new InvalidOperationException("Fond standard");
        quitting=true;card.Close();
    }
    void Quit(){quitting=true;RememberLocation();TrySave();app.Shutdown();}
    public void Dispose(){timer.Stop();lifetime.Cancel();if(tray!=null){tray.Visible=false;tray.Dispose();}client.Dispose();lifetime.Dispose();}
}
internal sealed class Card:Window
{
    readonly Preferences p;readonly Action configure,refresh;readonly Action<bool> toggle;
    readonly Border surface;readonly StackPanel content;readonly bool requestedGlass,demo;
    readonly WallpaperReader wallpaperReader=new();
    readonly DispatcherTimer relocation=new(){Interval=TimeSpan.FromMilliseconds(140)};
    readonly DispatcherTimer wallpaperPoll=new(){Interval=TimeSpan.FromSeconds(15)};
    WallScene? wallpaper;DateTime lastRead=DateTime.MinValue;
    public bool GlassReady {get;private set;}
    public bool IsSettingsOpen {get;set;}
    bool highContrast=>SystemParameters.HighContrast;
    public int LayoutRows {get;private set;} public int ForecastCount {get;private set;}
    TextBlock? solarTitle,solarValue;
    public string? SolarLabel=>solarValue?.Text;
    public bool SolarFits=>solarTitle!=null&&solarValue!=null&&
        solarTitle.ActualWidth>0&&solarValue.ActualWidth>0&&
        solarTitle.DesiredSize.Width<=solarTitle.ActualWidth+solarTitle.Margin.Left+solarTitle.Margin.Right+1&&solarValue.DesiredSize.Height<=solarValue.ActualHeight+1&&
        solarValue.ActualHeight>0;
    static SolidColorBrush Brush(string color)=>(SolidColorBrush)new BrushConverter().ConvertFromString(color)!;
    Brush Fg=>highContrast?SystemColors.WindowTextBrush:Brush("#FFF5F5F5");
    Brush Muted=>highContrast?SystemColors.GrayTextBrush:Brush("#FFCCCCD4");
    Brush Accent=>highContrast?SystemColors.HighlightBrush:Brush("#FF35A4D3");
    public Card(Preferences prefs,Action show,Action configure,Action help,Action about,Action quit,Action refresh,Action<bool> toggle,bool demo=false) {
        this.demo=demo;p=prefs;this.configure=configure;this.refresh=refresh;this.toggle=toggle;requestedGlass=p.Background==2;
        Title="Mirivue Météo";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;ShowInTaskbar=false;ShowActivated=false;
        AllowsTransparency=p.Background!=0 && !highContrast;
        Background=Brushes.Transparent;SizeToContent=SizeToContent.Height;Width=p.Width;MinWidth=400;MaxWidth=850;Topmost=p.Topmost;
        FontFamily=new FontFamily("Segoe UI");FontSize=17;
        surface=new Border{BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Padding=new Thickness(10,12,10,14),SnapsToDevicePixels=true};
        content=new StackPanel{Orientation=Orientation.Vertical};
        surface.Child=content; Content=surface;
        ContextMenu=new ContextMenu();
        AddMenu(L.T("Configurer…","Settings…"),configure);AddMenu(L.T("Actualiser","Refresh"),refresh);AddMenu(L.T("Aide…","Help…"),help);AddMenu(L.T("À propos…","About…"),about);AddMenu(L.T("Quitter","Exit"),quit);
        if(requestedGlass){
            ContextMenu.Items.Add(new Separator());
            var glassStatus=new MenuItem{IsEnabled=false};
            ContextMenu.Items.Add(glassStatus);
            ContextMenu.Opened+=(_,_)=>glassStatus.Header=GlassReady?L.T("Verre dépoli : papier peint chargé","Frosted glass: wallpaper loaded"):L.T("Verre dépoli : fond standard de secours","Frosted glass: standard fallback");
        }
        SourceInitialized+=(_,_)=>{ApplyCorner(); DesktopWindowStyle.Apply(new WindowInteropHelper(this).Handle);};
        Loaded+=(_,_)=>DesktopWindowStyle.Apply(new WindowInteropHelper(this).Handle);
        Deactivated+=(_,_)=>Dispatcher.BeginInvoke(new Action(()=>{if(!IsActive&&!IsSettingsOpen&&ContextMenu?.IsOpen!=true)SendToDesktop();}), DispatcherPriority.Background);
        ContextMenu.Closed+=(_,_)=>{if(!IsActive&&!IsSettingsOpen)SendToDesktop();};
        if(requestedGlass){
            relocation.Tick+=(_,_)=>{relocation.Stop();RefreshWallpaper();};
            wallpaperPoll.Tick+=(_,_)=>{lastRead=DateTime.MinValue;ScheduleWallpaper();};
            LocationChanged+=(_,_)=>ScheduleWallpaper();
            SizeChanged+=(_,_)=>ScheduleWallpaper();
            Loaded+=(_,_)=>ScheduleWallpaper();
            IsVisibleChanged+=(_,_)=>{if(IsVisible){wallpaperPoll.Start();ScheduleWallpaper();}else{relocation.Stop();wallpaperPoll.Stop();}};
            Closed+=(_,_)=>{relocation.Stop();wallpaperPoll.Stop();};
        }
        surface.MouseLeftButtonDown+=(_,e)=>{if(e.ButtonState==MouseButtonState.Pressed){try{DragMove();}catch(InvalidOperationException){}}};
        ApplyColor();
    }
    void AddMenu(string title,Action a){var item=new MenuItem{Header=title};item.Click+=(_,_)=>a();ContextMenu.Items.Add(item);}
    public void Place(double? left,double? top) {
        var screens=Forms.Screen.AllScreens;var dpi=VisualTreeHelper.GetDpi(this);
        bool inArea=left.HasValue&&top.HasValue&&double.IsFinite(left.Value)&&double.IsFinite(top.Value)&&screens.Any(s=>{
            var b=s.WorkingArea;return left.Value*dpi.DpiScaleX>=b.Left-20&&left.Value*dpi.DpiScaleX+Math.Min(120,Width*dpi.DpiScaleX)<b.Right&&top.Value*dpi.DpiScaleY>=b.Top-20&&top.Value*dpi.DpiScaleY+50<b.Bottom;});
        if(inArea){Left=left!.Value;Top=top!.Value;}else{var area=SystemParameters.WorkArea;Left=Math.Max(area.Left+12,area.Right-Width-18);Top=area.Top+18;}
    }
    public void SendToDesktop(){if(!p.Topmost&&IsVisible&&!IsSettingsOpen&&ContextMenu?.IsOpen!=true)DesktopWindowStyle.SendToBack(new WindowInteropHelper(this).Handle);}
    void ApplyCorner(){
        if(AllowsTransparency)return;
        if(OperatingSystem.IsWindowsVersionAtLeast(10,0,22000)){
            int corner=2;DwmSetWindowAttribute(new WindowInteropHelper(this).Handle,33,ref corner,4);
        }
    }
    void ScheduleWallpaper(){if(requestedGlass&&IsVisible){relocation.Stop();relocation.Start();}}
    public void RefreshWallpaper(){
        if(!requestedGlass||!IsVisible||highContrast){ApplyColor();return;}
        try{
            if(surface.ActualWidth<1||surface.ActualHeight<1)return;
            var at=surface.PointToScreen(new Point(0,0));var dpi=VisualTreeHelper.GetDpi(surface);
            var region=new Rect(at.X,at.Y,surface.ActualWidth*dpi.DpiScaleX,surface.ActualHeight*dpi.DpiScaleY);
            if(demo)wallpaper=FrostedWallpaper.Fixture(new Rect(region.X-300,region.Y-300,region.Width+600,region.Height+600),false);
            else if(DateTime.UtcNow-lastRead>TimeSpan.FromSeconds(10)){
                wallpaper=wallpaperReader.Read();lastRead=DateTime.UtcNow;
            }
            var image=FrostedWallpaper.Sample(wallpaper,region,p.Intensity,dpi.DpiScaleX);
            if(image==null){ApplyColor();return;}
            surface.Background=new ImageBrush(image){Stretch=Stretch.Fill};
            surface.BorderBrush=Brush("#55A5A6B1");GlassReady=true;
        }catch(Exception e) when(e is InvalidOperationException or ArgumentException or IOException or COMException){ApplyColor();}
    }
    public void ForceFallbackForTest(){if(demo)ApplyColor();}
    void ApplyColor(){
        GlassReady=false;
        if(highContrast){surface.Background=SystemColors.WindowBrush;surface.BorderBrush=SystemColors.WindowTextBrush;return;}
        if(p.Background==1){surface.Background=Brushes.Transparent;surface.BorderBrush=Brushes.Transparent;return;}
        surface.BorderBrush=Brush("#55A5A6B1");
        surface.Background=Brush("#F02A2937");
    }
    [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int size);
    TextBlock T(string s,double size=17,bool muted=false,bool bold=false) => new(){Text=s,FontSize=size,Foreground=muted?Muted:Fg,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    static Grid Grid2(params GridLength[] widths){var g=new Grid();foreach(var w in widths)g.ColumnDefinitions.Add(new ColumnDefinition{Width=w});return g;}
    static void Add(Grid g,UIElement item,int col){Grid.SetColumn(item,col);g.Children.Add(item);}
    static readonly GridLength Star=new(1,GridUnitType.Star),Auto=GridLength.Auto;
    static readonly Dictionary<string,BitmapImage> Images=new();
    static Image WeatherIcon(string code,int size){
        var img=new Image{Width=size,Height=size,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center};
        if(!System.Text.RegularExpressions.Regex.IsMatch(code??"","^[a-z_]{1,48}$"))return img;
        try {
            if(!Images.TryGetValue(code!,out var b)){b=new BitmapImage(new Uri("pack://application:,,,/Assets/"+code+".png"));b.Freeze();Images[code!]=b;}
            img.Source=b;
        }catch(IOException){}catch(NotSupportedException){}
        return img;
    }
    Button Button(string label,Action action,bool selected=false,bool refreshButton=false){
        var b=new Button{Content=label,FontFamily=refreshButton?new FontFamily("Segoe MDL2 Assets"):FontFamily,FontSize=refreshButton?19:17,Height=refreshButton?32:38,MinWidth=refreshButton?32:0,Foreground=Fg,
            Padding=new Thickness(4),Background=highContrast?SystemColors.ControlBrush:selected?Brush("#FF2B5970"):refreshButton?Brushes.Transparent:Brush("#FF2B2D31"),
            BorderBrush=selected?Accent:refreshButton?Brushes.Transparent:Brush("#FF55565E"),BorderThickness=new Thickness(1),Cursor=Cursors.Hand};
        var border=new FrameworkElementFactory(typeof(Border));border.SetValue(Border.CornerRadiusProperty,new CornerRadius(5));border.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});border.SetBinding(Border.BorderBrushProperty,new System.Windows.Data.Binding("BorderBrush"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});border.SetBinding(Border.BorderThicknessProperty,new System.Windows.Data.Binding("BorderThickness"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        var presenter=new FrameworkElementFactory(typeof(ContentPresenter));presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty,HorizontalAlignment.Center);presenter.SetValue(ContentPresenter.VerticalAlignmentProperty,VerticalAlignment.Center);border.AppendChild(presenter);
        var template=new ControlTemplate(typeof(Button)){VisualTree=border};
        var hover=new Trigger{Property=IsMouseOverProperty,Value=true};hover.Setters.Add(new Setter(Control.BorderBrushProperty,Accent));template.Triggers.Add(hover);
        var disabled=new Trigger{Property=IsEnabledProperty,Value=false};disabled.Setters.Add(new Setter(OpacityProperty,.55));template.Triggers.Add(disabled);b.Template=template;b.Click+=(_,_)=>action();return b;
    }
    void Row(UIElement item,double bottom=4){if(item is FrameworkElement e)e.Margin=new Thickness(0,0,0,bottom);content.Children.Add(item);LayoutRows++;}
    void Detail(string icon,string title,string value) {
        var g=Grid2(new GridLength(30),Star,Auto);Add(g,WeatherIcon(icon,22),0);Add(g,T(title),1);Add(g,T(value),2);Row(g,8);
    }
    void SolarDetail() {
        var g=Grid2(new GridLength(30),Auto,Star);
        Add(g,WeatherIcon("daylight",22),0);
        solarTitle=T(L.T("Durée du jour","Daylight duration"));solarTitle.Margin=new Thickness(0,0,7,0);solarTitle.TextTrimming=TextTrimming.None;
        solarValue=T(WeatherData.DaylightWithTimes(TimeZoneInfo.ConvertTime(DateTimeOffset.Now,p.Zone).DateTime,p.Latitude,p.Longitude,p.Zone));
        solarValue.TextAlignment=TextAlignment.Right;solarValue.TextWrapping=TextWrapping.Wrap;solarValue.TextTrimming=TextTrimming.None;
        g.ToolTip=L.T("Horaires théoriques, en heure locale du système, pour un horizon dégagé (sans relief).","Theoretical times in the selected location’s time zone (or system time zone), with an unobstructed horizon.");
        Add(g,solarTitle,1);Add(g,solarValue,2);Row(g,8);
    }
    public void Render(WeatherResult? result,bool busy,bool hourly){
        content.Children.Clear();solarTitle=null;solarValue=null;LayoutRows=0;ForecastCount=0;int digits=p.ShowDecimals?1:0;var f=result?.Forecast;
        if(!p.Configured){Row(T("Mirivue Météo",18,false,true),12);Row(T(L.T("Choisis un lieu pour afficher la météo.","Choose a location to see the weather."),17),10);Row(Button(L.T("Configurer…","Settings…"),configure),4);return;}
        var refreshButton=Button("\uE72C",refresh,false,true);refreshButton.IsEnabled=!busy;refreshButton.ToolTip=L.T("Actualiser les prévisions. Le cache du fournisseur reste respecté.","Refresh the forecast. Provider caching rules are respected.");AutomationProperties.SetName(refreshButton,L.T("Actualiser les prévisions","Refresh forecast"));
        if(p.ShowTitle){var h=Grid2(Star,Auto);Add(h,T(p.Place,18,false,true),0);Add(h,refreshButton,1);Row(h,18);}
        var main=Grid2(new GridLength(90),Star,Auto,Auto);
        Add(main,WeatherIcon(f?.Symbol??"unknown",76),0);var conditions=new StackPanel{VerticalAlignment=VerticalAlignment.Center};var condition=T(f?.Condition??L.T("Météo","Weather"),24);condition.TextWrapping=TextWrapping.Wrap;conditions.Children.Add(condition);
        string age=L.T("Chargement…","Loading…");if(result!=null&&result.Updated!=DateTimeOffset.MinValue){var n=Math.Max(0,(int)(DateTimeOffset.UtcNow-result.Updated).TotalMinutes);age=n<1?L.T("À l’instant","Just now"):n<60?L.T($"Il y a {n} min",$"{n} min ago"):L.T($"Il y a {n/60} h",$"{n/60} h ago");}
        if(busy)age=L.T("Actualisation…","Refreshing…");else if(!string.IsNullOrEmpty(result?.Message))age=result.Message;
        var info=T(age,14,true);info.TextWrapping=TextWrapping.Wrap;conditions.Children.Add(info);Add(main,conditions,1);
        var temp=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Right};
        temp.Children.Add(T(WeatherData.Temperature(f?.Temperature,digits),26));
        if(f?.Daily.FirstOrDefault() is Day d){var range=T(WeatherData.Degrees(d.High,digits)+" / "+WeatherData.Degrees(d.Low,digits),15,true);range.HorizontalAlignment=HorizontalAlignment.Right;if(d.Partial)range.ToolTip=L.T("Minima et maxima disponibles pour le reste de la journée.","High and low for the remaining part of today.");temp.Children.Add(range);}
        Add(main,temp,2);if(!p.ShowTitle)Add(main,refreshButton,3);Row(main,24);
        if(p.ShowDetails){Detail("pressure",L.T("Pression atmosphérique","Atmospheric pressure"),f?.Pressure is double pr?WeatherData.Number(pr,digits)+" hPa":"—");Detail("humidity",L.T("Humidité","Humidity"),f?.Humidity is double hum?WeatherData.Number(hum,0)+" %":"—");Detail("wind",L.T("Vitesse du vent","Wind speed"),f?.Wind is double wind?WeatherData.Number(wind,digits)+" km/h"+(string.IsNullOrEmpty(f.Direction)?"":" ("+f.Direction+")"):"—");}
        if(p.ShowDaylight)SolarDetail();
        if(p.ShowForecast){
            var tabs=Grid2(Star,Star);Add(tabs,Button(L.T("Quotidienne","Daily"),()=>toggle(false),!hourly),0);Add(tabs,Button(L.T("Heure par heure","Hourly"),()=>toggle(true),hourly),1);tabs.Margin=new Thickness(0,5,0,7);Row(tabs,5);
            if(f!=null) {
                var forecasts=new UniformGrid{Rows=1,Columns=6};
                void Cell(DateTimeOffset when,string symbol,double t,double? low,bool partial) {
                    var c=new StackPanel{HorizontalAlignment=HorizontalAlignment.Stretch,Margin=new Thickness(0,1,0,2)};
                    void Center(TextBlock txt){txt.HorizontalAlignment=HorizontalAlignment.Center;c.Children.Add(txt);}
                    DateTime date=TimeZoneInfo.ConvertTime(when,p.Zone).DateTime;Center(T(hourly?date.ToString("HH:mm"):WeatherData.DayLabel(date),15));
                    var image=WeatherIcon(symbol,40);image.Margin=new Thickness(0,4,0,8);c.Children.Add(image);
                    Center(T(WeatherData.Degrees(t,digits),17));
                    if(!hourly){Center(T(WeatherData.Degrees(low,digits),16,true));if(p.ShowDaylight)Center(T(WeatherData.DaylightText(date,p.Latitude),14,true));}
                    if(partial)c.ToolTip=L.T("Minima et maxima des heures restant à venir.","High and low for the remaining hours.");forecasts.Children.Add(c);ForecastCount++;
                }
                if(hourly){foreach(var v in f.Hourly)Cell(v.Time,v.Symbol,v.Temperature,null,false);}else foreach(var v in f.Daily)Cell(v.Time,v.Symbol,v.High,v.Low,v.Partial);
                Row(forecasts,2);
            }
        }
        // Le nombre inclut les lignes logiques du bulletin (titre, état, détails, onglets et cellules).
        LayoutRows+=ForecastCount;
    }
}
internal sealed class SettingsWindow:Window
{
    public Preferences? Result{get;private set;}
    internal TextBlock BlurLabel{get;}
    internal Slider BlurSlider{get;}
    internal Button HelpButton{get;}
    public SettingsWindow(Preferences p){
        Title=L.T("Configurer Mirivue Météo","Mirivue Météo settings");Width=495;SizeToContent=SizeToContent.Height;ResizeMode=ResizeMode.NoResize;WindowStartupLocation=WindowStartupLocation.CenterOwner;ShowInTaskbar=false;
        MaxHeight=Math.Max(300,SystemParameters.WorkArea.Height-35);
        var root=new StackPanel{Margin=new Thickness(16),Orientation=Orientation.Vertical};Content=new ScrollViewer{Content=root,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        TextBox Input(string title,string value){root.Children.Add(new TextBlock{Text=title,Margin=new Thickness(0,4,0,2)});var input=new TextBox{Text=value,Padding=new Thickness(5)};root.Children.Add(input);return input;}
        CheckBox Check(string label,bool value){var c=new CheckBox{Content=label,IsChecked=value,Margin=new Thickness(0,4,0,2)};root.Children.Add(c);return c;}
        var place=Input(L.T("Lieu","Location"),p.Place);var lat=Input(L.T("Latitude (−90 à 90)","Latitude (−90 to 90)"),p.Configured?p.Latitude:"");var lon=Input(L.T("Longitude (−180 à 180)","Longitude (−180 to 180)"),p.Configured?p.Longitude:""); var alt=Input(L.T("Altitude (m ; vide = automatique)","Elevation (m; blank = automatic)"),p.Configured?(p.Altitude?.ToString(CultureInfo.InvariantCulture)??""):"");
        string? zone=p.TimeZoneId;lat.TextChanged+=(_,_)=>zone=null;lon.TextChanged+=(_,_)=>zone=null;
        var locationActions=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,7,0,4)};root.Children.Add(locationActions);
        var find=new Button{Content=L.T("Rechercher un lieu…","Find a place…"),Padding=new Thickness(9,4,9,4)};locationActions.Children.Add(find);
        var locate=new Button{Content=L.T("Me localiser","Use my location"),Padding=new Thickness(9,4,9,4),Margin=new Thickness(8,0,0,0)};locationActions.Children.Add(locate);
        Button? saveButton=null;
        var locationStatus=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,3,0,4)};root.Children.Add(locationStatus);
        void FillLocation(string name,double latitude,double longitude,int? elevation,string? tz,int decimals){place.Text=name.Length>80?name[..80]:name;lat.Text=latitude.ToString("F"+decimals,CultureInfo.InvariantCulture);lon.Text=longitude.ToString("F"+decimals,CultureInfo.InvariantCulture);alt.Text=elevation?.ToString(CultureInfo.InvariantCulture)??"";zone=tz;}
        find.Click+=(_,_)=>{var picker=new PlaceWindow{Owner=this};if(picker.ShowDialog()==true&&picker.Selected is Place selected){FillLocation(selected.Name,selected.Latitude,selected.Longitude,selected.Altitude,selected.Zone,4);locationStatus.Text=selected.Label;}};
        locate.Click+=async (_,_)=>{
            if(MessageBox.Show(this,L.T("Windows peut utiliser la localisation de cet appareil. Les coordonnées approximatives seront proposées dans les réglages, puis envoyées à MET Norway uniquement si tu les enregistres. Continuer ?","Windows can use this device’s location. Approximate coordinates will be suggested in settings and sent to MET Norway only if you save them. Continue?"),"Mirivue Météo",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
            locate.IsEnabled=false;find.IsEnabled=false;if(saveButton!=null)saveButton.IsEnabled=false;
            try{var access=await Windows.Devices.Geolocation.Geolocator.RequestAccessAsync();
                if(access!=Windows.Devices.Geolocation.GeolocationAccessStatus.Allowed){locationStatus.Text=L.T("Localisation refusée ou désactivée. Recherche une ville ou utilise les coordonnées manuelles.","Location denied or disabled. Search for a city or enter coordinates manually.");return;}
                var geo=new Windows.Devices.Geolocation.Geolocator{DesiredAccuracy=Windows.Devices.Geolocation.PositionAccuracy.Default};
                var pos=await geo.GetGeopositionAsync(TimeSpan.FromMinutes(5),TimeSpan.FromSeconds(15));var point=pos.Coordinate.Point.Position;
                if(!double.IsFinite(point.Latitude)||!double.IsFinite(point.Longitude)||Math.Abs(point.Latitude)>90||Math.Abs(point.Longitude)>180)throw new FormatException();
                var city=await Task.Run(()=>PlaceWindow.Catalog.Value.Nearest(point.Latitude,point.Longitude));
                if(!IsVisible)return;FillLocation(city?.Name??L.T("Ma position","My location"),point.Latitude,point.Longitude,city!=null&&Places.Distance(point.Latitude,point.Longitude,city.Latitude,city.Longitude)<5?city.Altitude:null,city?.Zone,3);
                locationStatus.Text=L.T("Position approximative proposée. Vérifie puis enregistre.","Approximate location suggested. Review and save.");
            }catch(Exception){locationStatus.Text=L.T("Localisation indisponible. Recherche une ville ou saisis les coordonnées.","Location unavailable. Search for a city or enter coordinates.");}
            finally{locate.IsEnabled=true;find.IsEnabled=true;if(saveButton!=null)saveButton.IsEnabled=true;}
        };
        root.Children.Add(new TextBlock{Text=L.T("Langue","Language"),Margin=new Thickness(0,8,0,3)});
        var language=new ComboBox{ItemsSource=new[]{L.T("Automatique (Windows)","Automatic (Windows)"),"Français","English"},SelectedIndex=p.Language=="fr"?1:p.Language=="en"?2:0};root.Children.Add(language);
        var title=Check(L.T("Afficher le nom du lieu","Show location name"),p.ShowTitle);var details=Check(L.T("Afficher pression, humidité et vent","Show pressure, humidity and wind"),p.ShowDetails);var daylight=Check(L.T("Afficher la durée du jour","Show daylight duration"),p.ShowDaylight);var forecast=Check(L.T("Afficher les prévisions","Show forecast"),p.ShowForecast);var decimals=Check(L.T("Afficher une décimale","Show one decimal place"),p.ShowDecimals);
        root.Children.Add(new TextBlock{Text=L.T("Fond du widget","Widget background"),Margin=new Thickness(0,7,0,3)});
        var background=new ComboBox{ItemsSource=new[]{L.T("Standard","Standard"),L.T("Aucun fond","No background"),L.T("Verre dépoli","Frosted glass")},SelectedIndex=p.Background};root.Children.Add(background);
        BlurLabel=new TextBlock{Text=L.T($"Intensité du flou du fond d’écran : {p.Intensity} %",$"Wallpaper blur intensity: {p.Intensity} %"),Margin=new Thickness(0,5,0,0),TextWrapping=TextWrapping.Wrap};root.Children.Add(BlurLabel);
        var tint=new Slider{Minimum=0,Maximum=100,Value=p.Intensity,TickFrequency=5,IsSnapToTickEnabled=true,AutoToolTipPlacement=AutoToolTipPlacement.TopLeft,AutoToolTipPrecision=0,IsMoveToPointEnabled=true}; BlurSlider=tint; AutomationProperties.SetName(tint,L.T("Intensité du flou en pourcentage","Blur intensity in percent")); tint.ValueChanged+=(_,e)=>BlurLabel.Text=L.T($"Intensité du flou du fond d’écran : {(int)e.NewValue} %",$"Wallpaper blur intensity: {(int)e.NewValue} %");root.Children.Add(tint);  
        root.Children.Add(new TextBlock{Text=L.T("Largeur du widget","Widget width"),Margin=new Thickness(0,5,0,0)});var width=new Slider{Minimum=400,Maximum=850,Value=p.Width,TickFrequency=10,IsSnapToTickEnabled=true};root.Children.Add(width);
        var top=Check(L.T("Toujours au premier plan","Always on top"),p.Topmost);
        var credits=new TextBlock{Text=L.T("Données : MET Norway (CC BY 4.0). Prévisions agrégées localement ; durée théorique du jour. Icônes MET Norway (MIT). Lieux : Open-Meteo / GeoNames (CC BY 4.0), API Géo (Licence Ouverte 2.0).","Data: MET Norway (CC BY 4.0). Forecasts aggregated locally; theoretical daylight. MET Norway icons (MIT). Places: Open-Meteo / GeoNames (CC BY 4.0), API Géo (Open Licence 2.0)."),TextWrapping=TextWrapping.Wrap,FontSize=12,Margin=new Thickness(0,8,0,4)};root.Children.Add(credits);
        var links=new TextBlock();foreach(var pair in new[]{("MET Norway","https://api.met.no/doc/License"),("API Géo","https://geo.api.gouv.fr/"),("GeoNames","https://www.geonames.org/"),("Open-Meteo","https://open-meteo.com/en/docs/geocoding-api"),(L.T("Licence CC BY 4.0","CC BY 4.0 licence"),"https://creativecommons.org/licenses/by/4.0/")}) {var hyperlink=new System.Windows.Documents.Hyperlink(new System.Windows.Documents.Run(pair.Item1)){NavigateUri=new Uri(pair.Item2)};hyperlink.RequestNavigate+=(_,e)=>Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri){UseShellExecute=true});links.Inlines.Add(hyperlink);links.Inlines.Add("   ");}root.Children.Add(links);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,10,0,0)};
        HelpButton=new Button{Content=L.T("Aide…","Help…"),Padding=new Thickness(14,5,14,5),Margin=new Thickness(0,0,8,0)};
        HelpButton.Click+=(_,_)=>new HelpWindow(PackageSupport.HasIdentity){Owner=this}.ShowDialog();actions.Children.Add(HelpButton);
        var ok=new Button{Content=L.T("Enregistrer","Save"),IsDefault=true,Padding=new Thickness(14,5,14,5)};var cancel=new Button{Content=L.T("Annuler","Cancel"),IsCancel=true,Padding=new Thickness(14,5,14,5),Margin=new Thickness(8,0,0,0)};saveButton=ok;actions.Children.Add(ok);actions.Children.Add(cancel);root.Children.Add(actions);
        ok.Click+=(_,_)=>{
            try{
                int? altitude=null;if(!string.IsNullOrWhiteSpace(alt.Text)){if(!int.TryParse(alt.Text,out int parsed))throw new FormatException(L.T("Altitude invalide","Invalid elevation"));altitude=parsed;}
                if(string.IsNullOrWhiteSpace(place.Text)||place.Text.Trim().Length>80)throw new FormatException(L.T("Lieu ou altitude invalide","Invalid location or elevation"));
                var newPrefs=new Preferences{Configured=true,Place=place.Text.Trim(),Latitude=lat.Text.Trim(),Longitude=lon.Text.Trim(),Altitude=altitude,Language=language.SelectedIndex==1?"fr":language.SelectedIndex==2?"en":"auto",TimeZoneId=zone,ShowTitle=title.IsChecked==true,ShowDetails=details.IsChecked==true,ShowDaylight=daylight.IsChecked==true,ShowForecast=forecast.IsChecked==true,ShowDecimals=decimals.IsChecked==true,Background=background.SelectedIndex,Intensity=(int)tint.Value,Width=width.Value,Topmost=top.IsChecked==true,Left=p.Left,Top=p.Top};
                _=newPrefs.Key;Result=newPrefs;DialogResult=true;
            }catch(FormatException e){MessageBox.Show(e.Message,L.T("Coordonnées","Coordinates"),MessageBoxButton.OK,MessageBoxImage.Warning);}
        };
    }
}

internal sealed class HelpWindow:Window
{
    internal TextBlock Body{get;}
    public HelpWindow(bool packaged){
        Title=L.T("Aide — Mirivue Météo","Help — Mirivue Météo");Width=455;SizeToContent=SizeToContent.Height;ResizeMode=ResizeMode.NoResize;WindowStartupLocation=WindowStartupLocation.CenterOwner;ShowInTaskbar=false;
        var root=new StackPanel{Margin=new Thickness(18)};Content=root;
        root.Children.Add(new TextBlock{Text=L.T("Lancement à l’ouverture de session","Start when signing in"),FontSize=17,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,10)});
        Body=new TextBlock{TextWrapping=TextWrapping.Wrap,Text=packaged?
            L.T("1. Ouvre les paramètres de Windows (Win + I).\n2. Va dans Applications → Démarrage.\n3. Active Mirivue Météo.\n\nPour désactiver le lancement automatique, désactive la même option. Si tu utilisais l’ancienne version portable, retire son raccourci de démarrage avant d’activer celui de la version Store.","1. Open Windows Settings (Win + I).\n2. Go to Apps → Startup.\n3. Enable Mirivue Météo.\n\nDisable the same option to stop automatic startup. If you used the portable version, remove its startup shortcut first."):
            L.T("Pour lancer la version portable à l’ouverture de session, crée un raccourci vers MeteoWindows.exe. Ouvre Win + R, saisis shell:startup, puis place le raccourci dans le dossier. Pour arrêter le lancement automatique, retire uniquement ce raccourci.","To start the portable version when signing in, create a shortcut to MeteoWindows.exe. Press Win + R, enter shell:startup and put the shortcut in that folder. Remove only that shortcut to disable startup.")};
        root.Children.Add(Body);
        root.Children.Add(new TextBlock{Text=L.T("Astuce : un clic droit sur le widget ou son icône dans la zone de notification permet d’accéder aux réglages et de quitter l’application.","Tip: right-click the widget or its notification area icon to access settings and exit."),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,10)});
        var close=new Button{Content=L.T("Fermer","Close"),IsDefault=true,IsCancel=true,Padding=new Thickness(16,6,16,6),HorizontalAlignment=HorizontalAlignment.Right};
        close.Click+=(_,_)=>Close();root.Children.Add(close);
    }
}

internal sealed class AboutWindow : Window
{
    internal System.Windows.Documents.Hyperlink PortalLink { get; }
    public AboutWindow()
    {
        Title=L.T("À propos — Mirivue Météo","About — Mirivue Météo");
        Width=455;SizeToContent=SizeToContent.Height;ResizeMode=ResizeMode.NoResize;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;ShowInTaskbar=false;
        var root=new StackPanel{Margin=new Thickness(18)};Content=root;
        root.Children.Add(new TextBlock{Text="Mirivue Météo",FontSize=22,FontWeight=FontWeights.SemiBold});
        root.Children.Add(new TextBlock{Text=L.T("Version : ","Version: ")+(typeof(AboutWindow).Assembly.GetName().Version?.ToString(3)??""),Margin=new Thickness(0,5,0,10)});
        root.Children.Add(new TextBlock{Text=L.T("Widget météo de bureau pour Windows 11. Données MET Norway. Code source sous licence MIT.","Desktop weather widget for Windows 11. Forecasts from MET Norway. Source code under the MIT licence."),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,10)});
        var address=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,14)};
        address.Inlines.Add(L.T("Site du projet :\n","Project website:\n"));
        var portal=new Uri("https://github.com/denamiel/Mirivue-Meteo");
        PortalLink=new System.Windows.Documents.Hyperlink(new System.Windows.Documents.Run(portal.AbsoluteUri)){NavigateUri=portal};
        PortalLink.RequestNavigate+=(_,e)=>{
            e.Handled=true;
            try{Process.Start(new ProcessStartInfo(portal.AbsoluteUri){UseShellExecute=true});}
            catch(System.ComponentModel.Win32Exception){MessageBox.Show(this,L.T("Impossible d’ouvrir le navigateur.","Could not open the browser."),"Mirivue Météo",MessageBoxButton.OK,MessageBoxImage.Warning);}
            catch(InvalidOperationException){MessageBox.Show(this,L.T("Impossible d’ouvrir le navigateur.","Could not open the browser."),"Mirivue Météo",MessageBoxButton.OK,MessageBoxImage.Warning);}
        };
        address.Inlines.Add(PortalLink);root.Children.Add(address);
        var close=new Button{Content=L.T("Fermer","Close"),IsDefault=true,IsCancel=true,Padding=new Thickness(16,6,16,6),HorizontalAlignment=HorizontalAlignment.Right};
        close.Click+=(_,_)=>Close();root.Children.Add(close);
    }
}

internal sealed class SmokeGeocodingHandler:System.Net.Http.HttpMessageHandler
{
    protected override Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage request,CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        if(request.RequestUri?.Host!="geocoding-api.open-meteo.com")throw new InvalidOperationException("Unexpected geocoding service");
        return Task.FromResult(new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.OK){
            Content=new System.Net.Http.StringContent("""{"results":[{"name":"Conflans","admin4":"Albertville","admin2":"Savoie","country":"France","country_code":"FR","latitude":45.6669,"longitude":6.3978,"elevation":337,"timezone":"Europe/Paris"}]}""",System.Text.Encoding.UTF8,"application/json")
        });
    }
}
