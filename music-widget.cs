// Music desktop widget - C# / WPF port of the PowerShell version (all batches A-G in one file).
// ASCII only on purpose. Build: see the notes next to the project file.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.Control;

// ---------------- system volume (Core Audio) ----------------
[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
class MMDeviceEnumeratorCom { }

[Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceEnumerator
{
    int EnumAudioEndpoints(int flow, int mask, out IntPtr devices);
    int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
}

[Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDevice
{
    int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
}

[Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioEndpointVolume
{
    int RegisterControlChangeNotify(IntPtr p);
    int UnregisterControlChangeNotify(IntPtr p);
    int GetChannelCount(out uint n);
    int SetMasterVolumeLevel(float l, ref Guid c);
    int SetMasterVolumeLevelScalar(float l, ref Guid c);
    int GetMasterVolumeLevel(out float l);
    int GetMasterVolumeLevelScalar(out float l);
    int SetChannelVolumeLevel(uint ch, float l, ref Guid c);
    int SetChannelVolumeLevelScalar(uint ch, float l, ref Guid c);
    int GetChannelVolumeLevel(uint ch, out float l);
    int GetChannelVolumeLevelScalar(uint ch, out float l);
    int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid c);
    int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
}

static class Vol
{
    static IAudioEndpointVolume ep;

    static IAudioEndpointVolume Ep()
    {
        if (ep == null)
        {
            IMMDeviceEnumerator e = (IMMDeviceEnumerator)(new MMDeviceEnumeratorCom());
            IMMDevice d;
            e.GetDefaultAudioEndpoint(0, 1, out d);
            Guid g = typeof(IAudioEndpointVolume).GUID;
            object o;
            d.Activate(ref g, 23, IntPtr.Zero, out o);
            ep = (IAudioEndpointVolume)o;
        }
        return ep;
    }

    static IAudioMeterInformation meter;
    public static void ResetMeter() { meter = null; }
    // loudness of everything that plays right now (0..1), used by the equalizer
    public static float Peak()
    {
        try
        {
            if (meter == null)
            {
                IMMDeviceEnumerator e = (IMMDeviceEnumerator)(new MMDeviceEnumeratorCom());
                IMMDevice d;
                e.GetDefaultAudioEndpoint(0, 1, out d);
                Guid g = typeof(IAudioMeterInformation).GUID;
                object o;
                d.Activate(ref g, 23, IntPtr.Zero, out o);
                meter = (IAudioMeterInformation)o;
            }
            float p;
            meter.GetPeakValue(out p);
            return p;
        }
        catch { meter = null; return 0; }
    }

    public static float Get() { try { float v; Ep().GetMasterVolumeLevelScalar(out v); return v; } catch { ep = null; throw; } }
    public static void Set(float v) { try { Guid c = Guid.Empty; Ep().SetMasterVolumeLevelScalar(v, ref c); } catch { ep = null; throw; } }
    public static bool GetMute() { try { bool m; Ep().GetMute(out m); return m; } catch { ep = null; throw; } }
    public static void SetMute(bool m) { try { Guid c = Guid.Empty; Ep().SetMute(m, ref c); } catch { ep = null; throw; } }
}

[Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioMeterInformation
{
    int GetPeakValue(out float peak);
}

[Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioSessionManager2
{
    int GetAudioSessionControl(IntPtr groupId, int flags, out IntPtr ctl);
    int GetSimpleAudioVolume(IntPtr groupId, int flags, out IntPtr vol);
    int GetSessionEnumerator(out IAudioSessionEnumerator e);
}

[Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioSessionEnumerator
{
    int GetCount(out int n);
    int GetSession(int i, [MarshalAs(UnmanagedType.IUnknown)] out object s);
}

[Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioSessionControl2
{
    int GetState(out int state);
    int GetDisplayName(out IntPtr name);
    int SetDisplayName(IntPtr name, ref Guid ctx);
    int GetIconPath(out IntPtr path);
    int SetIconPath(IntPtr path, ref Guid ctx);
    int GetGroupingParam(out Guid g);
    int SetGroupingParam(ref Guid g, ref Guid ctx);
    int RegisterAudioSessionNotification(IntPtr n);
    int UnregisterAudioSessionNotification(IntPtr n);
    int GetSessionIdentifier(out IntPtr id);
    int GetSessionInstanceIdentifier(out IntPtr id);
    int GetProcessId(out uint pid);
    [PreserveSig] int IsSystemSoundsSession();
    int SetDuckingPreference([MarshalAs(UnmanagedType.Bool)] bool opt);
}

[Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ISimpleAudioVolume
{
    int SetMasterVolume(float v, ref Guid ctx);
    int GetMasterVolume(out float v);
    int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid ctx);
    int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
}

// one program that is making sound (all its sessions together)
class MixApp
{
    public string Key = "", Name = "", Exe = "";
    public List<ISimpleAudioVolume> Vols = new List<ISimpleAudioVolume>();
}

static class Mix
{
    static IAudioSessionManager2 mgr;

    static IAudioSessionManager2 Mgr()
    {
        if (mgr == null)
        {
            IMMDeviceEnumerator e = (IMMDeviceEnumerator)(new MMDeviceEnumeratorCom());
            IMMDevice d;
            e.GetDefaultAudioEndpoint(0, 1, out d);
            Guid g = typeof(IAudioSessionManager2).GUID;
            object o;
            d.Activate(ref g, 23, IntPtr.Zero, out o);
            mgr = (IAudioSessionManager2)o;
        }
        return mgr;
    }

    // TEMPORARY: a short line about what was found, shown at the bottom of the mixer list
    public static string Diag = "";

    public static List<MixApp> Apps() { return Apps(false); }

    // all = also the programs that are quiet right now (but still have a sound session)
    public static List<MixApp> Apps(bool all)
    {
        List<MixApp> res = new List<MixApp>();
        int total = 0, sys = 0, idle = 0, playing = 0, expired = 0, noProc = 0, errs = 0;
        string lastErr = "";
        try
        {
            IAudioSessionEnumerator en;
            Mgr().GetSessionEnumerator(out en);
            en.GetCount(out total);
            uint me = (uint)Process.GetCurrentProcess().Id;
            for (int i = 0; i < total; i++)
            {
                try
                {
                    object so;
                    en.GetSession(i, out so);
                    IAudioSessionControl2 c2 = (IAudioSessionControl2)so;
                    if (c2.IsSystemSoundsSession() == 0) { sys++; continue; }
                    int st;
                    c2.GetState(out st);
                    if (st == 0) idle++; else if (st == 1) playing++; else expired++;
                    if (all ? st == 2 : st != 1) continue;      // normally only the ones that are playing right now
                    uint pid;
                    c2.GetProcessId(out pid);
                    if (pid == 0 || pid == me) { noProc++; continue; }
                    string pn, disp, exe = "";
                    try
                    {
                        Process p = Process.GetProcessById((int)pid);
                        pn = p.ProcessName; disp = pn;
                        try
                        {
                            exe = p.MainModule.FileName;
                            string fd = p.MainModule.FileVersionInfo.FileDescription;
                            if (!string.IsNullOrEmpty(fd)) disp = fd;
                        }
                        catch { }
                    }
                    catch { noProc++; continue; }
                    string key = pn.ToLowerInvariant();
                    MixApp app = null;
                    foreach (MixApp a in res) if (a.Key == key) { app = a; break; }
                    if (app == null) { app = new MixApp(); app.Key = key; app.Name = disp; app.Exe = exe; res.Add(app); }
                    app.Vols.Add((ISimpleAudioVolume)so);
                }
                catch (Exception ex) { errs++; lastErr = ex.GetType().Name + ": " + ex.Message; }
            }
            res.Sort(delegate(MixApp x, MixApp y) { return string.Compare(x.Name, y.Name, StringComparison.OrdinalIgnoreCase); });
        }
        catch (Exception ex) { mgr = null; errs++; lastErr = ex.GetType().Name + ": " + ex.Message; }
        if (!all) Diag = "sessions " + total + ", system sounds " + sys + ", idle " + idle + ", playing " + playing + ", expired " + expired
             + ", no process " + noProc + ", listed " + res.Count + ", errors " + errs + (lastErr == "" ? "" : " (" + lastErr + ")");
        return res;
    }

    // the program that makes the sound of a media session (the session only knows its app id, like "Chrome" or "Spotify.exe")
    public static MixApp Find(string aumid)
    {
        if (string.IsNullOrEmpty(aumid)) return null;
        string id = aumid.ToLowerInvariant();
        int bang = id.LastIndexOf('!');
        if (bang >= 0 && bang < id.Length - 1) id = id.Substring(bang + 1);
        if (id.EndsWith(".exe")) id = id.Substring(0, id.Length - 4);
        foreach (MixApp a in Apps(true))
        {
            string k = a.Key;
            if (k == id || (k.Length >= 4 && id.Contains(k)) || (id.Length >= 4 && k.Contains(id))) return a;
        }
        return null;
    }

    public static float Get(MixApp a)
    {
        float v = 0;
        foreach (ISimpleAudioVolume s in a.Vols) { s.GetMasterVolume(out v); break; }
        return v;
    }
    public static void Set(MixApp a, float v)
    {
        Guid c = Guid.Empty;
        foreach (ISimpleAudioVolume s in a.Vols) s.SetMasterVolume(v, ref c);
    }
    public static bool GetMute(MixApp a)
    {
        bool m = false;
        foreach (ISimpleAudioVolume s in a.Vols) { s.GetMute(out m); break; }
        return m;
    }
    public static void SetMute(MixApp a, bool m)
    {
        Guid c = Guid.Empty;
        foreach (ISimpleAudioVolume s in a.Vols) s.SetMute(m, ref c);
    }
}

// ---------------- window helpers (user32) ----------------
static class Desk
{
    struct POINT { public int X; public int Y; }

    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int cx, int cy, uint f);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);

    public static void ToolWin(IntPtr h) { SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x08000080); }
    public static void NoActivate(IntPtr h, bool on)
    {
        int ex = GetWindowLong(h, -20);
        if (on) ex |= 0x08000000; else ex &= ~0x08000000;
        SetWindowLong(h, -20, ex);
    }
    public static void Place(IntPtr h, int x, int y, int w, int hh) { SetWindowPos(h, IntPtr.Zero, x, y, w, hh, 0x54); }
    // moves only (no resize, no z-order change): used while dragging, much cheaper than Place
    public static void Move(IntPtr h, int x, int y) { SetWindowPos(h, IntPtr.Zero, x, y, 0, 0, 0x15); }
    public static void Top(IntPtr h) { SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, 0x13); }
    public static void Bottom(IntPtr h)
    {
        SetWindowPos(h, new IntPtr(-2), 0, 0, 0, 0, 0x13);
        SetWindowPos(h, new IntPtr(1), 0, 0, 0, 0, 0x13);
    }
    struct RECT { public int Left, Top, Right, Bottom; }
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int val, int size);

    static string ClassOf(IntPtr h)
    {
        StringBuilder sb = new StringBuilder(256);
        GetClassName(h, sb, 256);
        return sb.ToString();
    }

    public static string ForegroundClass()
    {
        IntPtr f = GetForegroundWindow();
        return f == IntPtr.Zero ? "(none)" : ClassOf(f);
    }

    // is there a normal, visible, not minimized program window on screen?
    public static bool AnyAppWindow(IntPtr self)
    {
        bool found = false;
        EnumWindows(delegate(IntPtr h, IntPtr l)
        {
            if (h == self || !IsWindowVisible(h) || IsIconic(h)) return true;
            int ex = GetWindowLong(h, -20);
            if ((ex & 0x80) != 0 || (ex & 0x08000000) != 0) return true;
            int cloaked;
            DwmGetWindowAttribute(h, 14, out cloaked, 4);
            if (cloaked != 0) return true;
            string c = ClassOf(h);
            if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd") return true;
            RECT r;
            if (!GetWindowRect(h, out r)) return true;
            if (r.Right - r.Left < 120 || r.Bottom - r.Top < 120) return true;
            found = true;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    // the desktop window is drawn over the widget (it fell behind it)
    static bool CoveredByDesktop(IntPtr self)
    {
        if (!IsWindowVisible(self)) return false;
        RECT r;
        if (!GetWindowRect(self, out r)) return false;
        POINT p;
        p.X = (r.Left + r.Right) / 2; p.Y = (r.Top + r.Bottom) / 2;
        IntPtr t = WindowFromPoint(p);
        if (t == IntPtr.Zero) return false;
        string c = ClassOf(GetAncestor(t, 2));
        return c == "Progman" || c == "WorkerW";
    }

    // the desktop is on top: Win+D, the corner of the taskbar, "show the desktop" / "minimize all" in the taskbar menu,
    // or the widget got lost behind the desktop while no program window is open
    public static bool DesktopActive(IntPtr self, bool raised)
    {
        IntPtr f = GetForegroundWindow();
        string c = f == IntPtr.Zero ? "" : ClassOf(f);
        if (c == "WorkerW" || c == "Progman") return true;
        if (c == "" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd") return !AnyAppWindow(self);
        if (raised || CoveredByDesktop(self)) return !AnyAppWindow(self);
        return false;
    }

    public static void ClickThru(IntPtr h, bool on)
    {
        int ex = GetWindowLong(h, -20);
        if (on) ex |= 0x20; else ex &= ~0x20;
        SetWindowLong(h, -20, ex);
    }

    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
    public static bool AnyMouseButtonDown() { return (GetAsyncKeyState(1) & 0x8000) != 0 || (GetAsyncKeyState(2) & 0x8000) != 0; }

    // class of the top-level window under a screen point (a click-through window is skipped by Windows here)
    public static string RootClassAt(int x, int y, IntPtr self, out bool isSelf)
    {
        POINT p;
        p.X = x; p.Y = y;
        isSelf = false;
        IntPtr t = WindowFromPoint(p);
        if (t == IntPtr.Zero) return "";
        IntPtr root = GetAncestor(t, 2);
        isSelf = root == self;
        return ClassOf(root);
    }

    // can the person see the widget right now (nothing is covering it, it is not minimized)?
    public static bool VisibleOnScreen(IntPtr self)
    {
        if (self == IntPtr.Zero || !IsWindowVisible(self) || IsIconic(self)) return false;
        RECT r;
        if (!GetWindowRect(self, out r)) return false;
        int w = r.Right - r.Left, h = r.Bottom - r.Top;
        int ok = 0;
        for (int iy = 1; iy <= 3; iy++)
        {
            for (int ix = 1; ix <= 3; ix++)
            {
                POINT p;
                p.X = r.Left + w * ix / 4; p.Y = r.Top + h * iy / 4;
                IntPtr t = WindowFromPoint(p);
                if (t == IntPtr.Zero) continue;
                IntPtr root = GetAncestor(t, 2);
                if (root == self) { ok++; continue; }
                string c = ClassOf(root);
                if (c == "Progman" || c == "WorkerW") ok++;   // only the desktop is there, nothing covers the widget
            }
        }
        return ok >= 3;
    }

    public static int CursorX() { POINT p; GetCursorPos(out p); return p.X; }
    public static int CursorY() { POINT p; GetCursorPos(out p); return p.Y; }
}

// ---------------- the widget ----------------
class MusicWidget
{
    static readonly string Corner = "BR";   // default corner: BR / BL / TR / TL
    static readonly int EdgeGap = 20;
    const int PadL = 64, PadR = 64, PadT = 26;   // transparent margins around the square (DIPs)

    static readonly string AppData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    static readonly string CfgPath = Path.Combine(AppData, "music-widget.json");   // same file/format as the PowerShell version
    static readonly string LogPath = Path.Combine(Path.GetTempPath(), "music-widget.log");
    static readonly string StartupLnk = Path.Combine(AppData, @"Microsoft\Windows\Start Menu\Programs\Startup\Music desktop widget.lnk");
    static readonly string[] BtnKeys = { "prev", "play", "next", "flt", "set", "mute" };
    static readonly string[] Presets = { "#1E1E1E", "#2B2B2B", "#1F3A5F", "#3B1F5F", "#5F1F3A", "#1F5F3A", "#FF8FB1", "#FFB347", "#4FC3F7", "#A5D6A7", "#FFFFFF" };

    const string Xaml = @"
<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
        xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
        WindowStyle='None' AllowsTransparency='True' Background='Transparent'
        ResizeMode='NoResize' ShowInTaskbar='False' ShowActivated='False'
        Width='428' Height='356' WindowStartupLocation='Manual'>
  <Window.Resources>
    <Style x:Key='HandleStyle' TargetType='Thumb'>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='Thumb'><Border Background='#01000000'/></ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
  </Window.Resources>
  <Grid>
    <Border Name='Root' Margin='64,26,64,0' CornerRadius='9' Background='#731E1E1E'>
      <Grid>
        <Border Name='BgImg' CornerRadius='9' IsHitTestVisible='False'/>
        <Canvas Name='EqLayer' IsHitTestVisible='False' ClipToBounds='True'/>
        <Grid Margin='17'>
          <Grid.RowDefinitions>
            <RowDefinition Height='*'/>
            <RowDefinition Height='Auto'/>
            <RowDefinition Height='Auto'/>
            <RowDefinition Height='100'/>
          </Grid.RowDefinitions>
          <Border Name='CoverBox' Grid.Row='0' CornerRadius='5' MinHeight='30'/>
          <Canvas Grid.Row='1' Height='32' ClipToBounds='True' Margin='2,10,2,0'>
            <TextBlock Name='Title' Foreground='White' FontSize='23' FontWeight='Bold'>
              <TextBlock.RenderTransform><TranslateTransform x:Name='TitleTr'/></TextBlock.RenderTransform>
            </TextBlock>
          </Canvas>
          <Canvas Grid.Row='2' Height='26' ClipToBounds='True' Margin='2,0,2,0'>
            <TextBlock Name='Artist' Foreground='#CCCCCC' FontSize='19'>
              <TextBlock.RenderTransform><TranslateTransform x:Name='ArtistTr'/></TextBlock.RenderTransform>
            </TextBlock>
          </Canvas>
          <Canvas Name='BtnLayer' Grid.Row='0' Grid.RowSpan='4'>
            <Button Name='Prev' Content='&#xE100;' FontFamily='Segoe MDL2 Assets'/>
            <Button Name='Play' FontFamily='Segoe MDL2 Assets'><TextBlock Name='PlayIcon' Text='&#xE102;'/></Button>
            <Button Name='Next' Content='&#xE101;' FontFamily='Segoe MDL2 Assets'/>
            <Button Name='FloatBtn' Content='&#xE8A7;' FontFamily='Segoe MDL2 Assets'/>
            <Button Name='SetBtn' Content='&#xE713;' FontFamily='Segoe MDL2 Assets'/>
            <Button Name='MuteBtn' Content='&#xE767;' FontFamily='Segoe MDL2 Assets'/>
          </Canvas>
          <Canvas Name='FrameLayer' Grid.Row='0' Grid.RowSpan='4'/>
        </Grid>
      </Grid>
    </Border>

    <Grid Name='VolZone' Width='64' HorizontalAlignment='Left' Margin='0,26,0,0' Background='#01000000' Opacity='0'>
      <Border Name='VolPanel' CornerRadius='9' Background='#731E1E1E' Margin='0,0,6,0' Padding='4,6,4,6'>
        <Grid>
          <Grid.RowDefinitions>
            <RowDefinition Height='Auto'/>
            <RowDefinition Height='Auto'/>
            <RowDefinition Height='*'/>
          </Grid.RowDefinitions>
          <StackPanel Grid.Row='0' Name='MixIcons' Margin='0,0,0,4'/>
          <Grid Grid.Row='1' Height='26'>
            <TextBlock Name='VolText' Text='0%' Foreground='White' FontSize='15' FontWeight='SemiBold'
                       HorizontalAlignment='Center' VerticalAlignment='Center' Background='#01000000'
                       ToolTip='Double-click to type a value'/>
            <TextBox Name='VolBox' Visibility='Collapsed' Width='46' Height='24' MaxLength='3'
                     TextAlignment='Center' VerticalContentAlignment='Center' FontSize='13'/>
          </Grid>
          <Slider Grid.Row='2' Name='Vol' Orientation='Vertical' Minimum='0' Maximum='100'
                  IsMoveToPointEnabled='True' HorizontalAlignment='Center' Margin='0,8,0,2'/>
        </Grid>
      </Border>
    </Grid>

    <Border Name='MixList' Visibility='Collapsed' HorizontalAlignment='Left' VerticalAlignment='Top' Margin='58,26,0,0'
            Width='230' MaxHeight='300' CornerRadius='9' Background='#F21E1E1E' Padding='10,8,10,2'>
      <ScrollViewer VerticalScrollBarVisibility='Auto'><StackPanel Name='MixRows'/></ScrollViewer>
    </Border>

  </Grid>
</Window>";

    const string BtnStyleFancy = @"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='Button'>
        <Grid RenderTransformOrigin='0.5,0.5'>
          <Grid.RenderTransform><ScaleTransform x:Name='sc' ScaleX='1' ScaleY='1'/></Grid.RenderTransform>
          <Border Background='{TemplateBinding Background}' CornerRadius='RADIUS' SnapsToDevicePixels='True'/>
          <Border x:Name='hl' Background='White' Opacity='0' CornerRadius='RADIUS' IsHitTestVisible='False'/>
          <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center' Margin='10,3,10,3'/>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'>
            <Trigger.EnterActions><BeginStoryboard><Storyboard>
              <DoubleAnimation Storyboard.TargetName='hl' Storyboard.TargetProperty='Opacity' To='0.22' Duration='0:0:0.12'/>
            </Storyboard></BeginStoryboard></Trigger.EnterActions>
            <Trigger.ExitActions><BeginStoryboard><Storyboard>
              <DoubleAnimation Storyboard.TargetName='hl' Storyboard.TargetProperty='Opacity' To='0' Duration='0:0:0.2'/>
            </Storyboard></BeginStoryboard></Trigger.ExitActions>
          </Trigger>
          <Trigger Property='IsPressed' Value='True'>
            <Trigger.EnterActions><BeginStoryboard><Storyboard>
              <DoubleAnimation Storyboard.TargetName='sc' Storyboard.TargetProperty='ScaleX' To='0.93' Duration='0:0:0.06'/>
              <DoubleAnimation Storyboard.TargetName='sc' Storyboard.TargetProperty='ScaleY' To='0.93' Duration='0:0:0.06'/>
            </Storyboard></BeginStoryboard></Trigger.EnterActions>
            <Trigger.ExitActions><BeginStoryboard><Storyboard>
              <DoubleAnimation Storyboard.TargetName='sc' Storyboard.TargetProperty='ScaleX' To='1' Duration='0:0:0.1'/>
              <DoubleAnimation Storyboard.TargetName='sc' Storyboard.TargetProperty='ScaleY' To='1' Duration='0:0:0.1'/>
            </Storyboard></BeginStoryboard></Trigger.ExitActions>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";

    const string BtnStyleSimple = @"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='Button'>
        <Border Background='{TemplateBinding Background}' CornerRadius='RADIUS'>
          <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center' Margin='10,3,10,3'/>
        </Border>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";

    const string SliderXaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style x:Key='RbH' TargetType='RepeatButton'>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='RepeatButton'>
        <Grid Background='Transparent'>
          <Border Height='6' CornerRadius='3' VerticalAlignment='Center' Background='{Binding Foreground, RelativeSource={RelativeSource AncestorType=Slider}}'/>
        </Grid>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <Style x:Key='RbV' TargetType='RepeatButton'>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='RepeatButton'>
        <Grid Background='Transparent'>
          <Border Width='6' CornerRadius='3' HorizontalAlignment='Center' Background='{Binding Foreground, RelativeSource={RelativeSource AncestorType=Slider}}'/>
        </Grid>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <Style x:Key='RbNone' TargetType='RepeatButton'>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='RepeatButton'><Grid Background='Transparent'/></ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <Style x:Key='SliderThumb' TargetType='Thumb'>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Thumb'>
        <Ellipse Width='16' Height='16' Stroke='#55000000' StrokeThickness='1' Fill='{Binding Foreground, RelativeSource={RelativeSource AncestorType=Slider}}'/>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <Style x:Key='RoundSliderH' TargetType='Slider'>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='MinHeight' Value='20'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Slider'>
        <Grid Background='Transparent'>
          <Border Height='6' CornerRadius='3' VerticalAlignment='Center' Background='{TemplateBinding Background}'/>
          <Track Name='PART_Track'>
            <Track.DecreaseRepeatButton><RepeatButton Style='{StaticResource RbH}' Command='Slider.DecreaseLarge'/></Track.DecreaseRepeatButton>
            <Track.IncreaseRepeatButton><RepeatButton Style='{StaticResource RbNone}' Command='Slider.IncreaseLarge'/></Track.IncreaseRepeatButton>
            <Track.Thumb><Thumb Style='{StaticResource SliderThumb}'/></Track.Thumb>
          </Track>
        </Grid>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <Style x:Key='RoundSliderV' TargetType='Slider'>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='MinWidth' Value='20'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Slider'>
        <Grid Background='Transparent'>
          <Border Width='6' CornerRadius='3' HorizontalAlignment='Center' Background='{TemplateBinding Background}'/>
          <Track Name='PART_Track'>
            <Track.DecreaseRepeatButton><RepeatButton Style='{StaticResource RbV}' Command='Slider.DecreaseLarge'/></Track.DecreaseRepeatButton>
            <Track.IncreaseRepeatButton><RepeatButton Style='{StaticResource RbNone}' Command='Slider.IncreaseLarge'/></Track.IncreaseRepeatButton>
            <Track.Thumb><Thumb Style='{StaticResource SliderThumb}'/></Track.Thumb>
          </Track>
        </Grid>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
</ResourceDictionary>";

    // ---- elements ----
    Window win;
    Border root, bgImg, coverBox, volPanel;
    TextBlock title, artist, playIcon, volText;
    TranslateTransform titleTr, artistTr;
    Button prev, play, next, floatBtn, setBtn, muteBtn;
    Slider vol;
    TextBox volBox;
    Grid volZone;
    // controls on the widget: top bar (resize / move), style bar over the preview, resize frame, move layer
    StackPanel topBar, styleBar;
    Border moveBtn, sizeBtn, moveSurface, winOutline;
    Grid winFrame;
    Border[] styleBtns = new Border[3];
    List<Border> uiBtns = new List<Border>();
    List<System.Windows.Shapes.Shape> uiIcons = new List<System.Windows.Shapes.Shape>();
    Canvas rzIcon, rzCur;
    System.Windows.Shapes.Rectangle rzRect;
    DispatcherTimer uiTimer;
    long styleHold;
    bool topShown, styleShown;
    int rzCx, rzCy, rzPx, rzPy;
    double rzW, rzH;
    string rzEdge = "";
    // cover after the filter
    BitmapSource coverShown, shownSrc;
    int shownFilter = -1, appliedFilter = -1;
    // tonearm
    System.Windows.Shapes.Path arm;
    Canvas armLayer;
    RotateTransform armRot;
    Point armTip;
    double armStart, armEnd, armPark, armLast, trackFrac = -1;
    string armKey = "";
    Canvas btnLayer, frameLayer;
    Dictionary<string, Button> btnMap = new Dictionary<string, Button>();
    Dictionary<string, Grid> frames = new Dictionary<string, Grid>();
    Dictionary<string, Border> outlines = new Dictionary<string, Border>();
    Dictionary<string, Thumb> movers = new Dictionary<string, Thumb>();
    Dictionary<string, List<Thumb>> handles = new Dictionary<string, List<Thumb>>();
    Brush brFaint, brBright;
    Style btnStyle;
    int btnStyleRadius = -1;

    // ---- settings (saved in %APPDATA%\music-widget.json) ----
    Dictionary<string, double> num = new Dictionary<string, double>();
    Dictionary<string, string> str = new Dictionary<string, string>();
    Dictionary<string, double> num0;
    Dictionary<string, string> str0;

    // ---- state ----
    IntPtr hwnd = IntPtr.Zero;
    double scale = 1.0;
    int px, py, pw = 428, ph = 356, offX, offY, startPx, startPy;
    bool hasXY, moving, onTop, syncing, editingVol, floating, busy;
    string mode = "none";
    // smooth button physics: display positions (left / top), speeds, and sim state
    double[] sx = new double[6], st = new double[6], vx = new double[6], vt = new double[6];
    double lastHc = -1;
    bool simOn, settling;
    long simTick;
    int calmFrames;
    string dragKey = "";

    // mixer: a list of the programs that are making sound, opened from the speaker button above the volume
    StackPanel mixIcons, mixRows;
    Border mixList, mixToggle;
    List<MixApp> mixApps = new List<MixApp>();
    bool mixOpen, mixSync;
    DispatcherTimer mixTimer;
    Dictionary<string, ImageSource> mixIconCache = new Dictionary<string, ImageSource>();
    Style mixSliderStyle;
    class MixRow { public MixApp App; public Slider S; public TextBlock Pct, MuteG; }
    List<MixRow> mixRowList = new List<MixRow>();
    TextBlock mixDiag;
    bool clickAll, ctOn, ctHover;
    DispatcherTimer ctTimer;
    Border setOuter, setSep;
    static BitmapSource gearImg;

    // cover re-check and real spectrum
    string coverSum = "";
    int coverWatch;

    // equalizer behind everything, when there is no background picture
    Canvas eqLayer;
    System.Windows.Shapes.Rectangle[] eqBars;
    const int EqN = 28;
    double[] eqH = new double[EqN];
    bool eqRun, eqWantedNow;
    double eqRef = 0.05, eqLevel;
    long eqT0;
    int eqCount;
    DispatcherTimer eqTimer;
    string lastKey = "", playState = "", marqueeKey = "", loadedImg = "";
    int coverTries;
    int lpx = int.MinValue, lpy, lpw, lph, appliedFit = -1;
    BitmapSource coverBmp;
    // disc looks of the preview: 1 = vinyl record, 2 = CD in a case
    Canvas discLayer;
    Grid vinylHost, cdHost, cdFront;
    Border cdFrontImg, cdSpine, cdSpineLine, cdNotchT, cdNotchB;
    System.Windows.Shapes.Ellipse vinylCover;
    System.Windows.Shapes.Path cdArt;
    TextBlock vinylNote;
    Brush cdPlain;
    RotateTransform vinylRot, cdRot;
    ScaleTransform vinylScale = new ScaleTransform(1, 1), cdScale = new ScaleTransform(1, 1), cdFlip = new ScaleTransform(1, 1);
    AnimationClock vinylClock;
    bool vinylSpinning;
    int appliedStyle = -1;
    ResourceDictionary sliderRes;
    SolidColorBrush volTrack;
    Color? coverCol;
    ImageBrush imgBrush;
    Window setWin, overlay;
    Button tbSize, tbPos;
    Dictionary<string, TextBox> colorBoxes = new Dictionary<string, TextBox>();
    Dictionary<string, CheckBox> colorChecks = new Dictionary<string, CheckBox>();
    Dictionary<string, Border> colorSwatches = new Dictionary<string, Border>();
    GlobalSystemMediaTransportControlsSessionManager mgr;
    DispatcherTimer zTimer, timer;

    public Window Win { get { return win; } }

    public MusicWidget()
    {
        win = (Window)XamlReader.Parse(Xaml);
        root = (Border)win.FindName("Root");
        bgImg = (Border)win.FindName("BgImg");
        coverBox = (Border)win.FindName("CoverBox");
        title = (TextBlock)win.FindName("Title");
        artist = (TextBlock)win.FindName("Artist");
        titleTr = (TranslateTransform)win.FindName("TitleTr");
        artistTr = (TranslateTransform)win.FindName("ArtistTr");
        playIcon = (TextBlock)win.FindName("PlayIcon");
        prev = (Button)win.FindName("Prev");
        play = (Button)win.FindName("Play");
        next = (Button)win.FindName("Next");
        floatBtn = (Button)win.FindName("FloatBtn");
        setBtn = (Button)win.FindName("SetBtn");
        muteBtn = (Button)win.FindName("MuteBtn");
        vol = (Slider)win.FindName("Vol");
        volBox = (TextBox)win.FindName("VolBox");
        volText = (TextBlock)win.FindName("VolText");
        volZone = (Grid)win.FindName("VolZone");
        volPanel = (Border)win.FindName("VolPanel");
        mixIcons = (StackPanel)win.FindName("MixIcons");
        eqLayer = (Canvas)win.FindName("EqLayer");
        mixList = (Border)win.FindName("MixList");
        mixRows = (StackPanel)win.FindName("MixRows");
        BuildEq();
        BuildVinyl();
        btnLayer = (Canvas)win.FindName("BtnLayer");
        frameLayer = (Canvas)win.FindName("FrameLayer");

        btnMap["prev"] = prev; btnMap["play"] = play; btnMap["next"] = next;
        btnMap["flt"] = floatBtn; btnMap["set"] = setBtn; btnMap["mute"] = muteBtn;

        brFaint = new SolidColorBrush(Color.FromArgb(110, 255, 255, 255)); brFaint.Freeze();
        brBright = Brushes.White;

        SetDefaults();
        foreach (string k in BtnKeys) MakeFrame(k);
        try { sliderRes = (ResourceDictionary)XamlReader.Parse(SliderXaml); } catch (Exception ex) { Log("slider style: " + ex.Message); }
        volTrack = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255));
        volTrack.Freeze();
        StyleSlider(vol, true);
        Wire();
        InitMedia();
    }

    // ---------------- helpers ----------------
    public static void Log(string m)
    {
        try { File.AppendAllText(LogPath, DateTime.Now.ToString("s") + " " + m + "\r\n"); } catch { }
    }

    static bool TryColor(string s, out Color c)
    {
        try { c = (Color)ColorConverter.ConvertFromString(s); return true; }
        catch { c = Colors.Black; return false; }
    }

    void SetDefaults()
    {
        num["w"] = 300; num["h"] = 400; num["radius"] = 9; num["opacity"] = 45; num["btnRadius"] = 10;
        num["bgAuto"] = 1; num["btnAuto"] = 1; num["volWheel"] = 1; num["imgOpacity"] = 60; num["coverFit"] = 0; num["coverStyle"] = 0; num["cdSide"] = 0; num["coverFilter"] = 0; num["jelly"] = 1; num["eq"] = 1; num["clickThru"] = 1;
        str["bg"] = "#1E1E1E"; str["btn"] = "#3A3A3A"; str["bgImage"] = ""; str["vol"] = "#E6E6E6"; str["lang"] = "en";
        ResetSizes();
        ResetPositions();
        num0 = new Dictionary<string, double>(num);
        str0 = new Dictionary<string, string>(str);
    }

    void ResetSizes()
    {
        num["prevW"] = 64; num["prevH"] = 49; num["playW"] = 64; num["playH"] = 49; num["nextW"] = 64; num["nextH"] = 49;
        num["fltW"] = 32; num["fltH"] = 32; num["setW"] = 32; num["setH"] = 32; num["muteW"] = 32; num["muteH"] = 32;
    }

    // default layout: every button is centered under the preview: the three play controls in a row above, the small ones in a row at the bottom
    void ResetPositions()
    {
        double wc = num["w"] - 34;
        double smallH = Math.Max(num["fltH"], Math.Max(num["setH"], num["muteH"]));
        double mainRow = num["prevW"] + 8 + num["playW"] + 8 + num["nextW"];
        double x0 = Math.Max(0, (wc - mainRow) / 2);
        num["prevX"] = x0;
        num["playX"] = x0 + num["prevW"] + 8;
        num["nextX"] = num["playX"] + num["playW"] + 8;
        double yy = 4 + smallH + 8;
        num["prevY"] = yy; num["playY"] = yy; num["nextY"] = yy;
        double smallRow = num["fltW"] + 8 + num["setW"] + 8 + num["muteW"];
        double s0 = Math.Max(0, (wc - smallRow) / 2);
        num["fltX"] = s0;
        num["setX"] = s0 + num["fltW"] + 8;
        num["muteX"] = num["setX"] + num["setW"] + 8;
        num["fltY"] = 4; num["setY"] = 4; num["muteY"] = 4;
    }

    // the layout that older versions used as the factory default (play row at the left, small buttons at the right)
    bool IsOldDefaultLayout()
    {
        double wc = num["w"] - 34;
        double smallH = Math.Max(num["fltH"], Math.Max(num["setH"], num["muteH"]));
        double yy = 4 + smallH + 8;
        return Near(num["prevX"], 4) && Near(num["playX"], 4 + num["prevW"] + 8) && Near(num["nextX"], num["playX"] + num["playW"] + 8)
            && Near(num["prevY"], yy) && Near(num["playY"], yy) && Near(num["nextY"], yy)
            && Near(num["muteX"], wc - 4 - num["muteW"]) && Near(num["setX"], num["muteX"] - 8 - num["setW"]) && Near(num["fltX"], num["setX"] - 8 - num["fltW"])
            && Near(num["fltY"], 4) && Near(num["setY"], 4) && Near(num["muteY"], 4);
    }

    static bool Near(double a, double b) { return Math.Abs(a - b) < 1.5; }

    // the widget grows only to the right, so when its width changes the buttons keep their place relative to the center
    double lastW = -1;
    void ShiftButtonsX(double d)
    {
        foreach (string k in BtnKeys) num[k + "X"] += d;
    }

    void LoadCfg()
    {
        try
        {
            if (!File.Exists(CfgPath)) return;
            using (JsonDocument doc = JsonDocument.Parse(File.ReadAllText(CfgPath)))
            {
                foreach (JsonProperty p in doc.RootElement.EnumerateObject())
                {
                    if (p.Value.ValueKind == JsonValueKind.String) str[p.Name] = p.Value.GetString();
                    else if (p.Value.ValueKind == JsonValueKind.Number) num[p.Name] = p.Value.GetDouble();
                }
            }
            hasXY = num.ContainsKey("x") && num.ContainsKey("y");
            if (!num0.ContainsKey("prevX") || !File.ReadAllText(CfgPath).Contains("prevX")) ResetPositions();
            else if (IsOldDefaultLayout()) ResetPositions();
        }
        catch (Exception ex) { Log("load cfg: " + ex.Message); }
    }

    // x, y saved in the config are the position of the visible square (not of the whole window)
    void SaveCfg()
    {
        try
        {
            num["x"] = px + (int)(PadL * scale);
            num["y"] = py + (int)(PadT * scale);
            Dictionary<string, object> d = new Dictionary<string, object>();
            foreach (KeyValuePair<string, double> kv in num) d[kv.Key] = kv.Value;
            foreach (KeyValuePair<string, string> kv in str) d[kv.Key] = kv.Value;
            File.WriteAllText(CfgPath, JsonSerializer.Serialize(d, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) { Log("save cfg: " + ex.Message); }
    }

    void ClampPos()
    {
        Rect wa = SystemParameters.WorkArea;
        int cw = (int)(num["w"] * scale), ch = (int)(num["h"] * scale);
        int oL = (int)(PadL * scale), oT = (int)(PadT * scale);
        px = Math.Max((int)(wa.Left * scale) - oL, Math.Min(px, (int)(wa.Right * scale) - oL - cw));
        py = Math.Max((int)(wa.Top * scale) - oT, Math.Min(py, (int)(wa.Bottom * scale) - oT - ch));
    }

    // volume panel goes on the left; if there is no room on the left of the screen it goes to the right
    void UpdateVolSide()
    {
        Rect wa = SystemParameters.WorkArea;
        int oL = (int)(PadL * scale);
        HorizontalAlignment side = ((px + oL) - oL < (int)(wa.Left * scale)) ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        if (volZone.HorizontalAlignment != side)
        {
            volZone.HorizontalAlignment = side;
            volPanel.Margin = side == HorizontalAlignment.Right ? new Thickness(6, 0, 0, 0) : new Thickness(0, 0, 6, 0);
        }
    }

    void PlaceWidget()
    {
        if (hwnd == IntPtr.Zero) return;
        UpdateVolSide();
        if (px == lpx && py == lpy && pw == lpw && ph == lph) return;
        lpx = px; lpy = py; lpw = pw; lph = ph;
        Desk.Place(hwnd, px, py, pw, ph);
    }

    void SettleZ()
    {
        if (hwnd == IntPtr.Zero) return;
        if (floating) Desk.Top(hwnd); else Desk.Bottom(hwnd);
        onTop = false;
    }

    static void Fade(UIElement el, double to, int ms)
    {
        el.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms)));
    }

    void SetButtonStyle(int rad)
    {
        if (btnStyleRadius == rad) return;
        btnStyleRadius = rad;
        try { btnStyle = (Style)XamlReader.Parse(BtnStyleFancy.Replace("RADIUS", rad.ToString(CultureInfo.InvariantCulture))); }
        catch (Exception ex)
        {
            Log("fancy button style failed: " + ex.Message);
            btnStyle = (Style)XamlReader.Parse(BtnStyleSimple.Replace("RADIUS", rad.ToString(CultureInfo.InvariantCulture)));
        }
        foreach (KeyValuePair<string, Button> kv in btnMap) kv.Value.Style = btnStyle;
    }

    void ApplyBgImage()
    {
        string pth = str["bgImage"];
        if (pth != loadedImg)
        {
            loadedImg = pth;
            imgBrush = null;
            if (!string.IsNullOrEmpty(pth) && File.Exists(pth))
            {
                try
                {
                    BitmapImage b = new BitmapImage();
                    b.BeginInit();
                    b.CacheOption = BitmapCacheOption.OnLoad;
                    b.DecodePixelWidth = 900;
                    b.UriSource = new Uri(pth);
                    b.EndInit();
                    b.Freeze();
                    imgBrush = new ImageBrush(b);
                    imgBrush.Stretch = Stretch.UniformToFill;
                }
                catch (Exception ex) { Log("bg image: " + ex.Message); }
            }
            bgImg.Background = imgBrush;
        }
        if (imgBrush != null) imgBrush.Opacity = num["imgOpacity"] / 100.0;
    }

    // cover picture: 0 = fit whole, 1 = fill (crop), 2 = stretch; drawn in the rounded frame (square preview),
    // on the label of the record, or on the CD (the front of the CD case follows the fit setting)
    static Brush CoverBrushFor(BitmapSource bmp, Stretch st)
    {
        ImageBrush b = new ImageBrush(bmp);
        b.Stretch = st;
        RenderOptions.SetBitmapScalingMode(b, BitmapScalingMode.HighQuality);
        return b;
    }

    // the cover after the chosen filter (the original stays in coverBmp, the colors of the widget are taken from it)
    BitmapSource Shown()
    {
        if (coverBmp == null) return null;
        int f = (int)num["coverFilter"];
        if (f == 0) return coverBmp;
        if (shownSrc == coverBmp && shownFilter == f && coverShown != null) return coverShown;
        coverShown = FilterBmp(coverBmp, f);
        shownSrc = coverBmp; shownFilter = f;
        return coverShown;
    }

    void ApplyCoverBrush()
    {
        BitmapSource shown = Shown();
        int fit = (int)num["coverFit"];
        Stretch fs = fit == 1 ? Stretch.UniformToFill : (fit == 2 ? Stretch.Fill : Stretch.Uniform);
        if (num["coverStyle"] == 0)
        {
            if (shown == null) coverBox.Background = null;
            else coverBox.Background = CoverBrushFor(shown, fs);
            return;
        }
        coverBox.Background = null;
        if (shown == null) { ClearDiscCover(); return; }
        vinylCover.Fill = CoverBrushFor(shown, Stretch.UniformToFill);
        vinylNote.Visibility = Visibility.Collapsed;
        cdArt.Fill = CoverBrushFor(shown, Stretch.UniformToFill);
        cdFrontImg.Background = CoverBrushFor(shown, fs);
    }

    void ClearDiscCover()
    {
        vinylCover.Fill = null;
        vinylNote.Visibility = Visibility.Visible;
        cdArt.Fill = cdPlain;
        cdFrontImg.Background = null;
    }

    // no cover (new track, nothing playing)
    void ClearCoverUi()
    {
        coverBox.Background = null;
        if (vinylCover != null) ClearDiscCover();
    }

    // ---- filters for the cover: done once when the cover is loaded, no load while the widget runs ----
    static byte ClampByte(double v) { return (byte)(v < 0 ? 0 : (v > 255 ? 255 : v)); }

    static void SharpenPx(byte[] src, byte[] dst, int w, int h)
    {
        int stride = w * 4;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * stride + x * 4;
                for (int ch = 0; ch < 3; ch++)
                {
                    int sum = 0;
                    for (int oy = -1; oy <= 1; oy++)
                    {
                        int yy = Math.Min(h - 1, Math.Max(0, y + oy));
                        for (int ox = -1; ox <= 1; ox++)
                        {
                            int xx = Math.Min(w - 1, Math.Max(0, x + ox));
                            sum += src[yy * stride + xx * 4 + ch];
                        }
                    }
                    double blur = sum / 9.0;
                    dst[i + ch] = ClampByte(src[i + ch] + 0.9 * (src[i + ch] - blur));
                }
                dst[i + 3] = src[i + 3];
            }
    }

    static BitmapSource FilterBmp(BitmapSource src, int mode)
    {
        try
        {
            BitmapSource b = src;
            if (b.PixelWidth > 1024 || b.PixelHeight > 1024)
            {
                double f = 1024.0 / Math.Max(b.PixelWidth, b.PixelHeight);
                b = new TransformedBitmap(b, new ScaleTransform(f, f));
            }
            FormatConvertedBitmap fc = new FormatConvertedBitmap(b, PixelFormats.Bgra32, null, 0);
            int w = fc.PixelWidth, h = fc.PixelHeight, stride = w * 4;
            byte[] px = new byte[stride * h];
            fc.CopyPixels(px, stride, 0);
            byte[] o = new byte[px.Length];
            if (mode == 1) SharpenPx(px, o, w, h);
            else
            {
                uint seed = 12345;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * stride + x * 4;
                        double bl = px[i], gr = px[i + 1], rd = px[i + 2];
                        double l = 0.299 * rd + 0.587 * gr + 0.114 * bl;
                        double r2 = rd, g2 = gr, b2 = bl;
                        if (mode == 2)            // vivid: more color and contrast
                        {
                            r2 = (l + (rd - l) * 1.35 - 128) * 1.08 + 128;
                            g2 = (l + (gr - l) * 1.35 - 128) * 1.08 + 128;
                            b2 = (l + (bl - l) * 1.35 - 128) * 1.08 + 128;
                        }
                        else if (mode == 3)       // black and white
                        {
                            double v = (l - 128) * 1.06 + 128;
                            r2 = v; g2 = v; b2 = v;
                        }
                        else if (mode == 4)       // sepia
                        {
                            r2 = 0.393 * rd + 0.769 * gr + 0.189 * bl;
                            g2 = 0.349 * rd + 0.686 * gr + 0.168 * bl;
                            b2 = 0.272 * rd + 0.534 * gr + 0.131 * bl;
                        }
                        else if (mode == 5)       // warm
                        {
                            r2 = rd * 1.07 + 5; g2 = gr * 1.01; b2 = bl * 0.88;
                        }
                        else if (mode == 6)       // cool
                        {
                            r2 = rd * 0.90; g2 = gr; b2 = bl * 1.08 + 5;
                        }
                        else if (mode == 7)       // vintage: faded colors, lifted blacks, dark corners, a little grain
                        {
                            r2 = l + (rd - l) * 0.7; g2 = l + (gr - l) * 0.7; b2 = l + (bl - l) * 0.7;
                            r2 = 16 + r2 * 0.9 + 8; g2 = 16 + g2 * 0.9; b2 = 16 + b2 * 0.9 - 6;
                            double dx = (x - w / 2.0) / (w / 2.0), dy = (y - h / 2.0) / (h / 2.0);
                            double d = Math.Sqrt(dx * dx + dy * dy);
                            double t = Math.Max(0, Math.Min(1, (d - 0.55) / 0.7));
                            double vg = 1 - 0.5 * t * t * (3 - 2 * t);
                            seed = seed * 1664525u + 1013904223u;
                            double nz = (((seed >> 24) & 255) - 128) * 0.05;
                            r2 = r2 * vg + nz; g2 = g2 * vg + nz; b2 = b2 * vg + nz;
                        }
                        o[i] = ClampByte(b2); o[i + 1] = ClampByte(g2); o[i + 2] = ClampByte(r2); o[i + 3] = px[i + 3];
                    }
            }
            BitmapSource res = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, o, stride);
            res.Freeze();
            return res;
        }
        catch { return src; }
    }

    const double DiscS = 200, DiscC = 100;   // the discs are drawn in a 200 x 200 square and scaled

    // small "Compact Disc Digital Audio" logo for the CD (white and a dark copy under it for light covers)
    const string CdLogoW = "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";
    const string CdLogoD = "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";

    static BitmapImage B64Img(string b64)
    {
        BitmapImage b = new BitmapImage();
        b.BeginInit();
        b.CacheOption = BitmapCacheOption.OnLoad;
        b.StreamSource = new MemoryStream(Convert.FromBase64String(b64));
        b.EndInit();
        b.Freeze();
        return b;
    }

    static System.Windows.Shapes.Ellipse VEll(double d, double cx, double cy)
    {
        System.Windows.Shapes.Ellipse e = new System.Windows.Shapes.Ellipse();
        e.Width = d; e.Height = d;
        Canvas.SetLeft(e, cx - d / 2); Canvas.SetTop(e, cy - d / 2);
        return e;
    }

    // a flat ring: outer radius ro, hole radius ri (the hole is really empty)
    static Geometry DiscGeo(double ro, double ri)
    {
        return new CombinedGeometry(GeometryCombineMode.Exclude,
            new EllipseGeometry(new Point(DiscC, DiscC), ro, ro),
            new EllipseGeometry(new Point(DiscC, DiscC), ri, ri));
    }

    // two soft light streaks across the disc
    static LinearGradientBrush SheenBrush(byte a)
    {
        LinearGradientBrush sb = new LinearGradientBrush();
        sb.StartPoint = new Point(0, 0); sb.EndPoint = new Point(1, 1);
        sb.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.26));
        sb.GradientStops.Add(new GradientStop(Color.FromArgb(a, 255, 255, 255), 0.34));
        sb.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.42));
        sb.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.58));
        sb.GradientStops.Add(new GradientStop(Color.FromArgb(a, 255, 255, 255), 0.66));
        sb.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.74));
        return sb;
    }

    // ---- tonearm of the record player: one merged shape (translucent fill, thin solid outline) in the disc's 200 x 200 units ----
    const double ArmX = 188, ArmY = 20;

    void BuildArm()
    {
        double cs = Math.Cos(12 * Math.PI / 180), sn = Math.Sin(12 * Math.PI / 180);
        EllipseGeometry pivot = new EllipseGeometry(new Point(0, 0), 8, 8);
        RectangleGeometry cw = new RectangleGeometry(new Rect(-15, -4.5, 11, 9), 2.5, 2.5);
        RectangleGeometry t1 = new RectangleGeometry(new Rect(0, -2.5, 86, 5), 2.5, 2.5);
        RectangleGeometry t2 = new RectangleGeometry(new Rect(86, -2.5, 28, 5), 2.5, 2.5);
        t2.Transform = new RotateTransform(12, 86, 0);
        Point e = new Point(86 + 28 * cs, 28 * sn);
        RectangleGeometry hs = new RectangleGeometry(new Rect(e.X - 3, e.Y - 4.5, 17, 9), 2, 2);
        hs.Transform = new RotateTransform(12, e.X, e.Y);
        Geometry g = new CombinedGeometry(GeometryCombineMode.Union,
            new CombinedGeometry(GeometryCombineMode.Union, new CombinedGeometry(GeometryCombineMode.Union, pivot, cw), t1),
            new CombinedGeometry(GeometryCombineMode.Union, t2, hs));
        arm = new System.Windows.Shapes.Path();
        arm.Data = g;
        arm.StrokeThickness = 1;
        arm.StrokeLineJoin = PenLineJoin.Round;
        arm.IsHitTestVisible = false;
        armRot = new RotateTransform(0);
        TransformGroup tg = new TransformGroup();
        tg.Children.Add(armRot);
        tg.Children.Add(new TranslateTransform(ArmX, ArmY));
        arm.RenderTransform = tg;
        armLayer = new Canvas();
        armLayer.Width = DiscS; armLayer.Height = DiscS;
        armLayer.IsHitTestVisible = false;
        armLayer.Opacity = 0;
        armLayer.Children.Add(arm);
        // the needle tip in the arm's own coordinates: just in front of the headshell
        armTip = new Point(e.X + 12 * cs - 2 * sn, e.Y + 12 * sn + 2 * cs);
        armStart = SolveArm(90);      // outer groove
        armEnd = SolveArm(52);        // innermost groove
        armPark = 84;                 // resting beside the record
        armLast = armPark;
    }

    double ArmTipDist(double deg)
    {
        double a = deg * Math.PI / 180;
        double x = ArmX + armTip.X * Math.Cos(a) - armTip.Y * Math.Sin(a) - DiscC;
        double y = ArmY + armTip.X * Math.Sin(a) + armTip.Y * Math.Cos(a) - DiscC;
        return Math.Sqrt(x * x + y * y);
    }

    // the angle at which the needle is r units from the center of the record (the distance falls while the arm swings in)
    double SolveArm(double r)
    {
        double lo = 80, hi = 130;
        for (int i = 0; i < 40; i++)
        {
            double mid = (lo + hi) / 2;
            if (ArmTipDist(mid) > r) lo = mid; else hi = mid;
        }
        return (lo + hi) / 2;
    }

    // same color as the widget, same transparency (but never too faint), thin solid outline of the same color
    void ApplyArmBrush()
    {
        if (arm == null) return;
        Color c = CurrentBg();
        byte a = (byte)Math.Max(130, Math.Round(255 * num["opacity"] / 100));
        SolidColorBrush f = new SolidColorBrush(Color.FromArgb(a, c.R, c.G, c.B));
        f.Freeze();
        SolidColorBrush st = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B));
        st.Freeze();
        arm.Fill = f; arm.Stroke = st;
    }

    // playing: the needle follows the progress of the track; paused: the arm rests beside the record; a new track: it swings back
    void UpdateArm()
    {
        if (arm == null || (int)num["coverStyle"] != 1) return;
        bool playing = playState == "playing";
        double target = playing ? armStart + (trackFrac < 0 ? 0 : trackFrac) * (armEnd - armStart) : armPark;
        string key = playing ? "p" : "r";
        bool jump = key != armKey || Math.Abs(target - armLast) > 4;
        armKey = key; armLast = target;
        DoubleAnimation a = new DoubleAnimation(target, TimeSpan.FromMilliseconds(jump ? 1300 : 1100));
        if (jump)
        {
            CubicEase ce = new CubicEase();
            ce.EasingMode = EasingMode.EaseInOut;
            a.EasingFunction = ce;
        }
        armRot.BeginAnimation(RotateTransform.AngleProperty, a);
    }

    // builds both disc looks and the layer they live in
    void BuildVinyl()
    {
        const double S = DiscS, C = DiscC, LD = 80;

        // ---- vinyl record: black disc with fine grooves, the cover is the round label in the middle ----
        Canvas spin = new Canvas();
        spin.Width = S; spin.Height = S;
        spin.RenderTransformOrigin = new Point(0.5, 0.5);
        vinylRot = new RotateTransform(0);
        spin.RenderTransform = vinylRot;

        System.Windows.Shapes.Ellipse disc = VEll(S, C, C);
        RadialGradientBrush db = new RadialGradientBrush();
        db.GradientStops.Add(new GradientStop(Color.FromRgb(30, 30, 30), 0.0));
        db.GradientStops.Add(new GradientStop(Color.FromRgb(11, 11, 11), 1.0));
        disc.Fill = db;
        spin.Children.Add(disc);
        System.Windows.Shapes.Ellipse rim = VEll(S - 2, C, C);
        rim.Stroke = new SolidColorBrush(Color.FromArgb(55, 255, 255, 255));
        rim.StrokeThickness = 1;
        spin.Children.Add(rim);
        for (int i = 0; i < 16; i++)
        {
            double r = 93 - i * 3.0;
            System.Windows.Shapes.Ellipse g = VEll(2 * r, C, C);
            g.Stroke = new SolidColorBrush(Color.FromArgb((byte)(i % 4 == 0 ? 34 : 14), 255, 255, 255));
            g.StrokeThickness = 0.7;
            spin.Children.Add(g);
        }

        System.Windows.Shapes.Ellipse lb = VEll(LD, C, C);
        lb.Fill = new SolidColorBrush(Color.FromRgb(43, 43, 43));
        spin.Children.Add(lb);
        vinylNote = new TextBlock();
        vinylNote.Text = "\u266A";
        vinylNote.FontFamily = new System.Windows.Media.FontFamily("Segoe UI Symbol");
        vinylNote.FontSize = 38; vinylNote.Foreground = Brushes.White; vinylNote.Opacity = 0.45;
        vinylNote.Width = LD; vinylNote.TextAlignment = TextAlignment.Center;
        Canvas.SetLeft(vinylNote, C - LD / 2); Canvas.SetTop(vinylNote, C - 28);
        spin.Children.Add(vinylNote);
        vinylCover = VEll(LD, C, C);
        spin.Children.Add(vinylCover);
        System.Windows.Shapes.Ellipse lr = VEll(LD, C, C);
        lr.Stroke = new SolidColorBrush(Color.FromArgb(90, 0, 0, 0));
        lr.StrokeThickness = 1.2;
        spin.Children.Add(lr);
        System.Windows.Shapes.Ellipse hole = VEll(8, C, C);
        hole.Fill = new SolidColorBrush(Color.FromRgb(6, 6, 6));
        hole.Stroke = new SolidColorBrush(Color.FromArgb(110, 255, 255, 255));
        hole.StrokeThickness = 0.8;
        spin.Children.Add(hole);

        System.Windows.Shapes.Ellipse sheen = VEll(S, C, C);
        sheen.Fill = SheenBrush(34);
        Canvas sheenLayer = new Canvas();
        sheenLayer.Width = S; sheenLayer.Height = S;
        sheenLayer.Children.Add(sheen);

        vinylHost = new Grid();
        vinylHost.Width = S; vinylHost.Height = S;
        vinylHost.IsHitTestVisible = false;
        vinylHost.RenderTransform = vinylScale;
        vinylHost.Children.Add(spin);
        vinylHost.Children.Add(sheenLayer);
        BuildArm();
        vinylHost.Children.Add(armLayer);
        vinylHost.Visibility = Visibility.Collapsed;

        // ---- CD: the cover covers the whole disc, a clear ring and a real hole in the middle; the CD case stands in front ----
        cdPlain = new LinearGradientBrush(Color.FromRgb(150, 155, 165), Color.FromRgb(58, 62, 72), 45);
        Canvas cspin = new Canvas();
        cspin.Width = S; cspin.Height = S;
        cspin.RenderTransformOrigin = new Point(0.5, 0.5);
        cdRot = new RotateTransform(0);
        cspin.RenderTransform = cdRot;
        // everything printed on the disc sits on its face, which can be turned over (side B)
        Canvas cface = new Canvas();
        cface.Width = S; cface.Height = S;
        cface.RenderTransformOrigin = new Point(0.5, 0.5);
        cface.RenderTransform = cdFlip;
        cdArt = new System.Windows.Shapes.Path();
        cdArt.Data = DiscGeo(100, 12);
        cdArt.Fill = cdPlain;
        cface.Children.Add(cdArt);
        System.Windows.Shapes.Path hub = new System.Windows.Shapes.Path();
        hub.Data = DiscGeo(29, 12);
        hub.Fill = new SolidColorBrush(Color.FromArgb(72, 255, 255, 255));
        hub.Stroke = new SolidColorBrush(Color.FromArgb(120, 255, 255, 255));
        hub.StrokeThickness = 0.9;
        cface.Children.Add(hub);
        double lgW = 36, lgH = lgW / 1.6386;
        System.Windows.Controls.Image lgD = new System.Windows.Controls.Image();
        lgD.Source = B64Img(CdLogoD); lgD.Width = lgW; lgD.Height = lgH; lgD.Opacity = 0.5;
        RenderOptions.SetBitmapScalingMode(lgD, BitmapScalingMode.HighQuality);
        Canvas.SetLeft(lgD, C + 37.8); Canvas.SetTop(lgD, C - lgH / 2 + 0.8);
        System.Windows.Controls.Image lgWt = new System.Windows.Controls.Image();
        lgWt.Source = B64Img(CdLogoW); lgWt.Width = lgW; lgWt.Height = lgH; lgWt.Opacity = 0.92;
        RenderOptions.SetBitmapScalingMode(lgWt, BitmapScalingMode.HighQuality);
        Canvas.SetLeft(lgWt, C + 37); Canvas.SetTop(lgWt, C - lgH / 2);
        cface.Children.Add(lgD); cface.Children.Add(lgWt);
        cspin.Children.Add(cface);

        // these stay in place while the disc turns: gloss, a soft shadow of the case, a thin bright rim
        System.Windows.Shapes.Path gloss = new System.Windows.Shapes.Path();
        gloss.Data = DiscGeo(100, 12);
        gloss.Fill = SheenBrush(40);
        System.Windows.Shapes.Path shade = new System.Windows.Shapes.Path();
        shade.Data = new CombinedGeometry(GeometryCombineMode.Intersect, new RectangleGeometry(new Rect(C, 0, 16, S)), DiscGeo(100, 12));
        LinearGradientBrush shb = new LinearGradientBrush();
        shb.StartPoint = new Point(0, 0); shb.EndPoint = new Point(1, 0);
        shb.GradientStops.Add(new GradientStop(Color.FromArgb(140, 0, 0, 0), 0.0));
        shb.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 1.0));
        shade.Fill = shb;
        System.Windows.Shapes.Ellipse crim = VEll(S - 1.2, C, C);
        crim.Stroke = new SolidColorBrush(Color.FromArgb(80, 255, 255, 255));
        crim.StrokeThickness = 1.2;
        Canvas over = new Canvas();
        over.Width = S; over.Height = S;
        over.Children.Add(gloss); over.Children.Add(shade); over.Children.Add(crim);

        cdHost = new Grid();
        cdHost.Width = S; cdHost.Height = S;
        cdHost.IsHitTestVisible = false;
        cdHost.RenderTransform = cdScale;
        cdHost.Children.Add(cspin);
        cdHost.Children.Add(over);
        cdHost.Visibility = Visibility.Collapsed;

        // the CD case: clear plastic edge, hinge strip on the left, the cover inside, glare across
        cdFront = new Grid();
        cdFront.IsHitTestVisible = false;
        Border cbase = new Border();
        cbase.CornerRadius = new CornerRadius(4);
        cbase.Background = new SolidColorBrush(Color.FromRgb(22, 22, 24));
        cbase.BorderBrush = new SolidColorBrush(Color.FromArgb(120, 255, 255, 255));
        cbase.BorderThickness = new Thickness(1.2);
        cdSpine = new Border();
        cdSpine.HorizontalAlignment = HorizontalAlignment.Left;
        cdSpine.CornerRadius = new CornerRadius(4, 0, 0, 4);
        LinearGradientBrush spb = new LinearGradientBrush();
        spb.StartPoint = new Point(0, 0); spb.EndPoint = new Point(1, 0);
        spb.GradientStops.Add(new GradientStop(Color.FromRgb(10, 10, 12), 0.0));
        spb.GradientStops.Add(new GradientStop(Color.FromRgb(42, 42, 46), 1.0));
        cdSpine.Background = spb;
        cdSpineLine = new Border();
        cdSpineLine.Width = 1; cdSpineLine.HorizontalAlignment = HorizontalAlignment.Left;
        cdSpineLine.Background = new SolidColorBrush(Color.FromArgb(80, 255, 255, 255));
        cdNotchT = new Border();
        cdNotchT.HorizontalAlignment = HorizontalAlignment.Left; cdNotchT.VerticalAlignment = VerticalAlignment.Top;
        cdNotchT.CornerRadius = new CornerRadius(1.5);
        cdNotchT.Background = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255));
        cdNotchB = new Border();
        cdNotchB.HorizontalAlignment = HorizontalAlignment.Left; cdNotchB.VerticalAlignment = VerticalAlignment.Bottom;
        cdNotchB.CornerRadius = new CornerRadius(1.5);
        cdNotchB.Background = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255));
        cdFrontImg = new Border();
        cdFrontImg.CornerRadius = new CornerRadius(2);
        Border cgloss = new Border();
        cgloss.CornerRadius = new CornerRadius(4);
        cgloss.IsHitTestVisible = false;
        LinearGradientBrush glb = new LinearGradientBrush();
        glb.StartPoint = new Point(0, 0); glb.EndPoint = new Point(1, 1);
        glb.GradientStops.Add(new GradientStop(Color.FromArgb(95, 255, 255, 255), 0.0));
        glb.GradientStops.Add(new GradientStop(Color.FromArgb(32, 255, 255, 255), 0.22));
        glb.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.42));
        glb.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.64));
        glb.GradientStops.Add(new GradientStop(Color.FromArgb(26, 255, 255, 255), 0.80));
        glb.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1.0));
        cgloss.Background = glb;
        Border cedge = new Border();
        cedge.CornerRadius = new CornerRadius(4);
        cedge.BorderThickness = new Thickness(1);
        cedge.BorderBrush = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255));
        cedge.IsHitTestVisible = false;
        cdFront.Children.Add(cbase); cdFront.Children.Add(cdSpine); cdFront.Children.Add(cdSpineLine);
        cdFront.Children.Add(cdNotchT); cdFront.Children.Add(cdNotchB);
        cdFront.Children.Add(cdFrontImg); cdFront.Children.Add(cgloss); cdFront.Children.Add(cedge);
        cdFront.Visibility = Visibility.Collapsed;

        discLayer = new Canvas();
        discLayer.ClipToBounds = true;
        discLayer.IsHitTestVisible = false;
        discLayer.Children.Add(vinylHost);
        discLayer.Children.Add(cdHost);
        discLayer.Children.Add(cdFront);
        discLayer.SizeChanged += delegate { LayoutDisc(); };
        coverBox.SnapsToDevicePixels = true;
    }

    // sizes and places the disc inside the preview area. The disc never gets smaller than it is at a 350 x 350 widget (about 148):
    // when the area is lower than that the top and bottom of the disc are simply cut off. It is never wider than the widget.
    void LayoutDisc()
    {
        int st = (int)num["coverStyle"];
        if (st == 0 || discLayer == null) return;
        double W = discLayer.ActualWidth, H = discLayer.ActualHeight;
        if (W < 10 || H < 10) return;
        const double MinD = 148;
        if (st == 1)
        {
            double D = Math.Max(20, Math.Min(W - 4, Math.Max(H - 4, MinD)));
            double k = D / DiscS;
            vinylScale.ScaleX = k; vinylScale.ScaleY = k;
            Canvas.SetLeft(vinylHost, (W - D) / 2); Canvas.SetTop(vinylHost, (H - D) / 2);
        }
        else
        {
            // the case sq x sq, the disc (0.92 sq) behind it with its center on the right edge of the case
            double sq = Math.Max(20, Math.Min((W - 4) / 1.46, Math.Max(H - 2, MinD)));
            double d = 0.92 * sq;
            double left = (W - (sq + d / 2)) / 2;
            cdFront.Width = sq; cdFront.Height = sq;
            Canvas.SetLeft(cdFront, left); Canvas.SetTop(cdFront, (H - sq) / 2);
            double spw = 0.1 * sq;
            cdSpine.Width = spw;
            cdSpineLine.Margin = new Thickness(spw, 4, 0, 4);
            cdNotchT.Width = spw * 0.5; cdNotchT.Height = 0.05 * sq; cdNotchT.Margin = new Thickness(spw * 0.25, 0.1 * sq, 0, 0);
            cdNotchB.Width = spw * 0.5; cdNotchB.Height = 0.05 * sq; cdNotchB.Margin = new Thickness(spw * 0.25, 0, 0, 0.1 * sq);
            cdFrontImg.Margin = new Thickness(spw + 1, 0.035 * sq, 0.035 * sq, 0.035 * sq);
            double k = d / DiscS;
            cdScale.ScaleX = k; cdScale.ScaleY = k;
            Canvas.SetLeft(cdHost, left + sq - d / 2); Canvas.SetTop(cdHost, (H - d) / 2);
        }
    }

    // square preview, vinyl record or CD
    void ApplyCoverStyle()
    {
        int st = (int)num["coverStyle"];
        if (st == appliedStyle) return;
        appliedStyle = st;
        if (st == 0) { coverBox.Child = null; SetSpin(false); }
        else
        {
            coverBox.Child = discLayer;
            vinylHost.Visibility = st == 1 ? Visibility.Visible : Visibility.Collapsed;
            cdHost.Visibility = st == 2 ? Visibility.Visible : Visibility.Collapsed;
            cdFront.Visibility = st == 2 ? Visibility.Visible : Visibility.Collapsed;
            LayoutDisc();
            if (st == 1)
            {
                // the tonearm appears slowly and rests beside the record until the music plays
                armRot.BeginAnimation(RotateTransform.AngleProperty, null);
                armRot.Angle = armPark; armLast = armPark; armKey = "";
                armLayer.BeginAnimation(UIElement.OpacityProperty, null);
                armLayer.Opacity = 0;
                Fade(armLayer, 1, 900);
                UpdateArm();
            }
        }
        ApplyCoverBrush();
        UpdateUiButtons();
    }

    // the disc turns only while music plays; the clock is paused (not stopped) so it goes on from the same angle
    void SetSpin(bool on)
    {
        if (on == vinylSpinning) return;
        vinylSpinning = on;
        if (on)
        {
            if (vinylClock == null)
            {
                DoubleAnimation a = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(4));
                a.RepeatBehavior = RepeatBehavior.Forever;
                vinylClock = a.CreateClock();
                vinylRot.ApplyAnimationClock(RotateTransform.AngleProperty, vinylClock);
                cdRot.ApplyAnimationClock(RotateTransform.AngleProperty, vinylClock);
            }
            else vinylClock.Controller.Resume();
        }
        else if (vinylClock != null) vinylClock.Controller.Pause();
    }

    // like the equalizer: it moves only when it is switched on, music plays and the widget can be seen
    void VinylTick()
    {
        bool want = num["coverStyle"] != 0 && playState == "playing" && Desk.VisibleOnScreen(hwnd);
        SetSpin(want);
    }

    // rounded slider look (colors come from the slider's Foreground = fill and Background = track)
    void StyleSlider(Slider s, bool vertical)
    {
        if (sliderRes == null) return;
        s.Style = (Style)sliderRes[vertical ? "RoundSliderV" : "RoundSliderH"];
    }

    // places every button (and its edit frame) on the canvas
    void ApplyLayout()
    {
        double wc = num["w"] - 34, hc = num["h"] - 34;
        for (int i = 0; i < BtnKeys.Length; i++)
        {
            string k = BtnKeys[i];
            Button b = btnMap[k];
            double w = num[k + "W"], h = num[k + "H"];
            double x = Math.Max(0, Math.Min(num[k + "X"], wc - w));
            double yb = Math.Max(0, Math.Min(num[k + "Y"], hc - h));
            num[k + "X"] = x; num[k + "Y"] = yb;
            b.Width = w; b.Height = h;
            b.FontSize = Math.Max(9, Math.Min(w, h) * 0.42);
            Grid f = frames[k];
            f.Width = w; f.Height = h;
            double top = hc - yb - h;
            if (!simOn || k == dragKey || lastHc < 0) { sx[i] = x; st[i] = top; vx[i] = 0; vt[i] = 0; }
            else if (hc != lastHc) st[i] += hc - lastHc;
        }
        lastHc = hc;
        ShowPos();
    }

    void ShowPos()
    {
        for (int i = 0; i < BtnKeys.Length; i++)
        {
            string k = BtnKeys[i];
            Canvas.SetLeft(btnMap[k], sx[i]); Canvas.SetTop(btnMap[k], st[i]);
            Canvas.SetLeft(frames[k], sx[i]); Canvas.SetTop(frames[k], st[i]);
        }
    }

    ScaleTransform GetScale(Button b)
    {
        ScaleTransform sc = b.RenderTransform as ScaleTransform;
        if (sc == null) { sc = new ScaleTransform(1, 1); b.RenderTransform = sc; b.RenderTransformOrigin = new Point(0.5, 0.5); }
        return sc;
    }

    void StartSim()
    {
        if (simOn) return;
        simOn = true; calmFrames = 0; simTick = Environment.TickCount64;
        CompositionTarget.Rendering += OnSimFrame;
    }

    void StopSim()
    {
        if (!simOn) return;
        simOn = false;
        CompositionTarget.Rendering -= OnSimFrame;
        foreach (string k in BtnKeys) { ScaleTransform sc = GetScale(btnMap[k]); sc.ScaleX = 1; sc.ScaleY = 1; }
    }

    // the drag is over and everything has calmed down: the places the others ended up in become their places
    void FinishSettle()
    {
        double wc = num["w"] - 34, hc = num["h"] - 34;
        for (int i = 0; i < BtnKeys.Length; i++)
        {
            string k = BtnKeys[i];
            if (k == dragKey) continue;
            double w = num[k + "W"], h = num[k + "H"];
            num[k + "X"] = Math.Max(0, Math.Min(sx[i], wc - w));
            num[k + "Y"] = Math.Max(0, Math.Min(hc - st[i] - h, hc - h));
        }
        dragKey = ""; settling = false;
        StopSim();
        ApplyLayout();
    }

    // one frame of the button physics: every button is pulled to its own place by a spring,
    // overlaps are resolved by sliding along the shorter way out (or around when a wall is in the way)
    void OnSimFrame(object sender, EventArgs e)
    {
        long now = Environment.TickCount64;
        double dt = Math.Min(0.033, Math.Max(0.001, (now - simTick) / 1000.0));
        simTick = now;
        int n = BtnKeys.Length;
        double wc = num["w"] - 34, hc = num["h"] - 34;
        bool jelly = num["jelly"] == 1;
        double kS = jelly ? 300 : 260;
        double cD = jelly ? 2 * 0.38 * Math.Sqrt(kS) : 2 * Math.Sqrt(kS);
        double[] W = new double[n], H = new double[n];
        int di = -1;
        for (int i = 0; i < n; i++)
        {
            W[i] = num[BtnKeys[i] + "W"]; H[i] = num[BtnKeys[i] + "H"];
            if (BtnKeys[i] == dragKey) di = i;
        }
        double sdt = dt / 2;
        for (int sub = 0; sub < 2; sub++)
        {
            for (int i = 0; i < n; i++)
            {
                string k = BtnKeys[i];
                double hx = num[k + "X"], ht = hc - num[k + "Y"] - H[i];
                if (i == di) { sx[i] = hx; st[i] = ht; vx[i] = 0; vt[i] = 0; continue; }
                vx[i] += (kS * (hx - sx[i]) - cD * vx[i]) * sdt;
                vt[i] += (kS * (ht - st[i]) - cD * vt[i]) * sdt;
                sx[i] += vx[i] * sdt; st[i] += vt[i] * sdt;
                double mx = Math.Max(0, wc - W[i]), mt = Math.Max(0, hc - H[i]);
                if (sx[i] < 0) { sx[i] = 0; vx[i] = 0; } else if (sx[i] > mx) { sx[i] = mx; vx[i] = 0; }
                if (st[i] < 0) { st[i] = 0; vt[i] = 0; } else if (st[i] > mt) { st[i] = mt; vt[i] = 0; }
            }
            SolveOverlaps(n, di, W, H, wc, hc);
        }

        double fast = 0;
        for (int i = 0; i < n; i++)
        {
            if (i == di) continue;
            double ax = Math.Abs(vx[i]), ay = Math.Abs(vt[i]);
            fast = Math.Max(fast, Math.Sqrt(ax * ax + ay * ay));
            ScaleTransform sc = GetScale(btnMap[BtnKeys[i]]);
            if (jelly)
            {
                double sp = Math.Min(0.2, Math.Sqrt(ax * ax + ay * ay) / 1500.0);
                double mix = (ax - ay) / (ax + ay + 1e-6);
                sc.ScaleX = 1 + sp * mix; sc.ScaleY = 1 - sp * mix * 0.8;
            }
            else { sc.ScaleX = 1; sc.ScaleY = 1; }
        }
        ShowPos();

        if (settling)
        {
            calmFrames = fast < 3 ? calmFrames + 1 : 0;
            if (calmFrames > 6) FinishSettle();
        }
    }

    // moves a toward +sgn and b toward -sgn along one axis; a body with share 0 never moves.
    // The share a blocked body cannot take (wall) goes to the other one. Returns the overlap that is left.
    static double PushAxis(double[] P, double[] S, double lim, int a, int b, double sgn, double amt, double sa, double sb, out double na, out double nb)
    {
        double ma = amt * sa, mb = amt * sb;
        na = P[a]; nb = P[b];
        if (sa > 0) na = Math.Max(0, Math.Min(lim - S[a], P[a] + sgn * ma));
        double carry = ma - (na - P[a]) * sgn;
        if (sb > 0) nb = Math.Max(0, Math.Min(lim - S[b], P[b] - sgn * (mb + carry)));
        double left = mb + carry - (P[b] - nb) * sgn;
        if (left > 0.001 && sa > 0)
        {
            double n2 = Math.Max(0, Math.Min(lim - S[a], na + sgn * left));
            left -= (n2 - na) * sgn; na = n2;
        }
        return Math.Max(0, left);
    }

    void SolveOverlaps(int n, int di, double[] W, double[] H, double wc, double hc)
    {
        const double step = 8;
        for (int pass = 0; pass < 6; pass++)
        {
            bool any = false;
            for (int a = 0; a < n; a++)
            {
                for (int b = a + 1; b < n; b++)
                {
                    double ox = Math.Min(sx[a] + W[a], sx[b] + W[b]) - Math.Max(sx[a], sx[b]) + Gap;
                    double oy = Math.Min(st[a] + H[a], st[b] + H[b]) - Math.Max(st[a], st[b]) + Gap;
                    if (ox <= 0.5 || oy <= 0.5) continue;
                    double sa = a == di ? 0 : (b == di ? 1 : 0.5);
                    double sb = b == di ? 0 : (a == di ? 1 : 0.5);
                    double sgx = (sx[a] + W[a] / 2) >= (sx[b] + W[b] / 2) ? 1 : -1;
                    double sgy = (st[a] + H[a] / 2) >= (st[b] + H[b] / 2) ? 1 : -1;
                    double nax, nbx, nay, nby;
                    double rx = PushAxis(sx, W, wc, a, b, sgx, Math.Min(ox, step), sa, sb, out nax, out nbx);
                    double ry = PushAxis(st, H, hc, a, b, sgy, Math.Min(oy, step), sa, sb, out nay, out nby);
                    bool preferX = ox < oy;
                    double rp = preferX ? rx : ry, ro = preferX ? ry : rx;
                    bool useX;
                    if (rp <= 0.5) useX = preferX; else if (ro <= 0.5) useX = !preferX; else useX = rx <= ry;
                    if (useX)
                    {
                        sx[a] = nax; sx[b] = nbx;
                        if (vx[a] * sgx < 0) vx[a] = 0;
                        if (vx[b] * -sgx < 0) vx[b] = 0;
                    }
                    else
                    {
                        st[a] = nay; st[b] = nby;
                        if (vt[a] * sgy < 0) vt[a] = 0;
                        if (vt[b] * -sgy < 0) vt[b] = 0;
                    }
                    any = true;
                }
            }
            if (!any) break;
        }
    }

    // luminance based text color so text stays readable on light backgrounds
    static Brush ReadableOn(Color c)
    {
        double lum = 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;
        return lum > 150 ? new SolidColorBrush(Color.FromRgb(30, 30, 30)) : Brushes.White;
    }

    Color CurrentBg()
    {
        Color c;
        if (!TryColor(str["bg"], out c)) c = Color.FromRgb(30, 30, 30);
        if (num["bgAuto"] == 1 && coverCol.HasValue)
        {
            Color cv = coverCol.Value;
            c = Color.FromRgb((byte)(cv.R * 0.45), (byte)(cv.G * 0.45), (byte)(cv.B * 0.45));
        }
        return c;
    }

    Color CurrentBtn()
    {
        Color c;
        if (!TryColor(str["btn"], out c)) c = Color.FromRgb(58, 58, 58);
        if (num["btnAuto"] == 1 && coverCol.HasValue)
        {
            Color cv = coverCol.Value;
            double mx = Math.Max(1.0, Math.Max((double)cv.R, Math.Max((double)cv.G, (double)cv.B)));
            double nf = 220.0 / mx;
            c = Color.FromRgb((byte)Math.Min(255, cv.R * nf), (byte)Math.Min(255, cv.G * nf), (byte)Math.Min(255, cv.B * nf));
        }
        return c;
    }

    void Apply()
    {
        Rect wa0 = SystemParameters.WorkArea;   // the widget never gets bigger than the screen
        if (num["w"] > wa0.Width - 4) num["w"] = Math.Max(200, Math.Floor(wa0.Width - 4));
        if (num["h"] > wa0.Height - 4) num["h"] = Math.Max(160, Math.Floor(wa0.Height - 4));
        if (lastW > 0 && num["w"] != lastW) ShiftButtonsX((num["w"] - lastW) / 2);
        lastW = num["w"];
        double nwd = num["w"] + PadL + PadR;
        if (win.Width != nwd) win.Width = nwd;
        double nht = num["h"] + PadT;
        if (win.Height != nht) win.Height = nht;
        pw = (int)(win.Width * scale);
        ph = (int)(win.Height * scale);

        CornerRadius cr = new CornerRadius(num["radius"]);
        root.CornerRadius = cr; bgImg.CornerRadius = cr; volPanel.CornerRadius = cr;

        Color c = CurrentBg();
        byte a = (byte)Math.Max(1, Math.Round(255 * num["opacity"] / 100));
        SolidColorBrush rb = new SolidColorBrush(Color.FromArgb(a, c.R, c.G, c.B));
        rb.Freeze();
        root.Background = rb; volPanel.Background = rb;

        int br = (int)Math.Round(num["btnRadius"]);
        SetButtonStyle(br);
        Color bc = CurrentBtn();
        SolidColorBrush bb = new SolidColorBrush(bc); bb.Freeze();
        Brush fg = (num["btnAuto"] == 1 && coverCol.HasValue) ? ReadableOn(bc) : Brushes.White;
        foreach (KeyValuePair<string, Button> kv in btnMap) { kv.Value.Background = bb; kv.Value.Foreground = fg; }
        foreach (KeyValuePair<string, Border> kv in outlines) kv.Value.CornerRadius = new CornerRadius(br);

        Color vc;
        if (!TryColor(str["vol"], out vc)) vc = Colors.White;
        SolidColorBrush vb = new SolidColorBrush(vc);
        vb.Freeze();
        vol.Foreground = vb;
        vol.Background = volTrack;
        UpdateEqBrush();
        ApplyCoverStyle();
        if ((int)num["coverFilter"] != appliedFilter) { appliedFilter = (int)num["coverFilter"]; ApplyCoverBrush(); }
        if ((int)num["coverFit"] != appliedFit) { appliedFit = (int)num["coverFit"]; ApplyCoverBrush(); }
        ApplyBgImage();
        ApplyLayout();
        ApplyUiLook();
        ThemeSettings();
        ClampPos();
        PlaceWidget();
    }

    // ---------------- edit frames (outline, 8 resize handles, mover) ----------------
    Thumb NewThumb(string tag)
    {
        Thumb t = new Thumb();
        t.Style = (Style)win.FindResource("HandleStyle");
        t.Tag = tag;
        t.DragDelta += OnHandle;
        t.DragCompleted += OnHandleDone;
        return t;
    }

    void OnHandleDone(object sender, DragCompletedEventArgs e)
    {
        if (dragKey == "") return;
        settling = true; calmFrames = 0;
        StartSim();
    }

    Thumb AddHandle(Grid g, string key, string edge, HorizontalAlignment ha, VerticalAlignment va, double w, double h, Cursor cur, Thickness mar)
    {
        Thumb t = NewThumb(key + "|" + edge);
        t.HorizontalAlignment = ha; t.VerticalAlignment = va;
        t.Width = w; t.Height = h; t.Cursor = cur; t.Margin = mar;
        t.Visibility = Visibility.Collapsed;
        g.Children.Add(t);
        return t;
    }

    void MakeFrame(string key)
    {
        Grid g = new Grid();
        g.Tag = key;
        g.Visibility = Visibility.Collapsed;
        Thumb mv = NewThumb(key + "|M");
        g.Children.Add(mv);
        Border ol = new Border();
        ol.BorderThickness = new Thickness(2);
        ol.BorderBrush = brFaint;
        ol.CornerRadius = new CornerRadius(4);
        ol.IsHitTestVisible = false;
        g.Children.Add(ol);

        double nan = double.NaN;
        List<Thumb> hs = new List<Thumb>();
        hs.Add(AddHandle(g, key, "L", HorizontalAlignment.Left, VerticalAlignment.Stretch, 8, nan, Cursors.SizeWE, new Thickness(0, 8, 0, 8)));
        hs.Add(AddHandle(g, key, "R", HorizontalAlignment.Right, VerticalAlignment.Stretch, 8, nan, Cursors.SizeWE, new Thickness(0, 8, 0, 8)));
        hs.Add(AddHandle(g, key, "T", HorizontalAlignment.Stretch, VerticalAlignment.Top, nan, 8, Cursors.SizeNS, new Thickness(8, 0, 8, 0)));
        hs.Add(AddHandle(g, key, "B", HorizontalAlignment.Stretch, VerticalAlignment.Bottom, nan, 8, Cursors.SizeNS, new Thickness(8, 0, 8, 0)));
        hs.Add(AddHandle(g, key, "TL", HorizontalAlignment.Left, VerticalAlignment.Top, 10, 10, Cursors.SizeNWSE, new Thickness(0)));
        hs.Add(AddHandle(g, key, "BR", HorizontalAlignment.Right, VerticalAlignment.Bottom, 10, 10, Cursors.SizeNWSE, new Thickness(0)));
        hs.Add(AddHandle(g, key, "TR", HorizontalAlignment.Right, VerticalAlignment.Top, 10, 10, Cursors.SizeNESW, new Thickness(0)));
        hs.Add(AddHandle(g, key, "BL", HorizontalAlignment.Left, VerticalAlignment.Bottom, 10, 10, Cursors.SizeNESW, new Thickness(0)));

        g.MouseEnter += delegate { ol.BorderBrush = brBright; };
        g.MouseLeave += delegate { ol.BorderBrush = brFaint; };
        frames[key] = g; outlines[key] = ol; movers[key] = mv; handles[key] = hs;
        frameLayer.Children.Add(g);
    }

    // ---- collisions: the button you drag never meets resistance, the others glide around it ----
    const double Gap = 4;

    // one handler for every handle: Tag is "button|edge" (L R T B TL TR BL BR, or M = move)
    void OnHandle(object sender, DragDeltaEventArgs e)
    {
        string[] tp = ((string)((Thumb)sender).Tag).Split('|');
        string k = tp[0], edge = tp[1];
        char f = edge[0], l = edge[edge.Length - 1];
        double dx = e.HorizontalChange, dy = e.VerticalChange;
        double w = num[k + "W"], h = num[k + "H"], x = num[k + "X"], yb = num[k + "Y"];

        if (edge == "M")
        {
            if (mode != "pos") return;
            x += dx; yb -= dy;
        }
        else
        {
            if (mode != "size") return;
            if (l == 'L') { x += dx; w -= dx; }
            if (l == 'R') { w += dx; }
            if (f == 'T') { h -= dy; }
            if (f == 'B') { h += dy; yb -= dy; }
            if (w < 16) { if (l == 'L') x -= (16 - w); w = 16; }
            if (h < 16) { if (f == 'B') yb += (h - 16); h = 16; }
        }

        double cubeW = num["w"], cubeH = num["h"];
        double wc = cubeW - 34, hc = cubeH - 34;
        if (edge == "M")
        {
            x = Math.Max(0, Math.Min(x, wc - w));
            yb = Math.Max(0, Math.Min(yb, hc - h));
        }
        else
        {
            if (x < 0) { w += x; x = 0; }
            if (yb < 0) { h += yb; yb = 0; }
            if (w < 16) w = 16;
            if (h < 16) h = 16;
            // the widget grows when a button is stretched past its edge
            double over = x + w - wc;
            if (over > 0) cubeW = Math.Min(700, cubeW + over);
            double up = h + yb - hc;
            if (up > 0) cubeH = Math.Min(700, cubeH + up);
        }
        double oldW = num["w"], oldH = num["h"];
        if (settling && dragKey != k) FinishSettle();
        dragKey = k; settling = false;
        num[k + "W"] = w; num[k + "H"] = h; num[k + "X"] = x; num[k + "Y"] = yb;
        num["w"] = cubeW; num["h"] = cubeH;
        lastW = cubeW;
        StartSim();
        // only the buttons are re-laid out while dragging; the whole window is touched only when the square grows
        if (cubeW != oldW || cubeH != oldH) Apply(); else ApplyLayout();
    }

    // modes are exclusive: none / size (stretch like a window) / pos (drag buttons around)
    void SetMode(string m)
    {
        mode = m;
        foreach (string k in BtnKeys)
        {
            frames[k].Visibility = (m == "size" || m == "pos") ? Visibility.Visible : Visibility.Collapsed;
            foreach (Thumb t in handles[k]) t.Visibility = m == "size" ? Visibility.Visible : Visibility.Collapsed;
            movers[k].Cursor = m == "pos" ? Cursors.SizeAll : Cursors.Arrow;
            outlines[k].BorderBrush = brFaint;
            outlines[k].Visibility = m == "size" ? Visibility.Visible : Visibility.Collapsed;
        }
        if (winFrame != null) winFrame.Visibility = m == "win" ? Visibility.Visible : Visibility.Collapsed;
        if (moveSurface != null) moveSurface.Visibility = m == "move" ? Visibility.Visible : Visibility.Collapsed;
        UpdateUiButtons();
        UpdateModeButtons();
    }

    void UpdateModeButtons()
    {
        if (tbSize != null) tbSize.Content = L(mode == "size" ? "Edit button sizes: ON" : "Edit button sizes: OFF");
        if (tbPos != null) tbPos.Content = L(mode == "pos" ? "Edit button positions: ON" : "Edit button positions: OFF");
    }

    // ---------------- wiring ----------------
    void Wire()
    {
        win.SourceInitialized += delegate { InitTray(); };
        win.SourceInitialized += delegate
        {
            hwnd = new WindowInteropHelper(win).Handle;
            scale = PresentationSource.FromVisual(win).CompositionTarget.TransformToDevice.M11;
            LoadCfg();
            UpdateTexts();
            ApplyClickThru();
            Rect wa = SystemParameters.WorkArea;
            int m = (int)(EdgeGap * scale);
            int cw = (int)(num["w"] * scale), ch = (int)(num["h"] * scale);
            int cx, cy;
            CornerPos(wa, m, cw, ch, out cx, out cy);
            if (hasXY) { cx = (int)num["x"]; cy = (int)num["y"]; }
            px = cx - (int)(PadL * scale);
            py = cy - (int)(PadT * scale);
            Desk.ToolWin(hwnd);
            Apply();
            Desk.Bottom(hwnd);
            FixAutostart();
        };

        win.StateChanged += delegate { if (win.WindowState != WindowState.Normal) win.WindowState = WindowState.Normal; };

        BuildUi();   // top bar, preview style bar, resize frame, move layer

        // volume panel fades in when the mouse is over the widget
        win.MouseEnter += delegate { if (!moving) Fade(volZone, 1, 180); };
        win.MouseLeave += delegate
        {
            if (!(moving || editingVol || vol.IsMouseCaptureWithin)) Fade(volZone, 0, 350);
        };
        vol.LostMouseCapture += delegate { if (!win.IsMouseOver && !editingVol && !moving) Fade(volZone, 0, 350); };
        vol.ValueChanged += delegate
        {
            volText.Text = ((int)vol.Value) + "%";
            if (syncing) return;
            try { TargetSet((float)(vol.Value / 100.0)); } catch (Exception ex) { Log("volume set: " + ex.Message); }
        };
        volText.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { if (e.ClickCount >= 2) StartVolEdit(); };
        volBox.KeyDown += delegate(object s, KeyEventArgs e)
        {
            if (e.Key == Key.Return) EndVolEdit(true);
            else if (e.Key == Key.Escape) EndVolEdit(false);
        };
        volBox.LostKeyboardFocus += delegate { EndVolEdit(false); };
        volZone.MouseWheel += delegate(object s, MouseWheelEventArgs e)
        {
            if (num["volWheel"] != 1) return;
            int d = e.Delta > 0 ? 1 : -1;
            vol.Value = Math.Max(0, Math.Min(100, (int)vol.Value + d));
            e.Handled = true;
        };

        muteBtn.Click += delegate
        {
            try { TargetSetMute(!TargetMute()); } catch (Exception ex) { Log("mute: " + ex.Message); }
            UpdateMuteIcon();
        };
        setBtn.Click += delegate { ShowSettings(); };
        // the old "floating widget" button: float this widget above all windows (pinned) or keep it on the desktop
        floatBtn.Click += delegate
        {
            floating = !floating;
            floatBtn.Content = floating ? "\uE840" : "\uE8A7";
            UpdateTexts();
            SettleZ();
        };
        prev.Click += async delegate { try { GlobalSystemMediaTransportControlsSession s = Sess(); if (s != null) await s.TrySkipPreviousAsync().AsTask(); } catch { } };
        play.Click += async delegate
        {
            try
            {
                playClickTick = Environment.TickCount64;
                SetPlayIcon(playState != "playing");   // react at once, the real state is read back right after
                GlobalSystemMediaTransportControlsSession s = Sess();
                if (s != null) await s.TryTogglePlayPauseAsync().AsTask();
            }
            catch { }
        };
        next.Click += async delegate { try { GlobalSystemMediaTransportControlsSession s = Sess(); if (s != null) await s.TrySkipNextAsync().AsTask(); } catch { } };

        // keeps the widget above the desktop on Win+D, under all windows otherwise
        zTimer = new DispatcherTimer();
        zTimer.Interval = TimeSpan.FromMilliseconds(150);
        zTimer.Tick += delegate
        {
            if (hwnd == IntPtr.Zero || moving || editingVol || floating) return;
            bool d = Desk.DesktopActive(hwnd, onTop);
            if (d != onTop)
            {
                Log("desktop shown: " + d + " (foreground: " + Desk.ForegroundClass() + ")");
                onTop = d;
                if (d) Desk.Top(hwnd); else Desk.Bottom(hwnd);
            }
        };
        zTimer.Start();

        // the open mixer list follows the real volumes once a second and closes when the mouse leaves the widget
        mixTimer = new DispatcherTimer();
        mixTimer.Interval = TimeSpan.FromSeconds(1);
        mixTimer.Tick += delegate { if (mixOpen) RefreshMixer(); };
        mixTimer.Start();
        win.MouseLeave += delegate { if (mixOpen && !mixList.IsMouseCaptureWithin) ToggleMixList(); };
        BuildMixToggle();
        win.Closed += delegate { StopCapture(); };

        // equalizer: decides about 3 times a second whether it should be moving
        eqTimer = new DispatcherTimer();
        eqTimer.Interval = TimeSpan.FromMilliseconds(350);
        eqTimer.Tick += delegate
        {
            eqWantedNow = EqWanted();
            if (eqWantedNow) StartEq();
            if (++eqCount % 60 == 0) Vol.ResetMeter();   // follows a changed default sound device
            VinylTick();
        };
        eqTimer.Start();

        timer = new DispatcherTimer();
        timer.Interval = TimeSpan.FromSeconds(1);
        timer.Tick += delegate { Refresh(); };
        timer.Start();

        // a light check of the play state only, so the play/pause icon follows the player quickly
        DispatcherTimer fast = new DispatcherTimer();
        fast.Interval = TimeSpan.FromMilliseconds(250);
        fast.Tick += delegate
        {
            try
            {
                GlobalSystemMediaTransportControlsSession fs = Sess();
                SyncPlayIcon(fs != null && fs.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing);
            }
            catch { }
        };
        fast.Start();
    }

    void CornerPos(Rect wa, int m, int cw, int ch, out int cx, out int cy)
    {
        switch (Corner)
        {
            case "BL": cx = (int)(wa.Left * scale) + m; cy = (int)(wa.Bottom * scale) - ch - m; break;
            case "TR": cx = (int)(wa.Right * scale) - cw - m; cy = (int)(wa.Top * scale) + m; break;
            case "TL": cx = (int)(wa.Left * scale) + m; cy = (int)(wa.Top * scale) + m; break;
            default: cx = (int)(wa.Right * scale) - cw - m; cy = (int)(wa.Bottom * scale) - ch - m; break;
        }
    }

    void MoveToCorner()
    {
        int cx, cy;
        CornerPos(SystemParameters.WorkArea, (int)(EdgeGap * scale), (int)(num["w"] * scale), (int)(num["h"] * scale), out cx, out cy);
        px = cx - (int)(PadL * scale);
        py = cy - (int)(PadT * scale);
        ClampPos();
        PlaceWidget();
        SaveCfg();
    }

    void ResetAll()
    {
        string keepLang = str["lang"];
        num = new Dictionary<string, double>(num0);
        str = new Dictionary<string, string>(str0);
        str["lang"] = keepLang;
        ResetPositions();
        lastW = num["w"];
        SetMode("none");
        Apply();
        MoveToCorner();
        if (setWin != null) { setWin.Close(); ShowSettings(); }
    }

    // ---------------- move mode: click the strip, move the mouse, click ANYWHERE to pin (Esc / right click = cancel) ----------------
    void OnMoveFrame(object s, EventArgs e)
    {
        int ox = px, oy = py;
        px = Desk.CursorX() - offX;
        py = Desk.CursorY() - offY;
        ClampPos();
        if (px != ox || py != oy) { Desk.Move(hwnd, px, py); lpx = px; lpy = py; }
    }

    // move mode: the whole widget is grabbed by holding the left button, it is dropped when the button is released
    void StartMove()
    {
        if (moving) return;
        moving = true;
        startPx = px; startPy = py;
        offX = Desk.CursorX() - px;
        offY = Desk.CursorY() - py;
        Fade(volZone, 0, 150);
        Desk.Top(hwnd);
        // follow the cursor once per rendered frame (smoother than a timer)
        CompositionTarget.Rendering += OnMoveFrame;
    }

    void EndMove(bool keep)
    {
        if (!moving) return;
        moving = false;
        CompositionTarget.Rendering -= OnMoveFrame;
        if (!keep) { px = startPx; py = startPy; }
        ClampPos();
        PlaceWidget();
        SettleZ();
        if (!win.IsMouseOver) Fade(volZone, 0, 350);
        if (keep) SaveCfg();
    }

    // ---------------- controls on the widget ----------------
    void ToggleMode(string m) { SetMode(mode == m ? "none" : m); }

    void SetStyle(int idx)
    {
        num["coverStyle"] = idx;
        Apply();
        SaveCfg();
    }

    System.Windows.Shapes.Path UiPath(string data, double thick)
    {
        System.Windows.Shapes.Path pt = new System.Windows.Shapes.Path();
        pt.Data = Geometry.Parse(data);
        pt.Stroke = Brushes.White; pt.StrokeThickness = thick;
        pt.StrokeStartLineCap = PenLineCap.Round; pt.StrokeEndLineCap = PenLineCap.Round; pt.StrokeLineJoin = PenLineJoin.Round;
        uiIcons.Add(pt);
        return pt;
    }

    System.Windows.Shapes.Ellipse Ring(Canvas c, double d, double x, double y, double th, double op)
    {
        System.Windows.Shapes.Ellipse e = new System.Windows.Shapes.Ellipse();
        e.Width = d; e.Height = d; e.Stroke = Brushes.White; e.StrokeThickness = th; e.Opacity = op;
        Canvas.SetLeft(e, x); Canvas.SetTop(e, y);
        uiIcons.Add(e);
        c.Children.Add(e);
        return e;
    }

    Border UiBtn(UIElement icon, double w)
    {
        Border b = new Border();
        b.Width = w; b.Height = 24;
        b.CornerRadius = new CornerRadius(7);
        b.BorderThickness = new Thickness(1.5);
        b.BorderBrush = Brushes.Transparent;
        b.Background = new SolidColorBrush(Color.FromArgb(225, 58, 58, 58));
        b.Cursor = Cursors.Hand;
        b.Margin = new Thickness(2, 0, 2, 0);
        b.Child = icon;
        b.MouseEnter += delegate { if (b.BorderBrush == Brushes.Transparent) b.BorderBrush = brFaint; };
        b.MouseLeave += delegate { UpdateUiButtons(); };
        uiBtns.Add(b);
        return b;
    }

    UIElement StyleIcon(int i)
    {
        Canvas c = new Canvas();
        c.Width = 18; c.Height = 18;
        if (i == 0)
        {
            System.Windows.Shapes.Rectangle r = new System.Windows.Shapes.Rectangle();
            r.Width = 11; r.Height = 11; r.RadiusX = 2; r.RadiusY = 2;
            r.Stroke = Brushes.White; r.StrokeThickness = 1.6;
            Canvas.SetLeft(r, 3.5); Canvas.SetTop(r, 3.5);
            uiIcons.Add(r);
            c.Children.Add(r);
        }
        else if (i == 1)
        {
            Ring(c, 14, 2, 2, 1.6, 1);
            Ring(c, 5, 6.5, 6.5, 1.3, 1);
        }
        else
        {
            Ring(c, 14, 2, 2, 1.6, 1);
            Ring(c, 8, 5, 5, 1, 0.55);
            Ring(c, 3.5, 7.25, 7.25, 1.2, 1);
        }
        return c;
    }

    // the icon of the resize button: a square whose corner is pulled by the resize cursor when the button is pressed
    UIElement BuildResizeIcon()
    {
        rzIcon = new Canvas();
        rzIcon.Width = 24; rzIcon.Height = 20;
        rzRect = new System.Windows.Shapes.Rectangle();
        rzRect.Width = 10; rzRect.Height = 10; rzRect.RadiusX = 2; rzRect.RadiusY = 2;
        rzRect.Stroke = Brushes.White; rzRect.StrokeThickness = 1.6;
        Canvas.SetLeft(rzRect, 4); Canvas.SetTop(rzRect, 3);
        uiIcons.Add(rzRect);
        rzIcon.Children.Add(rzRect);
        rzCur = new Canvas();
        rzCur.Width = 0; rzCur.Height = 0; rzCur.Opacity = 0; rzCur.IsHitTestVisible = false;
        string cd = "M -4,-4 L 4,4 M 4,4 L 4,0.5 M 4,4 L 0.5,4 M -4,-4 L -4,-0.5 M -4,-4 L -0.5,-4";
        System.Windows.Shapes.Path under = new System.Windows.Shapes.Path();
        under.Data = Geometry.Parse(cd);
        under.Stroke = new SolidColorBrush(Color.FromArgb(210, 0, 0, 0)); under.StrokeThickness = 3.6;
        under.StrokeStartLineCap = PenLineCap.Round; under.StrokeEndLineCap = PenLineCap.Round; under.StrokeLineJoin = PenLineJoin.Round;
        System.Windows.Shapes.Path top = new System.Windows.Shapes.Path();
        top.Data = Geometry.Parse(cd);
        top.Stroke = Brushes.White; top.StrokeThickness = 1.5;
        top.StrokeStartLineCap = PenLineCap.Round; top.StrokeEndLineCap = PenLineCap.Round; top.StrokeLineJoin = PenLineJoin.Round;
        rzCur.Children.Add(under); rzCur.Children.Add(top);
        Canvas.SetLeft(rzCur, 14); Canvas.SetTop(rzCur, 13);
        rzIcon.Children.Add(rzCur);
        return rzIcon;
    }

    static KeyTime KT(double sec) { return KeyTime.FromTimeSpan(TimeSpan.FromSeconds(sec)); }

    static DoubleAnimationUsingKeyFrames Wave(double rest, double peak)
    {
        QuadraticEase ease = new QuadraticEase();
        ease.EasingMode = EasingMode.EaseInOut;
        DoubleAnimationUsingKeyFrames k = new DoubleAnimationUsingKeyFrames();
        k.KeyFrames.Add(new LinearDoubleKeyFrame(rest, KT(0)));
        k.KeyFrames.Add(new LinearDoubleKeyFrame(rest, KT(0.35)));
        k.KeyFrames.Add(new EasingDoubleKeyFrame(peak, KT(1.05), ease));
        k.KeyFrames.Add(new LinearDoubleKeyFrame(peak, KT(1.2)));
        k.KeyFrames.Add(new EasingDoubleKeyFrame(rest, KT(1.75), ease));
        k.KeyFrames.Add(new LinearDoubleKeyFrame(rest, KT(2.0)));
        return k;
    }

    // 2 seconds: the cursor appears at the corner, pulls it out, brings it back and disappears
    void PlayResizeAnim()
    {
        if (rzRect == null) return;
        rzRect.BeginAnimation(FrameworkElement.WidthProperty, Wave(10, 16));
        rzRect.BeginAnimation(FrameworkElement.HeightProperty, Wave(10, 16));
        rzCur.BeginAnimation(Canvas.LeftProperty, Wave(14, 20));
        rzCur.BeginAnimation(Canvas.TopProperty, Wave(13, 19));
        DoubleAnimationUsingKeyFrames op = new DoubleAnimationUsingKeyFrames();
        op.KeyFrames.Add(new LinearDoubleKeyFrame(0, KT(0)));
        op.KeyFrames.Add(new LinearDoubleKeyFrame(1, KT(0.2)));
        op.KeyFrames.Add(new LinearDoubleKeyFrame(1, KT(1.75)));
        op.KeyFrames.Add(new LinearDoubleKeyFrame(0, KT(2.0)));
        rzCur.BeginAnimation(UIElement.OpacityProperty, op);
    }

    Thumb WinThumb(string e)
    {
        Thumb t = new Thumb();
        t.Style = (Style)win.FindResource("HandleStyle");
        t.Tag = e;
        bool hl = e.Contains("L"), hr = e.Contains("R"), ht = e.Contains("T"), hb = e.Contains("B");
        bool corner = e.Length == 2;
        double sz = corner ? 16 : 10;
        t.HorizontalAlignment = hl ? HorizontalAlignment.Left : (hr ? HorizontalAlignment.Right : HorizontalAlignment.Stretch);
        t.VerticalAlignment = ht ? VerticalAlignment.Top : (hb ? VerticalAlignment.Bottom : VerticalAlignment.Stretch);
        if (hl || hr) t.Width = sz;
        if (ht || hb) t.Height = sz;
        if (!corner) t.Margin = (hl || hr) ? new Thickness(0, 14, 0, 14) : new Thickness(14, 0, 14, 0);
        if (e == "L" || e == "R") t.Cursor = Cursors.SizeWE;
        else if (e == "T" || e == "B") t.Cursor = Cursors.SizeNS;
        else if (e == "TL" || e == "BR") t.Cursor = Cursors.SizeNWSE;
        else t.Cursor = Cursors.SizeNESW;
        t.DragStarted += WinDragStart;
        t.DragDelta += WinDrag;
        t.DragCompleted += WinDragDone;
        return t;
    }

    void WinDragStart(object sender, DragStartedEventArgs e)
    {
        rzEdge = (string)((Thumb)sender).Tag;
        rzCx = Desk.CursorX(); rzCy = Desk.CursorY();
        rzPx = px; rzPy = py;
        rzW = num["w"]; rzH = num["h"];
    }

    // sizes are taken from the cursor position on the screen (the window itself moves when the left or top edge is pulled)
    void WinDrag(object sender, DragDeltaEventArgs e)
    {
        if (rzEdge == "") return;
        double dx = (Desk.CursorX() - rzCx) / scale, dy = (Desk.CursorY() - rzCy) / scale;
        Rect wa = SystemParameters.WorkArea;
        double oL = PadL * scale, oT = PadT * scale;
        double maxW = Math.Min(700, wa.Width - 4), maxH = Math.Min(700, wa.Height - 4);
        double nw = rzW, nh = rzH;
        if (rzEdge.Contains("R")) { nw = rzW + dx; maxW = Math.Min(maxW, (wa.Right * scale - (rzPx + oL)) / scale); }
        if (rzEdge.Contains("L")) { nw = rzW - dx; maxW = Math.Min(maxW, rzW + ((rzPx + oL) - wa.Left * scale) / scale); }
        if (rzEdge.Contains("B")) { nh = rzH + dy; maxH = Math.Min(maxH, (wa.Bottom * scale - (rzPy + oT)) / scale); }
        if (rzEdge.Contains("T")) { nh = rzH - dy; maxH = Math.Min(maxH, rzH + ((rzPy + oT) - wa.Top * scale) / scale); }
        nw = Math.Round(Math.Max(200, Math.Min(maxW, nw)));
        nh = Math.Round(Math.Max(160, Math.Min(maxH, nh)));
        if (rzEdge.Contains("L")) px = rzPx + (int)((rzW - nw) * scale);
        if (rzEdge.Contains("T")) py = rzPy + (int)((rzH - nh) * scale);
        num["w"] = nw; num["h"] = nh;
        Apply();
    }

    void WinDragDone(object sender, DragCompletedEventArgs e)
    {
        rzEdge = "";
        SaveCfg();
    }

    void BuildUi()
    {
        Grid rg = (Grid)win.Content;

        // resize frame: white outline with 8 handles, only in resize mode
        winFrame = new Grid();
        winFrame.Margin = new Thickness(PadL, PadT, PadR, 0);
        winFrame.Visibility = Visibility.Collapsed;
        winOutline = new Border();
        winOutline.BorderThickness = new Thickness(2);
        winOutline.BorderBrush = brFaint;
        winOutline.IsHitTestVisible = false;
        winFrame.Children.Add(winOutline);
        winFrame.MouseEnter += delegate { winOutline.BorderBrush = brBright; };
        winFrame.MouseLeave += delegate { winOutline.BorderBrush = brFaint; };
        string[] edges = { "L", "R", "T", "B", "TL", "TR", "BL", "BR" };
        foreach (string e in edges) winFrame.Children.Add(WinThumb(e));
        rg.Children.Add(winFrame);

        // move mode: an invisible layer over the widget, the hand cursor, hold and drag
        moveSurface = new Border();
        moveSurface.Margin = new Thickness(PadL, PadT, PadR, 0);
        moveSurface.Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
        moveSurface.Cursor = Cursors.Hand;
        moveSurface.Visibility = Visibility.Collapsed;
        moveSurface.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs ev)
        {
            moveSurface.CaptureMouse();
            StartMove();
            ev.Handled = true;
        };
        moveSurface.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs ev)
        {
            EndMove(true);
            moveSurface.ReleaseMouseCapture();
            ev.Handled = true;
        };
        moveSurface.LostMouseCapture += delegate { if (moving) EndMove(true); };
        rg.Children.Add(moveSurface);

        // top bar (right): resize and move buttons
        topBar = new StackPanel();
        topBar.Orientation = Orientation.Horizontal;
        topBar.HorizontalAlignment = HorizontalAlignment.Right;
        topBar.VerticalAlignment = VerticalAlignment.Top;
        topBar.Margin = new Thickness(0, 1, PadR + 4, 0);
        topBar.Opacity = 0; topBar.IsHitTestVisible = false;
        sizeBtn = UiBtn(BuildResizeIcon(), 32);
        System.Windows.Shapes.Path mv = UiPath("M12,3 V21 M3,12 H21 M12,3 L9,6 M12,3 L15,6 M12,21 L9,18 M12,21 L15,18 M3,12 L6,9 M3,12 L6,15 M21,12 L18,9 M21,12 L18,15", 1.8);
        mv.Width = 15; mv.Height = 15; mv.Stretch = Stretch.Uniform;
        moveBtn = UiBtn(mv, 32);
        sizeBtn.MouseLeftButtonUp += delegate { ToggleMode("win"); PlayResizeAnim(); };
        moveBtn.MouseLeftButtonUp += delegate { ToggleMode("move"); };
        topBar.Children.Add(sizeBtn); topBar.Children.Add(moveBtn);
        rg.Children.Add(topBar);

        // style bar (over the preview): square, vinyl record, CD
        styleBar = new StackPanel();
        styleBar.Orientation = Orientation.Horizontal;
        styleBar.HorizontalAlignment = HorizontalAlignment.Center;
        styleBar.VerticalAlignment = VerticalAlignment.Top;
        styleBar.Margin = new Thickness(0, 1, 0, 0);
        styleBar.Opacity = 0; styleBar.IsHitTestVisible = false;
        for (int i = 0; i < 3; i++)
        {
            int idx = i;
            Border b = UiBtn(StyleIcon(i), 28);
            b.MouseLeftButtonUp += delegate { SetStyle(idx); };
            styleBtns[i] = b;
            styleBar.Children.Add(b);
        }
        rg.Children.Add(styleBar);

        UpdateUiTexts();
        UpdateUiButtons();

        uiTimer = new DispatcherTimer();
        uiTimer.Interval = TimeSpan.FromMilliseconds(90);
        uiTimer.Tick += delegate { UiHoverTick(); };
        uiTimer.Start();
    }

    void UpdateUiTexts()
    {
        if (sizeBtn == null) return;
        sizeBtn.ToolTip = L("Resize widget");
        moveBtn.ToolTip = L("Move widget");
        styleBtns[0].ToolTip = L("square");
        styleBtns[1].ToolTip = L("vinyl record");
        styleBtns[2].ToolTip = L("compact disc");
    }

    // white outline = the active mode / the active preview style
    void UpdateUiButtons()
    {
        if (moveBtn == null) return;
        moveBtn.BorderBrush = mode == "move" ? Brushes.White : Brushes.Transparent;
        sizeBtn.BorderBrush = mode == "win" ? Brushes.White : Brushes.Transparent;
        for (int i = 0; i < 3; i++)
            if (styleBtns[i] != null) styleBtns[i].BorderBrush = (int)num["coverStyle"] == i ? Brushes.White : Brushes.Transparent;
    }

    // colors of the buttons follow the button color of the widget
    void ApplyUiLook()
    {
        if (topBar == null) return;
        Color bc = CurrentBtn();
        SolidColorBrush ub = new SolidColorBrush(Color.FromArgb(228, bc.R, bc.G, bc.B));
        ub.Freeze();
        Brush fg = (num["btnAuto"] == 1 && coverCol.HasValue) ? ReadableOn(bc) : Brushes.White;
        foreach (Border b in uiBtns) b.Background = ub;
        foreach (System.Windows.Shapes.Shape sh in uiIcons) sh.Stroke = fg;
        winOutline.CornerRadius = new CornerRadius(num["radius"]);
        // a narrow widget: the style bar goes to the left so it does not touch the top bar
        if (num["w"] < 250) { styleBar.HorizontalAlignment = HorizontalAlignment.Left; styleBar.Margin = new Thickness(PadL + 4, 1, 0, 0); }
        else { styleBar.HorizontalAlignment = HorizontalAlignment.Center; styleBar.Margin = new Thickness(0, 1, 0, 0); }
        cdFlip.ScaleX = num["cdSide"] == 1 ? -1 : 1;
        ApplyArmBrush();
        UpdateUiButtons();
    }

    void SetShown(UIElement el, ref bool state, bool want)
    {
        if (state == want) return;
        state = want;
        el.IsHitTestVisible = want;
        Fade(el, want ? 1 : 0, want ? 160 : 300);
    }

    // the top bar shows while the mouse is over the widget, the style bar while it is over the preview
    void UiHoverTick()
    {
        try
        {
            if (hwnd == IntPtr.Zero) return;
            int cx = Desk.CursorX(), cy = Desk.CursorY();
            Point p = win.PointFromScreen(new Point(cx, cy));
            bool inside = p.X >= 0 && p.Y >= 0 && p.X < win.ActualWidth && p.Y < win.ActualHeight;
            bool vis = false;
            if (inside)
            {
                bool isSelf;
                string cls = Desk.RootClassAt(cx, cy, hwnd, out isSelf);
                vis = isSelf || cls == "Progman" || cls == "WorkerW" || onTop || floating;
            }
            bool modeOn = mode == "move" || mode == "win";
            bool overPrev = false;
            if (inside && vis && coverBox != null && !modeOn && !moving)
            {
                Rect r = coverBox.TransformToAncestor(win).TransformBounds(new Rect(0, 0, coverBox.ActualWidth, coverBox.ActualHeight));
                overPrev = p.X >= r.Left && p.X <= r.Right && p.Y >= 0 && p.Y <= r.Bottom;
            }
            long now = Environment.TickCount64;
            if (overPrev) styleHold = now + 600;
            SetShown(topBar, ref topShown, (inside && vis) || modeOn || moving);
            SetShown(styleBar, ref styleShown, now < styleHold && !modeOn && !moving);
        }
        catch { }
    }

    // ---------------- volume percent editing ----------------
    void StartVolEdit()
    {
        if (editingVol) return;
        editingVol = true;
        volBox.Text = ((int)vol.Value).ToString();
        volText.Visibility = Visibility.Collapsed;
        volBox.Visibility = Visibility.Visible;
        // the widget normally never takes focus; allow it just while a number is typed
        Desk.NoActivate(hwnd, false);
        win.Activate();
        volBox.Focus();
        volBox.SelectAll();
    }

    void EndVolEdit(bool applyIt)
    {
        if (!editingVol) return;
        editingVol = false;
        int n;
        if (applyIt && int.TryParse(volBox.Text.Trim().TrimEnd('%'), out n)) vol.Value = Math.Max(0, Math.Min(100, n));
        volBox.Visibility = Visibility.Collapsed;
        volText.Visibility = Visibility.Visible;
        Desk.NoActivate(hwnd, true);
        SettleZ();
        if (!win.IsMouseOver) Fade(volZone, 0, 350);
    }

    void UpdateMuteIcon()
    {
        try { muteBtn.Content = TargetMute() ? "\uE74F" : "\uE767"; } catch { }
    }

    // ---- what the big slider controls: the program that plays the music (when it is found), otherwise the system volume ----
    MixApp volApp;
    long volFindTick;
    string volKey = "";

    float TargetGet()
    {
        if (volApp != null) { try { return Mix.Get(volApp); } catch { volApp = null; UpdateVolTargetUi(); } }
        return Vol.Get();
    }

    // when the program is gone nothing is written (the slider value must never land on the system volume by accident)
    void TargetSet(float v)
    {
        if (volApp != null) { try { Mix.Set(volApp, v); } catch { volApp = null; UpdateVolTargetUi(); } return; }
        Vol.Set(v);
    }

    bool TargetMute()
    {
        if (volApp != null) { try { return Mix.GetMute(volApp); } catch { volApp = null; UpdateVolTargetUi(); } }
        return Vol.GetMute();
    }

    void TargetSetMute(bool m)
    {
        if (volApp != null) { try { Mix.SetMute(volApp, m); } catch { volApp = null; UpdateVolTargetUi(); } return; }
        Vol.SetMute(m);
    }

    // looks for the program of the current media session about every 2.5 seconds, and at once when the track changes
    void ResolveVolTarget()
    {
        if (vol.IsMouseCaptureWithin || editingVol) return;
        long now = Environment.TickCount64;
        if (now - volFindTick < 2500 && volKey == lastKey) return;
        volFindTick = now; volKey = lastKey;
        MixApp found = null;
        try
        {
            GlobalSystemMediaTransportControlsSession s = Sess();
            if (s != null)
            {
                found = Mix.Find(s.SourceAppUserModelId);
                if (found == null && playState == "playing")
                {
                    List<MixApp> pl = Mix.Apps();
                    if (pl.Count == 1) found = pl[0];
                }
            }
        }
        catch (Exception ex) { Log("volume target: " + ex.Message); }
        string nk = found == null ? "" : found.Key;
        string ok = volApp == null ? "" : volApp.Key;
        volApp = found;
        if (nk != ok) UpdateVolTargetUi();
    }

    // the speaker button above the slider shows the icon of the program the slider controls (the system speaker otherwise)
    void UpdateVolTargetUi()
    {
        try
        {
            if (mixToggle == null) return;
            FrameworkElement ic = null;
            if (volApp != null)
            {
                ImageSource src = MixIcon(volApp);
                if (src != null)
                {
                    System.Windows.Controls.Image im = new System.Windows.Controls.Image();
                    im.Source = src; im.Width = 18; im.Height = 18;
                    ic = im;
                }
            }
            if (ic == null)
            {
                TextBlock t = new TextBlock();
                t.FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets");
                t.Text = "\uE767"; t.FontSize = 15; t.Foreground = Brushes.White;
                ic = t;
            }
            ic.HorizontalAlignment = HorizontalAlignment.Center;
            ic.VerticalAlignment = VerticalAlignment.Center;
            mixToggle.Child = ic;
            mixToggle.ToolTip = volApp == null ? L("Volume mixer") : L("Volume mixer") + "\n" + L("Volume of") + " " + volApp.Name;
        }
        catch (Exception ex) { Log("vol target ui: " + ex.Message); }
    }

    void SyncVolume()
    {
        if (vol.IsMouseCaptureWithin || editingVol) return;
        try
        {
            int v = (int)Math.Round(TargetGet() * 100);
            if ((int)vol.Value != v) { syncing = true; vol.Value = v; syncing = false; }
            volText.Text = v + "%";
            UpdateMuteIcon();
        }
        catch { syncing = false; }
    }

    // ---------------- mixer ----------------
    void BuildMixToggle()
    {
        mixToggle = new Border();
        mixToggle.Width = 30; mixToggle.Height = 26;
        mixToggle.CornerRadius = new CornerRadius(6);
        mixToggle.Margin = new Thickness(0, 0, 0, 3);
        mixToggle.Background = Brushes.Transparent;
        mixToggle.Cursor = System.Windows.Input.Cursors.Hand;
        UpdateVolTargetUi();
        mixToggle.MouseLeftButtonUp += delegate { ToggleMixList(); };
        mixIcons.Children.Clear();
        mixIcons.Children.Add(mixToggle);
        UpdateMixToggle();
    }

    void UpdateMixToggle()
    {
        mixToggle.Background = mixOpen ? new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)) : Brushes.Transparent;
    }

    void ToggleMixList()
    {
        mixOpen = !mixOpen;
        if (mixOpen)
        {
            mixList.Width = Math.Max(160, Math.Min(240, win.ActualWidth - 76));
            mixList.MaxHeight = Math.Max(120, win.ActualHeight - 40);
            if (volZone.HorizontalAlignment == HorizontalAlignment.Left)
            {
                mixList.HorizontalAlignment = HorizontalAlignment.Left;
                mixList.Margin = new Thickness(58, 26, 0, 0);
            }
            else
            {
                mixList.HorizontalAlignment = HorizontalAlignment.Right;
                mixList.Margin = new Thickness(0, 26, 58, 0);
            }
            mixApps = Mix.Apps();
            BuildMixRows();
            mixList.Visibility = Visibility.Visible;
        }
        else mixList.Visibility = Visibility.Collapsed;
        UpdateMixToggle();
    }

    void RefreshMixer()
    {
        try
        {
            List<MixApp> apps = Mix.Apps();
            if (mixDiag != null) mixDiag.Text = "diag: " + Mix.Diag;
            bool same = apps.Count == mixApps.Count;
            if (same) for (int i = 0; i < apps.Count; i++) if (apps[i].Key != mixApps[i].Key) same = false;
            mixApps = apps;
            if (!mixOpen) return;
            if (!same) { BuildMixRows(); return; }
            foreach (MixRow r in mixRowList)
            {
                if (r.App == null) continue;
                foreach (MixApp a in apps) if (a.Key == r.App.Key) r.App = a;
            }
            SyncMixRows();
        }
        catch (Exception ex) { Log("mixer: " + ex.Message); }
    }

    ImageSource MixIcon(MixApp a)
    {
        ImageSource r;
        if (mixIconCache.TryGetValue(a.Key, out r)) return r;
        r = null;
        try
        {
            if (a.Exe != "")
            {
                System.Drawing.Icon ico = System.Drawing.Icon.ExtractAssociatedIcon(a.Exe);
                if (ico != null)
                {
                    BitmapSource bs = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(ico.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    bs.Freeze();
                    r = bs;
                    ico.Dispose();
                }
            }
        }
        catch { }
        mixIconCache[a.Key] = r;
        return r;
    }

    static Style MakeMixSliderStyle()
    {
        string x = "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Slider'>"
          + "<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Slider'>"
          + "<Grid Height='20' Background='Transparent'>"
          + "<Border Height='4' CornerRadius='2' Background='#40FFFFFF' VerticalAlignment='Center'/>"
          + "<Track x:Name='PART_Track'>"
          + "<Track.DecreaseRepeatButton><RepeatButton Command='Slider.DecreaseLarge' Focusable='False'>"
          + "<RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'>"
          + "<Border Height='4' CornerRadius='2' VerticalAlignment='Center' Background='{Binding Foreground, RelativeSource={RelativeSource AncestorType=Slider}}'/>"
          + "</Border></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton>"
          + "<Track.IncreaseRepeatButton><RepeatButton Command='Slider.IncreaseLarge' Focusable='False'>"
          + "<RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template>"
          + "</RepeatButton></Track.IncreaseRepeatButton>"
          + "<Track.Thumb><Thumb Width='14' Height='14'><Thumb.Template><ControlTemplate TargetType='Thumb'><Ellipse Fill='White'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>"
          + "</Track></Grid></ControlTemplate></Setter.Value></Setter></Style>";
        return (Style)XamlReader.Parse(x);
    }

    void BuildMixRows()
    {
        mixRows.Children.Clear();
        mixRowList.Clear();
        mixRows.Children.Add(MixRowUi(null, L("System volume")));
        if (mixApps.Count == 0)
        {
            TextBlock t = new TextBlock();
            t.Text = L("No programs are playing sound");
            t.Foreground = Brushes.White; t.Opacity = 0.6; t.FontSize = 12;
            t.TextWrapping = TextWrapping.Wrap;
            t.Margin = new Thickness(2, 0, 2, 8);
            mixRows.Children.Add(t);
        }
        foreach (MixApp a in mixApps) mixRows.Children.Add(MixRowUi(a, a.Name));
        // TEMPORARY diagnostics line
        mixDiag = new TextBlock();
        mixDiag.Text = "diag: " + Mix.Diag;
        mixDiag.Foreground = Brushes.White; mixDiag.Opacity = 0.4; mixDiag.FontSize = 10;
        mixDiag.TextWrapping = TextWrapping.Wrap;
        mixDiag.Margin = new Thickness(0, 2, 0, 6);
        mixRows.Children.Add(mixDiag);
        SyncMixRows();
    }

    UIElement MixRowUi(MixApp a, string name)
    {
        if (mixSliderStyle == null) mixSliderStyle = MakeMixSliderStyle();
        MixRow row = new MixRow();
        row.App = a;
        Grid g = new Grid();
        g.Margin = new Thickness(0, 0, 0, 8);
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        FrameworkElement ic;
        ImageSource src = a == null ? null : MixIcon(a);
        if (src != null)
        {
            System.Windows.Controls.Image im = new System.Windows.Controls.Image();
            im.Source = src; im.Width = 18; im.Height = 18;
            ic = im;
        }
        else
        {
            TextBlock gl = new TextBlock();
            gl.FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets");
            gl.Text = a == null ? "\uE767" : "\uE8D6";
            gl.FontSize = 15; gl.Foreground = Brushes.White;
            ic = gl;
        }
        ic.Margin = new Thickness(0, 0, 7, 0);
        ic.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(ic, 0);
        g.Children.Add(ic);

        TextBlock nm = new TextBlock();
        nm.Text = name; nm.Foreground = Brushes.White; nm.FontSize = 12;
        nm.TextTrimming = TextTrimming.CharacterEllipsis;
        nm.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(nm, 1);
        g.Children.Add(nm);

        row.Pct = new TextBlock();
        row.Pct.Foreground = Brushes.White; row.Pct.FontSize = 12;
        row.Pct.MinWidth = 34; row.Pct.TextAlignment = TextAlignment.Right;
        row.Pct.Margin = new Thickness(6, 0, 6, 0);
        row.Pct.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(row.Pct, 2);
        g.Children.Add(row.Pct);

        row.MuteG = new TextBlock();
        row.MuteG.FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets");
        row.MuteG.Text = "\uE767"; row.MuteG.FontSize = 15; row.MuteG.Foreground = Brushes.White;
        row.MuteG.Background = Brushes.Transparent;
        row.MuteG.Cursor = System.Windows.Input.Cursors.Hand;
        row.MuteG.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(row.MuteG, 3);
        g.Children.Add(row.MuteG);

        Slider sl = new Slider();
        sl.Minimum = 0; sl.Maximum = 100;
        sl.IsMoveToPointEnabled = true;
        sl.Style = mixSliderStyle;
        sl.Foreground = new SolidColorBrush(CurrentBtn());
        sl.Margin = new Thickness(0, 3, 0, 0);
        Grid.SetRow(sl, 1);
        Grid.SetColumnSpan(sl, 4);
        g.Children.Add(sl);
        row.S = sl;

        sl.ValueChanged += delegate
        {
            row.Pct.Text = (int)sl.Value + "%";
            if (mixSync) return;
            try
            {
                float v = (float)(sl.Value / 100.0);
                if (row.App == null) Vol.Set(v); else Mix.Set(row.App, v);
            }
            catch (Exception ex) { Log("mixer set: " + ex.Message); }
        };
        row.MuteG.MouseLeftButtonUp += delegate
        {
            try
            {
                bool m = row.App == null ? Vol.GetMute() : Mix.GetMute(row.App);
                if (row.App == null) Vol.SetMute(!m); else Mix.SetMute(row.App, !m);
                SyncMixRows();
            }
            catch (Exception ex) { Log("mixer mute: " + ex.Message); }
        };
        mixRowList.Add(row);
        return g;
    }

    void SyncMixRows()
    {
        mixSync = true;
        try
        {
            foreach (MixRow r in mixRowList)
            {
                try
                {
                    if (r.S.IsMouseCaptureWithin) continue;
                    float v = r.App == null ? Vol.Get() : Mix.Get(r.App);
                    bool m = r.App == null ? Vol.GetMute() : Mix.GetMute(r.App);
                    r.S.Value = Math.Round(v * 100);
                    r.Pct.Text = (int)r.S.Value + "%";
                    r.MuteG.Text = m ? "\uE74F" : "\uE767";
                    r.MuteG.Opacity = m ? 0.5 : 1;
                }
                catch { }
            }
        }
        finally { mixSync = false; }
    }

    // ---------------- equalizer ----------------
    void BuildEq()
    {
        eqBars = new System.Windows.Shapes.Rectangle[EqN];
        for (int i = 0; i < EqN; i++)
        {
            System.Windows.Shapes.Rectangle r = new System.Windows.Shapes.Rectangle();
            r.RadiusX = 2; r.RadiusY = 2; r.Height = 0;
            eqBars[i] = r;
            eqLayer.Children.Add(r);
        }
    }

    void UpdateEqBrush()
    {
        if (eqBars == null) return;
        Color c = CurrentBtn();
        SolidColorBrush b = new SolidColorBrush(Color.FromArgb(110, c.R, c.G, c.B));
        b.Freeze();
        foreach (System.Windows.Shapes.Rectangle r in eqBars) r.Fill = b;
    }

    // moving only when it is switched on, there is no background picture, music is playing and the widget can be seen
    bool EqWanted()
    {
        if (num["eq"] != 1) return false;
        string p = str["bgImage"];
        if (!string.IsNullOrEmpty(p) && File.Exists(p)) return false;
        if (playState != "playing") return false;
        return Desk.VisibleOnScreen(hwnd);
    }

    void StartEq()
    {
        if (eqRun) return;
        eqRun = true; eqT0 = Environment.TickCount64;
        StartCapture();
        CompositionTarget.Rendering += EqTick;
    }

    void StopEq()
    {
        if (!eqRun) return;
        eqRun = false;
        CompositionTarget.Rendering -= EqTick;
        StopCapture();
        foreach (System.Windows.Shapes.Rectangle r in eqBars) r.Height = 0;
    }

    // ---------------- real spectrum: the system sound is listened to (WASAPI loopback) and split by frequency ----------------
    const int FftN = 2048;
    NAudio.Wave.WasapiLoopbackCapture cap;
    readonly object eqLock = new object();
    float[] eqSpec = new float[EqN];
    long eqDataTick, capFailTick;
    bool capOk;
    int capCh, capBits, capRate;
    float[] ring = new float[FftN];
    int ringPos;
    double specRef = 0.01;
    double[] fre = new double[FftN], fim = new double[FftN], hann;

    void StartCapture()
    {
        if (cap != null) return;
        if (capFailTick != 0 && Environment.TickCount64 - capFailTick < 10000) return;
        try
        {
            if (hann == null)
            {
                hann = new double[FftN];
                for (int i = 0; i < FftN; i++) hann[i] = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (FftN - 1));
            }
            NAudio.Wave.WasapiLoopbackCapture c = new NAudio.Wave.WasapiLoopbackCapture();
            capCh = c.WaveFormat.Channels; capBits = c.WaveFormat.BitsPerSample; capRate = c.WaveFormat.SampleRate;
            if (capCh < 1 || (capBits != 32 && capBits != 16)) { c.Dispose(); throw new Exception("unsupported format " + capBits + " bit"); }
            c.DataAvailable += OnAudioData;
            c.StartRecording();
            cap = c;
            capOk = true;
        }
        catch (Exception ex)
        {
            Log("spectrum: " + ex.Message);
            cap = null; capOk = false; capFailTick = Environment.TickCount64;
        }
    }

    void StopCapture()
    {
        NAudio.Wave.WasapiLoopbackCapture c = cap;
        cap = null; capOk = false;
        if (c == null) return;
        try { c.DataAvailable -= OnAudioData; c.StopRecording(); c.Dispose(); } catch { }
    }

    // runs on the audio thread
    void OnAudioData(object sender, NAudio.Wave.WaveInEventArgs e)
    {
        try
        {
            int bytesPer = capBits / 8;
            int frame = capCh * bytesPer;
            int frames = e.BytesRecorded / frame;
            for (int f = 0; f < frames; f++)
            {
                double sum = 0;
                for (int c = 0; c < capCh; c++)
                {
                    int off = f * frame + c * bytesPer;
                    sum += capBits == 32 ? BitConverter.ToSingle(e.Buffer, off) : BitConverter.ToInt16(e.Buffer, off) / 32768.0;
                }
                ring[ringPos] = (float)(sum / capCh);
                ringPos = (ringPos + 1) & (FftN - 1);
            }
            Analyze();
        }
        catch (Exception ex) { Log("spectrum data: " + ex.Message); }
    }

    void Analyze()
    {
        for (int i = 0; i < FftN; i++) { fre[i] = ring[(ringPos + i) & (FftN - 1)] * hann[i]; fim[i] = 0; }
        Fft(fre, fim);
        double lo = 45, hi = Math.Min(16000, capRate / 2.0 * 0.95);
        double[] band = new double[EqN];
        double mx = 0;
        for (int b = 0; b < EqN; b++)
        {
            double f1 = lo * Math.Pow(hi / lo, (double)b / EqN), f2 = lo * Math.Pow(hi / lo, (double)(b + 1) / EqN);
            int k1 = (int)Math.Floor(f1 * FftN / capRate), k2 = (int)Math.Ceiling(f2 * FftN / capRate);
            if (k1 < 1) k1 = 1;
            if (k2 <= k1) k2 = k1 + 1;
            if (k2 > FftN / 2) k2 = FftN / 2;
            double m = 0;
            for (int k = k1; k < k2; k++) m = Math.Max(m, Math.Sqrt(fre[k] * fre[k] + fim[k] * fim[k]));
            m = m / (FftN / 4.0);                         // a full-scale sine gives about 1
            m *= Math.Sqrt((f1 + f2) / 200.0);           // lift the treble a little, music has less of it
            band[b] = m;
            if (m > mx) mx = m;
        }
        specRef = Math.Max(0.002, Math.Max(mx, specRef * 0.995));   // adapts to the volume of the music
        lock (eqLock)
        {
            for (int b = 0; b < EqN; b++) eqSpec[b] = (float)Math.Min(1.0, Math.Pow(band[b] / specRef, 0.85));
            eqDataTick = Environment.TickCount64;
        }
    }

    static void Fft(double[] re, double[] im)
    {
        int n = re.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j)
            {
                double t = re[i]; re[i] = re[j]; re[j] = t;
                t = im[i]; im[i] = im[j]; im[j] = t;
            }
        }
        for (int len = 2; len <= n; len <<= 1)
        {
            double ang = -2 * Math.PI / len;
            double wr = Math.Cos(ang), wi = Math.Sin(ang);
            for (int i = 0; i < n; i += len)
            {
                double cr = 1, ci = 0;
                for (int k = 0; k < len / 2; k++)
                {
                    int a = i + k, b = i + k + len / 2;
                    double xr = re[b] * cr - im[b] * ci, xi = re[b] * ci + im[b] * cr;
                    re[b] = re[a] - xr; im[b] = im[a] - xi;
                    re[a] += xr; im[a] += xi;
                    double ncr = cr * wr - ci * wi;
                    ci = cr * wi + ci * wr; cr = ncr;
                }
            }
        }
    }

    void EqTick(object sender, EventArgs e)
    {
        double t = (Environment.TickCount64 - eqT0) / 1000.0;
        double w = eqLayer.ActualWidth, h = eqLayer.ActualHeight;
        if (w < 40 || h < 40) return;

        bool fresh = capOk && Environment.TickCount64 - eqDataTick < 250;
        float[] spec = null;
        if (fresh)
        {
            spec = new float[EqN];
            lock (eqLock) { Array.Copy(eqSpec, spec, EqN); }
        }
        else if (!capOk)
        {
            // no spectrum available: the bars follow the overall loudness instead
            double pk = Vol.Peak();
            eqRef = Math.Max(0.02, Math.Max(pk, eqRef * 0.996));
            double lvl = Math.Min(1, pk / eqRef);
            eqLevel += (lvl - eqLevel) * (lvl > eqLevel ? 0.6 : 0.12);
        }

        double pad = Math.Max(num["radius"], 10);
        double gap = 3;
        double bw = Math.Max(2, (w - 2 * pad - gap * (EqN - 1)) / EqN);
        double maxH = h * 0.5;
        bool still = true;
        for (int i = 0; i < EqN; i++)
        {
            double target;
            if (!eqWantedNow) target = 0;
            else if (capOk) target = fresh ? 0.02 + 0.98 * spec[i] : 0.02;
            else
            {
                double shape = 0.55 + 0.45 * Math.Sin(t * (2.1 + 0.37 * (i % 7)) + i * 1.7) * Math.Sin(t * (1.3 + 0.21 * (i % 5)) + i * 1.02);
                target = 0.04 + 0.96 * eqLevel * shape;
            }
            eqH[i] += (target - eqH[i]) * (target > eqH[i] ? 0.55 : 0.12);
            if (eqH[i] > 0.004) still = false;
            double bh = Math.Max(0, eqH[i] * maxH);
            System.Windows.Shapes.Rectangle r = eqBars[i];
            r.Width = bw; r.Height = bh;
            Canvas.SetLeft(r, pad + i * (bw + gap));
            Canvas.SetTop(r, h - bh - 8);
        }
        if (!eqWantedNow && still) StopEq();
    }

    // ---------------- clicks pass through the empty parts of the widget ----------------
    void ApplyClickThru()
    {
        bool need = num["clickThru"] == 1 || clickAll;
        if (need)
        {
            if (ctTimer == null)
            {
                ctTimer = new DispatcherTimer();
                ctTimer.Interval = TimeSpan.FromMilliseconds(30);
                ctTimer.Tick += delegate { ClickThruTick(); };
            }
            ctTimer.Start();
        }
        else
        {
            if (ctTimer != null) ctTimer.Stop();
            SetCt(false);
            ctHover = false;
        }
        UpdateTexts();
    }

    void SetCt(bool on)
    {
        if (on == ctOn) return;
        ctOn = on;
        Desk.ClickThru(hwnd, on);
    }

    // is the cursor over something of the widget that reacts to the mouse?
    bool OverInteractive(Point p)
    {
        HitTestResult r = VisualTreeHelper.HitTest((Visual)win.Content, p);
        if (r == null) return false;
        DependencyObject d = r.VisualHit;
        while (d != null)
        {
            if (d is System.Windows.Controls.Primitives.ButtonBase || d is Thumb || d is Slider || d is System.Windows.Controls.Primitives.ScrollBar || d is TextBox) return true;
            if (d == mixList || d == mixToggle || d == moveSurface) return true;
            if ((d == topBar && topBar.IsHitTestVisible) || (d == styleBar && styleBar.IsHitTestVisible)) return true;
            if (d == volPanel && volZone.Opacity > 0.3) return true;
            d = (d is Visual) ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        }
        return false;
    }

    // about 30 times a second: the window ignores the mouse (clicks go to what is under it) except over its own controls
    void ClickThruTick()
    {
        try
        {
            if (hwnd == IntPtr.Zero) return;
            if (clickAll) { SetCt(true); VirtualHover(false); return; }
            if (moving || editingVol || Desk.AnyMouseButtonDown()) return;   // never switch in the middle of a click or drag
            int cx = Desk.CursorX(), cy = Desk.CursorY();
            Point p = win.PointFromScreen(new Point(cx, cy));
            bool inside = p.X >= 0 && p.Y >= 0 && p.X < win.ActualWidth && p.Y < win.ActualHeight;
            bool visibleHere = false;
            if (inside)
            {
                bool isSelf;
                string cls = Desk.RootClassAt(cx, cy, hwnd, out isSelf);
                visibleHere = isSelf || cls == "Progman" || cls == "WorkerW" || onTop || floating;
            }
            SetCt(!(inside && visibleHere && OverInteractive(p)));
            VirtualHover(inside && visibleHere);
        }
        catch { }
    }

    // the mouse events of the window do not come while it is click-through, so the volume panel is shown from here
    void VirtualHover(bool hov)
    {
        if (hov == ctHover) return;
        ctHover = hov;
        if (hov) { if (!moving) Fade(volZone, 1, 180); }
        else
        {
            if (!(moving || editingVol || vol.IsMouseCaptureWithin || win.IsMouseOver)) Fade(volZone, 0, 350);
            if (mixOpen && !mixList.IsMouseCaptureWithin && !win.IsMouseOver) ToggleMixList();
        }
    }

    // ---------------- media ----------------
    GlobalSystemMediaTransportControlsSession Sess()
    {
        if (mgr == null) return null;
        try
        {
            GlobalSystemMediaTransportControlsSessionPlaybackStatus pl = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            GlobalSystemMediaTransportControlsSession cur = mgr.GetCurrentSession();
            if (cur != null && cur.GetPlaybackInfo().PlaybackStatus == pl) return cur;
            foreach (GlobalSystemMediaTransportControlsSession x in mgr.GetSessions())
                if (x.GetPlaybackInfo().PlaybackStatus == pl) return x;
            return cur;
        }
        catch { return null; }
    }

    async void InitMedia()
    {
        try { mgr = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask(); }
        catch (Exception ex) { Log("media init: " + ex.Message); }
    }

    async void Refresh()
    {
        if (busy) return;
        busy = true;
        try
        {
            GlobalSystemMediaTransportControlsSession s = Sess();
            if (s != null)
            {
                GlobalSystemMediaTransportControlsSessionMediaProperties p = await s.TryGetMediaPropertiesAsync().AsTask();
                title.Text = p.Title;
                artist.Text = p.Artist;
                string key = p.Title + "|" + p.Artist;
                if (key != lastKey)
                {
                    lastKey = key;
                    coverTries = 0;
                    coverWatch = 90;
                    coverBmp = null; ClearCoverUi(); coverSum = "";
                }
                if (coverBmp == null && coverTries < 20)
                {
                    coverTries++;
                    await LoadCover(p);
                }
                else if (coverBmp != null && coverWatch > 0)
                {
                    // right after a track change the browser may still hand out the old picture: keep checking for a while
                    coverWatch--;
                    await LoadCover(p);
                }
                SyncPlayIcon(s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing);
                try
                {
                    GlobalSystemMediaTransportControlsSessionTimelineProperties tl = s.GetTimelineProperties();
                    double dur = (tl.EndTime - tl.StartTime).TotalSeconds;
                    if (dur > 5)
                    {
                        double ps = (tl.Position - tl.StartTime).TotalSeconds;
                        if (playState == "playing") ps += Math.Max(0, (DateTimeOffset.UtcNow - tl.LastUpdatedTime).TotalSeconds);
                        trackFrac = Math.Max(0, Math.Min(1, ps / dur));
                    }
                    else trackFrac = -1;
                }
                catch { trackFrac = -1; }
            }
            else
            {
                title.Text = L("Nothing playing");
                artist.Text = "";
                coverBmp = null; ClearCoverUi();
                lastKey = "";
                SyncPlayIcon(false);
                trackFrac = -1;
                if (coverCol.HasValue) { coverCol = null; Apply(); }
            }
        }
        catch (Exception ex) { Log("refresh: " + ex.Message); }
        finally { busy = false; }
        UpdateMarquee();
        ResolveVolTarget();
        SyncVolume();
        UpdateArm();
    }

    async Task LoadCover(GlobalSystemMediaTransportControlsSessionMediaProperties p)
    {
        try
        {
            Windows.Storage.Streams.IRandomAccessStreamReference th = p.Thumbnail;
            if (th == null)
            {
                if (coverTries == 1 || coverTries == 20) Log("cover: Thumbnail is null");
                return;
            }
            Windows.Storage.Streams.IRandomAccessStreamWithContentType rs = await th.OpenReadAsync().AsTask();
            Stream net = rs.AsStreamForRead();
            MemoryStream tmp = new MemoryStream();
            await net.CopyToAsync(tmp);
            byte[] bytes = tmp.ToArray();
            if (bytes.Length == 0) { Log("cover: empty data"); return; }
            string sum = bytes.Length + ":" + CoverHash(bytes);
            if (coverBmp != null && sum == coverSum) { net.Dispose(); return; }

            BitmapSource bmp = null;
            try
            {
                BitmapImage b = new BitmapImage();
                b.BeginInit();
                b.CacheOption = BitmapCacheOption.OnLoad;
                b.StreamSource = new MemoryStream(bytes);
                b.EndInit();
                b.Freeze();
                bmp = b;
            }
            catch (Exception ex) { Log("cover wpf decode: " + ex.Message + " (" + bytes.Length + " bytes, " + rs.ContentType + ")"); }

            net.Dispose();
            if (bmp != null)
            {
                coverBmp = bmp;
                coverSum = sum;
                appliedFit = (int)num["coverFit"];
                ApplyCoverBrush();
                Log("cover: " + bmp.PixelWidth + "x" + bmp.PixelHeight + ", " + bytes.Length + " bytes");
                Color? cc = CoverColor(bmp);
                if (cc.HasValue)
                {
                    coverCol = cc;
                    if (num["bgAuto"] == 1 || num["btnAuto"] == 1) Apply();
                }
            }
        }
        catch (Exception ex) { Log("cover: " + ex.Message); }
    }

    static uint CoverHash(byte[] b)
    {
        uint h = 2166136261;
        for (int i = 0; i < b.Length; i += 7) { h ^= b[i]; h *= 16777619; }
        return h;
    }

    // dominant color of the cover: average of a 16x16 thumbnail, vivid pixels count more
    static Color? CoverColor(BitmapSource bmp)
    {
        try
        {
            TransformedBitmap tbm = new TransformedBitmap(bmp, new ScaleTransform(16.0 / bmp.PixelWidth, 16.0 / bmp.PixelHeight));
            FormatConvertedBitmap fc = new FormatConvertedBitmap(tbm, PixelFormats.Bgra32, null, 0);
            int w = fc.PixelWidth, h = fc.PixelHeight, stride = w * 4;
            byte[] buf = new byte[stride * h];
            fc.CopyPixels(buf, stride, 0);
            double sr = 0, sg = 0, sb = 0, sw = 0;
            for (int i = 0; i + 3 < buf.Length; i += 4)
            {
                double b = buf[i], g = buf[i + 1], r = buf[i + 2];
                double mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b));
                if (mx < 30) continue;
                double sat = (mx - mn) / mx;
                double wt = sat * sat + 0.02;
                if (mn > 235) wt = 0.01;
                sr += r * wt; sg += g * wt; sb += b * wt; sw += wt;
            }
            if (sw <= 0) return null;
            return Color.FromRgb((byte)(sr / sw), (byte)(sg / sw), (byte)(sb / sw));
        }
        catch (Exception ex) { Log("cover color: " + ex.Message); return null; }
    }

    // ---------------- marquee and play icon ----------------
    void UpdateMarquee()
    {
        try
        {
            double bw = num["w"] - 38;
            string mk = title.Text + "|" + artist.Text + "|" + bw;
            if (mk == marqueeKey) return;
            marqueeKey = mk;
            StartMarquee(title, titleTr, bw);
            StartMarquee(artist, artistTr, bw);
        }
        catch (Exception ex) { Log("marquee: " + ex.Message); }
    }

    // long titles scroll: pause, slide to the end, pause, return, repeat
    static void StartMarquee(TextBlock tb, TranslateTransform tr, double boxW)
    {
        tr.BeginAnimation(TranslateTransform.XProperty, null);
        tr.X = 0;
        tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double delta = tb.DesiredSize.Width - boxW;
        if (delta <= 2) return;
        double t1 = 1.5 + delta / 40.0, t2 = t1 + 1.5, t3 = t2 + 0.5;
        double[] times = { 0, 1.5, t1, t2, t3 };
        double[] vals = { 0, 0, -delta, -delta, 0 };
        DoubleAnimationUsingKeyFrames kf = new DoubleAnimationUsingKeyFrames();
        kf.RepeatBehavior = RepeatBehavior.Forever;
        for (int i = 0; i < times.Length; i++)
            kf.KeyFrames.Add(new LinearDoubleKeyFrame(vals[i], KeyTime.FromTimeSpan(TimeSpan.FromSeconds(times[i]))));
        tr.BeginAnimation(TranslateTransform.XProperty, kf);
    }

    long playClickTick;

    // the real state is ignored for a moment after a click, so the icon does not flip back before the player answers
    void SyncPlayIcon(bool playing)
    {
        if (Environment.TickCount64 - playClickTick < 1200) return;
        SetPlayIcon(playing);
    }

    // play/pause icon: quick fade out, swap the glyph, fade in
    void SetPlayIcon(bool playing)
    {
        string st = playing ? "playing" : "paused";
        if (playState == st) return;
        bool first = playState == "";
        playState = st;
        string glyph = playing ? "\uE103" : "\uE102";
        if (first) { playIcon.Text = glyph; return; }
        DoubleAnimation a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(50));
        a.Completed += delegate { playIcon.Text = glyph; Fade(playIcon, 1, 80); };
        playIcon.BeginAnimation(UIElement.OpacityProperty, a);
    }

    // ---------------- autostart ----------------
    static void SetAutostart(bool on)
    {
        try
        {
            if (on)
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                dynamic sh = Activator.CreateInstance(t);
                dynamic lk = sh.CreateShortcut(StartupLnk);
                string exe = Environment.ProcessPath;
                lk.TargetPath = exe;
                lk.WorkingDirectory = Path.GetDirectoryName(exe);
                lk.Save();
            }
            else if (File.Exists(StartupLnk)) File.Delete(StartupLnk);
        }
        catch (Exception ex) { Log("autostart: " + ex.Message); }
    }

    // an autostart shortcut left from the PowerShell version is re-pointed to this program
    static void FixAutostart()
    {
        try
        {
            if (!File.Exists(StartupLnk)) return;
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            dynamic sh = Activator.CreateInstance(t);
            dynamic lk = sh.CreateShortcut(StartupLnk);
            string exe = Environment.ProcessPath;
            if (!string.Equals((string)lk.TargetPath, exe, StringComparison.OrdinalIgnoreCase)) SetAutostart(true);
        }
        catch (Exception ex) { Log("fix autostart: " + ex.Message); }
    }

    // ---------------- interface language (en / ru) ----------------
    static readonly Dictionary<string, string> RuText = new Dictionary<string, string>
    {
        { "Widget settings", "\u041D\u0430\u0441\u0442\u0440\u043E\u0439\u043A\u0438 \u0432\u0438\u0434\u0436\u0435\u0442\u0430" },
        { "Width", "\u0428\u0438\u0440\u0438\u043D\u0430" },
        { "Height", "\u0412\u044B\u0441\u043E\u0442\u0430" },
        { "Corner radius", "\u0421\u043A\u0440\u0443\u0433\u043B\u0435\u043D\u0438\u0435 \u0443\u0433\u043B\u043E\u0432" },
        { "Background opacity %", "\u041D\u0435\u043F\u0440\u043E\u0437\u0440\u0430\u0447\u043D\u043E\u0441\u0442\u044C \u0444\u043E\u043D\u0430 %" },
        { "Button corner radius", "\u0421\u043A\u0440\u0443\u0433\u043B\u0435\u043D\u0438\u0435 \u043A\u043D\u043E\u043F\u043E\u043A" },
        { "Picture opacity %", "\u041D\u0435\u043F\u0440\u043E\u0437\u0440\u0430\u0447\u043D\u043E\u0441\u0442\u044C \u043A\u0430\u0440\u0442\u0438\u043D\u043A\u0438 %" },
        { "Background color (code or palette)", "\u0426\u0432\u0435\u0442 \u0444\u043E\u043D\u0430 (\u043A\u043E\u0434 \u0438\u043B\u0438 \u043F\u0430\u043B\u0438\u0442\u0440\u0430)" },
        { "Button color (code or palette)", "\u0426\u0432\u0435\u0442 \u043A\u043D\u043E\u043F\u043E\u043A (\u043A\u043E\u0434 \u0438\u043B\u0438 \u043F\u0430\u043B\u0438\u0442\u0440\u0430)" },
        { "Volume slider color (code or palette)", "\u0426\u0432\u0435\u0442 \u043F\u043E\u043B\u0437\u0443\u043D\u043A\u0430 \u0433\u0440\u043E\u043C\u043A\u043E\u0441\u0442\u0438 (\u043A\u043E\u0434 \u0438\u043B\u0438 \u043F\u0430\u043B\u0438\u0442\u0440\u0430)" },
        { "Palette...", "\u041F\u0430\u043B\u0438\u0442\u0440\u0430..." },
        { "Match cover color", "\u041A\u0430\u043A \u0446\u0432\u0435\u0442 \u043E\u0431\u043B\u043E\u0436\u043A\u0438" },
        { "Cover picture: ", "\u041E\u0431\u043B\u043E\u0436\u043A\u0430: " },
        { "fill (crop)", "\u0437\u0430\u043F\u043E\u043B\u043D\u0438\u0442\u044C (\u043E\u0431\u0440\u0435\u0437\u0430\u0442\u044C)" },
        { "stretch", "\u0440\u0430\u0441\u0442\u044F\u043D\u0443\u0442\u044C" },
        { "fit whole", "\u0432\u043F\u0438\u0441\u0430\u0442\u044C \u0446\u0435\u043B\u0438\u043A\u043E\u043C" },
        { "Background picture", "\u041A\u0430\u0440\u0442\u0438\u043D\u043A\u0430 \u043D\u0430 \u0444\u043E\u043D\u0435" },
        { "Choose picture...", "\u0412\u044B\u0431\u0440\u0430\u0442\u044C \u043A\u0430\u0440\u0442\u0438\u043D\u043A\u0443..." },
        { "Remove", "\u0423\u0431\u0440\u0430\u0442\u044C" },
        { "Pictures", "\u041A\u0430\u0440\u0442\u0438\u043D\u043A\u0438" },
        { "Edit button sizes: ON", "\u0418\u0437\u043C\u0435\u043D\u0435\u043D\u0438\u0435 \u0440\u0430\u0437\u043C\u0435\u0440\u0430 \u043A\u043D\u043E\u043F\u043E\u043A: \u0412\u041A\u041B" },
        { "Edit button sizes: OFF", "\u0418\u0437\u043C\u0435\u043D\u0435\u043D\u0438\u0435 \u0440\u0430\u0437\u043C\u0435\u0440\u0430 \u043A\u043D\u043E\u043F\u043E\u043A: \u0412\u042B\u041A\u041B" },
        { "Edit button positions: ON", "\u041F\u0435\u0440\u0435\u043C\u0435\u0449\u0435\u043D\u0438\u0435 \u043A\u043D\u043E\u043F\u043E\u043A: \u0412\u041A\u041B" },
        { "Edit button positions: OFF", "\u041F\u0435\u0440\u0435\u043C\u0435\u0449\u0435\u043D\u0438\u0435 \u043A\u043D\u043E\u043F\u043E\u043A: \u0412\u042B\u041A\u041B" },
        { "Hover a button, then drag its edges or corners like a window. Top and bottom edges work separately.", "\u041D\u0430\u0432\u0435\u0434\u0438 \u043D\u0430 \u043A\u043D\u043E\u043F\u043A\u0443 \u0438 \u0442\u044F\u043D\u0438 \u0437\u0430 \u043A\u0440\u0430\u044F \u0438\u043B\u0438 \u0443\u0433\u043B\u044B, \u043A\u0430\u043A \u0443 \u043E\u043A\u043D\u0430. \u0412\u0435\u0440\u0445 \u0438 \u043D\u0438\u0437 \u043C\u0435\u043D\u044F\u044E\u0442\u0441\u044F \u043E\u0442\u0434\u0435\u043B\u044C\u043D\u043E." },
        { "Drag any button to put it where you like. Turning one mode on turns the other off.", "\u041F\u0435\u0440\u0435\u0442\u0430\u0449\u0438 \u043B\u044E\u0431\u0443\u044E \u043A\u043D\u043E\u043F\u043A\u0443, \u043A\u0443\u0434\u0430 \u0445\u043E\u0447\u0435\u0448\u044C. \u0412\u043A\u043B\u044E\u0447\u0435\u043D\u0438\u0435 \u043E\u0434\u043D\u043E\u0433\u043E \u0440\u0435\u0436\u0438\u043C\u0430 \u0432\u044B\u043A\u043B\u044E\u0447\u0430\u0435\u0442 \u0434\u0440\u0443\u0433\u043E\u0439." },
        { "Reset buttons (size and position)", "\u0421\u0431\u0440\u043E\u0441\u0438\u0442\u044C \u043A\u043D\u043E\u043F\u043A\u0438 (\u0440\u0430\u0437\u043C\u0435\u0440 \u0438 \u043F\u043E\u043B\u043E\u0436\u0435\u043D\u0438\u0435)" },
        { "Mouse wheel over the volume panel changes volume (1% per step)", "\u041A\u043E\u043B\u0435\u0441\u043E \u043C\u044B\u0448\u0438 \u043D\u0430\u0434 \u043F\u0430\u043D\u0435\u043B\u044C\u044E \u0433\u0440\u043E\u043C\u043A\u043E\u0441\u0442\u0438 \u043C\u0435\u043D\u044F\u0435\u0442 \u0433\u0440\u043E\u043C\u043A\u043E\u0441\u0442\u044C (1% \u0437\u0430 \u0448\u0430\u0433)" },
        { "Start with Windows", "\u0417\u0430\u043F\u0443\u0441\u043A\u0430\u0442\u044C \u0432\u043C\u0435\u0441\u0442\u0435 \u0441 Windows" },
        { "Jelly buttons (springy push and return)", "\u0416\u0435\u043B\u0435\u0439\u043D\u044B\u0435 \u043A\u043D\u043E\u043F\u043A\u0438 (\u043F\u0440\u0443\u0436\u0438\u043D\u044F\u0442 \u0438 \u0432\u043E\u0437\u0432\u0440\u0430\u0449\u0430\u044E\u0442\u0441\u044F)" },
        { "Return to corner", "\u0412\u0435\u0440\u043D\u0443\u0442\u044C \u0432 \u0443\u0433\u043E\u043B" },
        { "Reset everything", "\u0421\u0431\u0440\u043E\u0441\u0438\u0442\u044C \u0432\u0441\u0451" },
        { "Nothing playing", "\u041D\u0438\u0447\u0435\u0433\u043E \u043D\u0435 \u0438\u0433\u0440\u0430\u0435\u0442" },
        { "Floating above windows (click to put it back on the desktop)", "\u041F\u043E\u0432\u0435\u0440\u0445 \u043E\u043A\u043E\u043D (\u043D\u0430\u0436\u043C\u0438, \u0447\u0442\u043E\u0431\u044B \u0432\u0435\u0440\u043D\u0443\u0442\u044C \u043D\u0430 \u0440\u0430\u0431\u043E\u0447\u0438\u0439 \u0441\u0442\u043E\u043B)" },
        { "Click to float above windows", "\u041D\u0430\u0436\u043C\u0438, \u0447\u0442\u043E\u0431\u044B \u043F\u043E\u0434\u043D\u044F\u0442\u044C \u043F\u043E\u0432\u0435\u0440\u0445 \u043E\u043A\u043E\u043D" },
        { "Double-click to type a value", "\u0414\u0432\u043E\u0439\u043D\u043E\u0439 \u043A\u043B\u0438\u043A: \u0432\u0432\u0435\u0441\u0442\u0438 \u0437\u043D\u0430\u0447\u0435\u043D\u0438\u0435" },
        { "Equalizer (when there is no background picture)", "\u042D\u043A\u0432\u0430\u043B\u0430\u0439\u0437\u0435\u0440 (\u043A\u043E\u0433\u0434\u0430 \u043D\u0435\u0442 \u0444\u043E\u043D\u043E\u0432\u043E\u0439 \u043A\u0430\u0440\u0442\u0438\u043D\u043A\u0438)" },
        { "System volume", "\u0413\u0440\u043E\u043C\u043A\u043E\u0441\u0442\u044C \u0441\u0438\u0441\u0442\u0435\u043C\u044B" },
        { "Volume mixer", "\u041C\u0438\u043A\u0448\u0435\u0440 \u0433\u0440\u043E\u043C\u043A\u043E\u0441\u0442\u0438" },
        { "No programs are playing sound", "\u041D\u0435\u0442 \u043F\u0440\u043E\u0433\u0440\u0430\u043C\u043C \u0441\u043E \u0437\u0432\u0443\u043A\u043E\u043C" },
        { "Click through the empty parts of the widget", "\u041A\u043B\u0438\u043A\u0438 \u043F\u0440\u043E\u0445\u043E\u0434\u044F\u0442 \u0441\u043A\u0432\u043E\u0437\u044C \u043F\u0443\u0441\u0442\u044B\u0435 \u043C\u0435\u0441\u0442\u0430 \u0432\u0438\u0434\u0436\u0435\u0442\u0430" },
        { "Settings", "\u041D\u0430\u0441\u0442\u0440\u043E\u0439\u043A\u0438" },
        { "Click through everything", "\u041A\u043B\u0438\u043A\u0438 \u0441\u043A\u0432\u043E\u0437\u044C \u0432\u0441\u0451" },
        { "click-through", "\u043A\u043B\u0438\u043A\u0438 \u0441\u043A\u0432\u043E\u0437\u044C" },
        { "Exit", "\u0412\u044B\u0445\u043E\u0434" },
        { "Music widget", "\u041C\u0443\u0437\u044B\u043A\u0430\u043B\u044C\u043D\u044B\u0439 \u0432\u0438\u0434\u0436\u0435\u0442" },
        { "Preview: ", "\u041F\u0440\u0435\u0432\u044C\u044E: " },
        { "vinyl record", "\u0432\u0438\u043D\u0438\u043B\u043E\u0432\u0430\u044F \u043F\u043B\u0430\u0441\u0442\u0438\u043D\u043A\u0430" },
        { "square", "\u043A\u0432\u0430\u0434\u0440\u0430\u0442" },
        { "Volume of", "\u0413\u0440\u043E\u043C\u043A\u043E\u0441\u0442\u044C:" },
        { "compact disc", "\u043A\u043E\u043C\u043F\u0430\u043A\u0442-\u0434\u0438\u0441\u043A" },
        { "Resize widget", "\u0418\u0437\u043C\u0435\u043D\u0438\u0442\u044C \u0440\u0430\u0437\u043C\u0435\u0440 \u0432\u0438\u0434\u0436\u0435\u0442\u0430" },
        { "Move widget", "\u041F\u0435\u0440\u0435\u043C\u0435\u0441\u0442\u0438\u0442\u044C \u0432\u0438\u0434\u0436\u0435\u0442" },
        { "CD side: ", "\u0421\u0442\u043E\u0440\u043E\u043D\u0430 CD: " },
        { "Cover filter: ", "\u0424\u0438\u043B\u044C\u0442\u0440 \u043E\u0431\u043B\u043E\u0436\u043A\u0438: " },
        { "no filter", "\u043D\u0435\u0442" },
        { "sharp", "\u0440\u0435\u0437\u043A\u043E\u0441\u0442\u044C" },
        { "vivid", "\u044F\u0440\u043A\u0430\u044F" },
        { "black and white", "\u0447\u0451\u0440\u043D\u043E-\u0431\u0435\u043B\u0430\u044F" },
        { "sepia", "\u0441\u0435\u043F\u0438\u044F" },
        { "warm", "\u0442\u0451\u043F\u043B\u0430\u044F" },
        { "cool", "\u0445\u043E\u043B\u043E\u0434\u043D\u0430\u044F" },
        { "vintage", "\u0432\u0438\u043D\u0442\u0430\u0436" },
    };

    string L(string en)
    {
        string r;
        if (str.ContainsKey("lang") && str["lang"] == "ru" && RuText.TryGetValue(en, out r)) return r;
        return en;
    }

    // texts that live on the widget itself (settings are rebuilt when the language changes)
    void UpdateTexts()
    {
        try
        {
            floatBtn.ToolTip = floating ? L("Floating above windows (click to put it back on the desktop)") : L("Click to float above windows");
            volText.ToolTip = L("Double-click to type a value");
            if (trayHs != null) TrayCmd(1);
            UpdateVolTargetUi();
            UpdateUiTexts();
            UpdateModeButtons();
        }
        catch (Exception ex) { Log("texts: " + ex.Message); }
    }

    // ---------------- settings window (follows the widget style) ----------------
    void ShowSettings()
    {
        if (setWin != null) { setWin.Activate(); return; }
        Window w = new Window();
        w.Title = L("Widget settings");
        w.Resources[typeof(CheckBox)] = CircleCheckStyle();
        w.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] = ScrollStyle();
        w.Width = 360;
        w.SizeToContent = SizeToContent.Height;
        w.MaxHeight = SystemParameters.WorkArea.Height - 20;
        w.ResizeMode = ResizeMode.NoResize;
        w.Topmost = true;
        w.WindowStartupLocation = WindowStartupLocation.CenterScreen;

        StackPanel sp = new StackPanel();
        sp.Margin = new Thickness(14);
        colorBoxes.Clear(); colorChecks.Clear(); colorSwatches.Clear();

        Button langBtn = new Button();
        langBtn.Margin = new Thickness(0, 0, 0, 10);
        langBtn.Content = str["lang"] == "ru" ? "\u042F\u0437\u044B\u043A: \u0420\u0443\u0441\u0441\u043A\u0438\u0439" : "Language: English";
        langBtn.Click += delegate
        {
            str["lang"] = str["lang"] == "ru" ? "en" : "ru";
            SaveCfg(); UpdateTexts();
            setWin.Close(); ShowSettings();
        };
        sp.Children.Add(langBtn);
        AddSlider(sp, "radius", L("Corner radius"), 0, 60);
        AddSlider(sp, "opacity", L("Background opacity %"), 0, 100);
        AddSlider(sp, "btnRadius", L("Button corner radius"), 0, 30);
        AddColorRow(sp, "bg", L("Background color (code or palette)"));
        AddColorRow(sp, "btn", L("Button color (code or palette)"));
        AddColorRow(sp, "vol", L("Volume slider color (code or palette)"), false);

        Button cdSideBtn = new Button();
        cdSideBtn.Margin = new Thickness(0, 4, 0, 0);
        Action showSide = delegate { cdSideBtn.Content = L("CD side: ") + (num["cdSide"] == 1 ? "B" : "A"); };
        showSide();
        cdSideBtn.Click += delegate { num["cdSide"] = num["cdSide"] == 1 ? 0 : 1; showSide(); Apply(); };
        sp.Children.Add(cdSideBtn);

        Button coverFilterBtn = new Button();
        coverFilterBtn.Margin = new Thickness(0, 4, 0, 0);
        string[] fltNames = { "no filter", "sharp", "vivid", "black and white", "sepia", "warm", "cool", "vintage" };
        Action showFlt = delegate { coverFilterBtn.Content = L("Cover filter: ") + L(fltNames[(int)num["coverFilter"]]); };
        showFlt();
        coverFilterBtn.Click += delegate { num["coverFilter"] = (((int)num["coverFilter"]) + 1) % fltNames.Length; showFlt(); Apply(); };
        sp.Children.Add(coverFilterBtn);

        Button fitBtn = new Button();
        fitBtn.Margin = new Thickness(0, 4, 0, 6);
        Action showFit = delegate
        {
            int fv = (int)num["coverFit"];
            fitBtn.Content = L("Cover picture: ") + (fv == 1 ? L("fill (crop)") : (fv == 2 ? L("stretch") : L("fit whole")));
        };
        showFit();
        fitBtn.Click += delegate { num["coverFit"] = (((int)num["coverFit"]) + 1) % 3; showFit(); Apply(); };
        sp.Children.Add(fitBtn);

        // background picture
        sp.Children.Add(MakeText(L("Background picture"), false));
        StackPanel imgRow = new StackPanel();
        imgRow.Orientation = Orientation.Horizontal;
        imgRow.Margin = new Thickness(0, 4, 0, 6);
        Button pick = new Button(); pick.Content = L("Choose picture..."); pick.Margin = new Thickness(0, 0, 6, 0);
        Button clear = new Button(); clear.Content = L("Remove");
        pick.Click += delegate
        {
            Microsoft.Win32.OpenFileDialog dlg = new Microsoft.Win32.OpenFileDialog();
            dlg.Filter = L("Pictures") + " (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif";
            setWin.Topmost = false;
            bool? ok = dlg.ShowDialog(setWin);
            setWin.Topmost = true;
            if (ok == true) { str["bgImage"] = dlg.FileName; Apply(); }
        };
        clear.Click += delegate { str["bgImage"] = ""; Apply(); };
        imgRow.Children.Add(pick); imgRow.Children.Add(clear);
        sp.Children.Add(imgRow);
        AddSlider(sp, "imgOpacity", L("Picture opacity %"), 0, 100);

        tbSize = new Button(); tbSize.Margin = new Thickness(0, 6, 0, 0);
        tbSize.Click += delegate { SetMode(mode == "size" ? "none" : "size"); };
        sp.Children.Add(tbSize);
        sp.Children.Add(MakeText(L("Hover a button, then drag its edges or corners like a window. Top and bottom edges work separately."), true));
        tbPos = new Button();
        tbPos.Click += delegate { SetMode(mode == "pos" ? "none" : "pos"); };
        sp.Children.Add(tbPos);
        sp.Children.Add(MakeText(L("Drag any button to put it where you like. Turning one mode on turns the other off."), true));
        Button rb = new Button(); rb.Content = L("Reset buttons (size and position)");
        rb.Click += delegate { ResetSizes(); ResetPositions(); Apply(); };
        sp.Children.Add(rb);

        CheckBox cbw = new CheckBox();
        cbw.Content = MakeText(L("Mouse wheel over the volume panel changes volume (1% per step)"), false);
        cbw.IsChecked = num["volWheel"] == 1;
        cbw.Margin = new Thickness(0, 12, 0, 4);
        cbw.Click += delegate { num["volWheel"] = cbw.IsChecked == true ? 1 : 0; };
        CheckBox cba = new CheckBox();
        cba.Content = MakeText(L("Start with Windows"), false);
        cba.IsChecked = File.Exists(StartupLnk);
        cba.Margin = new Thickness(0, 4, 0, 8);
        cba.Click += delegate { SetAutostart(cba.IsChecked == true); };
        sp.Children.Add(cbw); sp.Children.Add(cba);
        CheckBox cbj = new CheckBox();
        cbj.Content = MakeText(L("Jelly buttons (springy push and return)"), false);
        cbj.IsChecked = num["jelly"] == 1;
        cbj.Margin = new Thickness(0, 0, 0, 8);
        cbj.Click += delegate { num["jelly"] = cbj.IsChecked == true ? 1 : 0; };
        sp.Children.Add(cbj);
        CheckBox cbe = new CheckBox();
        cbe.Content = MakeText(L("Equalizer (when there is no background picture)"), false);
        cbe.IsChecked = num["eq"] == 1;
        cbe.Margin = new Thickness(0, 0, 0, 8);
        cbe.Click += delegate { num["eq"] = cbe.IsChecked == true ? 1 : 0; };
        sp.Children.Add(cbe);
        CheckBox cbt = new CheckBox();
        cbt.Content = MakeText(L("Click through the empty parts of the widget"), false);
        cbt.IsChecked = num["clickThru"] == 1;
        cbt.Margin = new Thickness(0, 0, 0, 8);
        cbt.Click += delegate { num["clickThru"] = cbt.IsChecked == true ? 1 : 0; ApplyClickThru(); };
        sp.Children.Add(cbt);

        UniformGrid ug = new UniformGrid();
        ug.Columns = 2;
        Button rc = new Button(); rc.Content = L("Return to corner"); rc.Margin = new Thickness(0, 0, 4, 0);
        rc.Click += delegate { MoveToCorner(); };
        Button ra = new Button(); ra.Content = L("Reset everything"); ra.Margin = new Thickness(4, 0, 0, 0);
        ra.Click += delegate { ResetAll(); };
        ug.Children.Add(rc); ug.Children.Add(ra);
        sp.Children.Add(ug);

        TextBlock credit = new TextBlock();
        credit.Text = "Made by Klodnf";
        credit.FontSize = 10; credit.Opacity = 0.3;
        credit.HorizontalAlignment = HorizontalAlignment.Center;
        credit.Margin = new Thickness(0, 12, 0, 2);
        sp.Children.Add(credit);

        ScrollViewer sv = new ScrollViewer();
        sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        sv.Content = sp;
        Grid.SetRow(sv, 1);

        // own title bar in the style of the settings instead of the white system one
        Grid rootGrid = new Grid();
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid titleBar = new Grid();
        titleBar.Height = 38;
        titleBar.Background = Brushes.Transparent;
        System.Windows.Controls.Image titleIcon = new System.Windows.Controls.Image();
        titleIcon.Source = GearIcon();
        titleIcon.Width = 22; titleIcon.Height = 22;
        titleIcon.HorizontalAlignment = HorizontalAlignment.Left;
        titleIcon.Margin = new Thickness(12, 0, 0, 0);
        RenderOptions.SetBitmapScalingMode(titleIcon, BitmapScalingMode.HighQuality);
        TextBlock titleText = new TextBlock();
        titleText.Text = L("Widget settings");
        titleText.FontSize = 13; titleText.FontWeight = FontWeights.SemiBold;
        titleText.VerticalAlignment = VerticalAlignment.Center;
        titleText.Margin = new Thickness(42, 0, 0, 0);
        Border closeBox = new Border();
        closeBox.Width = 46;
        closeBox.HorizontalAlignment = HorizontalAlignment.Right;
        closeBox.Background = Brushes.Transparent;
        closeBox.Cursor = System.Windows.Input.Cursors.Hand;
        TextBlock closeGlyph = new TextBlock();
        closeGlyph.FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets");
        closeGlyph.Text = "\uE8BB"; closeGlyph.FontSize = 11;
        closeGlyph.HorizontalAlignment = HorizontalAlignment.Center;
        closeGlyph.VerticalAlignment = VerticalAlignment.Center;
        closeBox.Child = closeGlyph;
        closeBox.MouseEnter += delegate { closeBox.Background = new SolidColorBrush(Color.FromArgb(150, 220, 50, 50)); };
        closeBox.MouseLeave += delegate { closeBox.Background = Brushes.Transparent; };
        closeBox.MouseLeftButtonUp += delegate { w.Close(); };
        System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(closeBox, true);
        setSep = new Border();
        setSep.Height = 1;
        setSep.VerticalAlignment = VerticalAlignment.Bottom;
        titleBar.Children.Add(titleIcon);
        titleBar.Children.Add(titleText);
        titleBar.Children.Add(setSep);
        titleBar.Children.Add(closeBox);
        Grid.SetRow(titleBar, 0);
        rootGrid.Children.Add(titleBar);
        rootGrid.Children.Add(sv);
        setOuter = new Border();
        setOuter.BorderThickness = new Thickness(1);
        setOuter.Child = rootGrid;
        w.WindowStyle = WindowStyle.None;
        System.Windows.Shell.WindowChrome.SetWindowChrome(w, new System.Windows.Shell.WindowChrome
        {
            CaptionHeight = 38,
            ResizeBorderThickness = new Thickness(0),
            GlassFrameThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            UseAeroCaptionButtons = false
        });
        w.Icon = GearIcon();
        w.Content = setOuter;
        w.Closed += delegate
        {
            setWin = null; tbSize = null; tbPos = null;
            if (mode == "size" || mode == "pos") SetMode("none");
            SaveCfg();
        };
        setWin = w;
        UpdateModeButtons();
        ThemeSettings();
        w.Show();
    }

    // the gear icon of the settings window (128x128 PNG, transparent background)
    const string GearPngB64 = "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";

    static BitmapSource GearIcon()
    {
        if (gearImg == null)
        {
            BitmapImage b = new BitmapImage();
            b.BeginInit();
            b.CacheOption = BitmapCacheOption.OnLoad;
            b.StreamSource = new MemoryStream(Convert.FromBase64String(GearPngB64));
            b.EndInit();
            b.Freeze();
            gearImg = b;
        }
        return gearImg;
    }

    // thin rounded scroll bar that follows the colors of the settings
    static Style ScrollStyle()
    {
        string x = "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>"
          + "<Setter Property='Width' Value='9'/><Setter Property='MinWidth' Value='9'/>"
          + "<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>"
          + "<Grid Background='Transparent'>"
          + "<Track x:Name='PART_Track' IsDirectionReversed='True'>"
          + "<Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Focusable='False'>"
          + "<RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton>"
          + "<Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Focusable='False'>"
          + "<RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.IncreaseRepeatButton>"
          + "<Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'>"
          + "<Border Margin='1,2,1,2' CornerRadius='4' Background='{DynamicResource ScrollThumb}'/>"
          + "</ControlTemplate></Thumb.Template></Thumb></Track.Thumb>"
          + "</Track></Grid></ControlTemplate></Setter.Value></Setter></Style>";
        return (Style)XamlReader.Parse(x);
    }

    // round check marks (a ring, with a dot inside when checked)
    static Style CircleCheckStyle()
    {
        string x = "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='CheckBox'>"
          + "<Setter Property='Cursor' Value='Hand'/>"
          + "<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'>"
          + "<Grid Background='Transparent'>"
          + "<Grid.ColumnDefinitions><ColumnDefinition Width='Auto'/><ColumnDefinition Width='*'/></Grid.ColumnDefinitions>"
          + "<Grid Width='18' Height='18' Margin='0,1,9,0' VerticalAlignment='Top'>"
          + "<Ellipse x:Name='Ring' Stroke='{TemplateBinding Foreground}' StrokeThickness='1.6' Opacity='0.75'/>"
          + "<Ellipse x:Name='Dot' Margin='4.5' Fill='{TemplateBinding Foreground}' Visibility='Collapsed'/>"
          + "</Grid>"
          + "<ContentPresenter Grid.Column='1' VerticalAlignment='Center'/>"
          + "</Grid>"
          + "<ControlTemplate.Triggers>"
          + "<Trigger Property='IsChecked' Value='True'><Setter TargetName='Dot' Property='Visibility' Value='Visible'/></Trigger>"
          + "<Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Ring' Property='Opacity' Value='1'/></Trigger>"
          + "</ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>";
        return (Style)XamlReader.Parse(x);
    }

    static TextBlock MakeText(string text, bool hint)
    {
        TextBlock t = new TextBlock();
        t.Text = text;
        t.TextWrapping = TextWrapping.Wrap;
        if (hint) { t.Tag = "hint"; t.Margin = new Thickness(0, 4, 0, 8); }
        return t;
    }

    void AddSlider(StackPanel sp, string key, string label, double min, double max)
    {
        TextBlock t = MakeText(label + ": " + (int)num[key], false);
        Slider sl = new Slider();
        StyleSlider(sl, false);
        sl.Minimum = min; sl.Maximum = max; sl.Value = num[key];
        sl.Margin = new Thickness(0, 0, 0, 8);
        sl.ValueChanged += delegate
        {
            num[key] = sl.Value;
            t.Text = label + ": " + (int)sl.Value;
            Apply();
        };
        sp.Children.Add(t); sp.Children.Add(sl);
    }

    string GetColorStr(string key) { return str[key]; }

    void AddColorRow(StackPanel sp, string key, string label, bool withMatch = true)
    {
        sp.Children.Add(MakeText(label, false));
        StackPanel row = new StackPanel();
        row.Orientation = Orientation.Horizontal;
        row.Margin = new Thickness(0, 2, 0, 6);

        Border sw = new Border();
        sw.Width = 28; sw.Height = 24;
        sw.BorderBrush = Brushes.Gray; sw.BorderThickness = new Thickness(1);
        sw.Margin = new Thickness(0, 0, 6, 0);
        Color c0;
        if (TryColor(GetColorStr(key), out c0)) sw.Background = new SolidColorBrush(c0);

        TextBox tb = new TextBox();
        tb.Width = 110;
        tb.VerticalContentAlignment = VerticalAlignment.Center;
        tb.Text = GetColorStr(key);
        Button pb = new Button(); pb.Content = L("Palette..."); pb.Margin = new Thickness(6, 0, 0, 0);

        CheckBox cb = null;
        if (withMatch)
        {
            cb = new CheckBox();
            cb.Content = MakeText(L("Match cover color"), false);
            cb.IsChecked = num[key + "Auto"] == 1;
            cb.Margin = new Thickness(0, 0, 0, 8);
            cb.Click += delegate { num[key + "Auto"] = cb.IsChecked == true ? 1 : 0; Apply(); };
            colorChecks[key] = cb;
        }

        colorBoxes[key] = tb; colorSwatches[key] = sw;
        tb.TextChanged += delegate
        {
            Color c;
            if (!TryColor(tb.Text, out c)) return;
            str[key] = tb.Text;
            sw.Background = new SolidColorBrush(c);
            Apply();
        };
        pb.Click += delegate { PickColor(key); };

        row.Children.Add(sw); row.Children.Add(tb); row.Children.Add(pb);
        sp.Children.Add(row);

        WrapPanel wp = new WrapPanel();
        wp.Margin = new Thickness(0, 0, 0, 4);
        foreach (string hx in Presets)
        {
            string hex = hx;
            Border pbx = new Border();
            pbx.Width = 22; pbx.Height = 22;
            pbx.CornerRadius = new CornerRadius(5);
            pbx.Margin = new Thickness(0, 0, 4, 4);
            pbx.BorderBrush = Brushes.Gray; pbx.BorderThickness = new Thickness(1);
            pbx.Cursor = Cursors.Hand;
            Color pc;
            if (TryColor(hex, out pc)) pbx.Background = new SolidColorBrush(pc);
            pbx.MouseLeftButtonDown += delegate
            {
                if (cb != null) { num[key + "Auto"] = 0; cb.IsChecked = false; }
                tb.Text = hex;
            };
            wp.Children.Add(pbx);
        }
        sp.Children.Add(wp);
        if (cb != null) sp.Children.Add(cb);
    }

    // standard Windows color palette; WinForms is only loaded when this is used
    void PickColor(string key)
    {
        try
        {
            System.Windows.Forms.ColorDialog dlg = new System.Windows.Forms.ColorDialog();
            dlg.FullOpen = true;
            dlg.AnyColor = true;
            try { dlg.Color = System.Drawing.ColorTranslator.FromHtml(GetColorStr(key)); } catch { }
            setWin.Topmost = false;
            System.Windows.Forms.DialogResult r = dlg.ShowDialog();
            setWin.Topmost = true;
            if (r == System.Windows.Forms.DialogResult.OK)
            {
                num[key + "Auto"] = 0;
                if (colorChecks.ContainsKey(key)) colorChecks[key].IsChecked = false;
                colorBoxes[key].Text = string.Format("#{0:X2}{1:X2}{2:X2}", dlg.Color.R, dlg.Color.G, dlg.Color.B);
            }
            dlg.Dispose();
        }
        catch (Exception ex)
        {
            Log("palette: " + ex.Message);
            try { setWin.Topmost = true; } catch { }
        }
    }

    // the settings window takes the widget's colors and button style
    void ThemeSettings()
    {
        if (setWin == null) return;
        Color bg = CurrentBg();
        Color bc = CurrentBtn();
        Brush fg = ReadableOn(bg);
        Brush btnFg = (num["btnAuto"] == 1 && coverCol.HasValue) ? ReadableOn(bc) : Brushes.White;
        SolidColorBrush winBg = new SolidColorBrush(Color.FromRgb(bg.R, bg.G, bg.B));
        SolidColorBrush btnBg = new SolidColorBrush(bc);
        SolidColorBrush field = new SolidColorBrush(Color.FromRgb((byte)(bg.R * 0.7), (byte)(bg.G * 0.7), (byte)(bg.B * 0.7)));
        bool lightBg = (0.299 * bg.R + 0.587 * bg.G + 0.114 * bg.B) > 150;
        byte tc = lightBg ? (byte)0 : (byte)255;
        SolidColorBrush track = new SolidColorBrush(Color.FromArgb(70, tc, tc, tc));
        setWin.Background = winBg;
        setWin.Foreground = fg;
        if (setOuter != null) setOuter.BorderBrush = track;
        if (setSep != null) setSep.Background = track;
        setWin.Resources["ScrollThumb"] = new SolidColorBrush(Color.FromArgb(130, tc, tc, tc));
        ThemeWalk(setWin.Content as DependencyObject, fg, btnFg, btnBg, field, track);
    }

    void ThemeWalk(DependencyObject d, Brush fg, Brush btnFg, Brush btnBg, Brush field, Brush track)
    {
        if (d == null) return;
        foreach (object o in LogicalTreeHelper.GetChildren(d))
        {
            DependencyObject c = o as DependencyObject;
            if (c == null) continue;
            Button b = c as Button;
            TextBox tb = c as TextBox;
            TextBlock t = c as TextBlock;
            Slider sl = c as Slider;
            if (b != null) { if (btnStyle != null) b.Style = btnStyle; b.Background = btnBg; b.Foreground = btnFg; b.MinHeight = 28; }
            else if (tb != null) { tb.Background = field; tb.Foreground = fg; }
            else if (t != null) { t.Foreground = fg; if ("hint".Equals(t.Tag)) t.Opacity = 0.6; }
            else if (sl != null) { sl.Foreground = btnBg; sl.Background = track; }
            else if (c is CheckBox) ((CheckBox)c).Foreground = fg;
            ThemeWalk(c, fg, btnFg, btnBg, field, track);
        }
    }

    // ---------------- tray icon (click: show the widget in the corner above windows; click again: put it back; right click: Exit) ----------------
    const int WM_TRAY = 0x8001;
    int wmTaskbar;
    IntPtr trayWnd = IntPtr.Zero, trayIcon = IntPtr.Zero;
    HwndSource trayHs;
    bool trayShown, sFloat;
    int sPx, sPy;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct NID
    {
        public int cbSize; public IntPtr hWnd; public int uID; public int uFlags; public int uCallbackMessage; public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        public int dwState; public int dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
        public int uVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
        public int dwInfoFlags; public Guid guidItem; public IntPtr hBalloonIcon;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct ICONINFO { public bool fIcon; public int xHotspot; public int yHotspot; public IntPtr hbmMask; public IntPtr hbmColor; }
    [DllImport("shell32.dll", EntryPoint = "Shell_NotifyIconW", CharSet = CharSet.Unicode)] static extern bool ShellNotify(int msg, ref NID d);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string s);
    [DllImport("user32.dll")] static extern IntPtr CreateIconIndirect(ref ICONINFO ii);
    [DllImport("gdi32.dll")] static extern IntPtr CreateBitmap(int w, int h, int planes, int bpp, byte[] bits);
    [DllImport("user32.dll")] static extern IntPtr CreatePopupMenu();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool AppendMenuW(IntPtr m, int flags, IntPtr id, string text);
    [DllImport("user32.dll")] static extern int TrackPopupMenu(IntPtr m, int flags, int x, int y, int reserved, IntPtr hwnd, IntPtr rc);
    [DllImport("user32.dll")] static extern bool DestroyMenu(IntPtr m);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);

    void TrayCmd(int cmd)
    {
        NID d = new NID();
        d.cbSize = Marshal.SizeOf(typeof(NID));
        d.hWnd = trayWnd; d.uID = 1; d.uFlags = 7; d.uCallbackMessage = WM_TRAY;
        d.hIcon = trayIcon; d.szTip = L("Music widget") + (clickAll ? " (" + L("click-through") + ")" : "");
        ShellNotify(cmd, ref d);
    }

    IntPtr MakeIcon()
    {
        DrawingVisual dv = new DrawingVisual();
        using (DrawingContext dc = dv.RenderOpen())
        {
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(58, 58, 58)), null, new Rect(1, 1, 30, 30), 7, 7);
            FormattedText ft = new FormattedText("\u266A", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI Symbol"), 22, Brushes.White, 1.0);
            dc.DrawText(ft, new Point(16 - ft.Width / 2, 16 - ft.Height / 2));
        }
        RenderTargetBitmap rt = new RenderTargetBitmap(32, 32, 96, 96, PixelFormats.Pbgra32);
        rt.Render(dv);
        byte[] buf = new byte[32 * 32 * 4];
        rt.CopyPixels(buf, 128, 0);
        ICONINFO ii = new ICONINFO();
        ii.fIcon = true;
        ii.hbmColor = CreateBitmap(32, 32, 1, 32, buf);
        ii.hbmMask = CreateBitmap(32, 32, 1, 1, new byte[128]);
        return CreateIconIndirect(ref ii);
    }

    // the tray icon talks to its own hidden window, so the widget window never takes focus or jumps in the z-order
    void InitTray()
    {
        try
        {
            HwndSourceParameters hp = new HwndSourceParameters("MusicWidgetTray", 0, 0);
            hp.WindowStyle = unchecked((int)0x80000000);
            hp.ExtendedWindowStyle = 0x80;
            hp.PositionX = -32000; hp.PositionY = -32000;
            trayHs = new HwndSource(hp);
            trayWnd = trayHs.Handle;
            trayHs.AddHook(TrayHook);
            wmTaskbar = RegisterWindowMessage("TaskbarCreated");
            trayIcon = MakeIcon();
            TrayCmd(0);
            win.Closed += delegate { TrayCmd(2); try { trayHs.Dispose(); } catch { } };
        }
        catch (Exception ex) { Log("tray: " + ex.Message); }
    }

    IntPtr TrayHook(IntPtr h, int msg, IntPtr wp, IntPtr lp, ref bool handled)
    {
        if (msg == WM_TRAY)
        {
            int ev = (int)(lp.ToInt64() & 0xFFFF);
            if (ev == 0x0202) { TrayToggle(); handled = true; }
            else if (ev == 0x0205) { TrayMenu(); handled = true; }
        }
        else if (wmTaskbar != 0 && msg == wmTaskbar) TrayCmd(0);   // explorer restarted
        return IntPtr.Zero;
    }

    void TrayMenu()
    {
        IntPtr m = CreatePopupMenu();
        AppendMenuW(m, 0, new IntPtr(1), L("Settings"));
        AppendMenuW(m, clickAll ? 8 : 0, new IntPtr(2), L("Click through everything"));
        AppendMenuW(m, 0x800, IntPtr.Zero, null);
        AppendMenuW(m, 0, new IntPtr(3), L("Exit"));
        SetForegroundWindow(trayWnd);
        int cmd = TrackPopupMenu(m, 0x100 | 0x20 | 0x8, Desk.CursorX(), Desk.CursorY(), 0, trayWnd, IntPtr.Zero);
        DestroyMenu(m);
        if (cmd == 1) ShowSettings();
        else if (cmd == 2) { clickAll = !clickAll; ApplyClickThru(); }
        else if (cmd == 3)
        {
            if (trayShown) TrayToggle();
            SaveCfg();
            win.Close();
        }
    }

    void TrayToggle()
    {
        if (!trayShown)
        {
            trayShown = true; sPx = px; sPy = py; sFloat = floating;
            int cx, cy;
            CornerPos(SystemParameters.WorkArea, (int)(EdgeGap * scale), (int)(num["w"] * scale), (int)(num["h"] * scale), out cx, out cy);
            px = cx - (int)(PadL * scale); py = cy - (int)(PadT * scale);
            floating = true;
        }
        else
        {
            trayShown = false; px = sPx; py = sPy; floating = sFloat;
        }
        floatBtn.Content = floating ? "\uE840" : "\uE8A7";
        UpdateTexts();
        ClampPos(); SettleZ(); PlaceWidget();
    }

    // ---------------- first start from another folder: put the program into C:\widget ----------------
    const string InstallDir = @"C:\widget";

    // started from another folder: the program quietly copies itself into C:\widget, starts the copy and exits (no questions asked)
    static bool TryInstall()
    {
        try
        {
            string exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe)) return false;
            foreach (string a in Environment.GetCommandLineArgs()) if (a == "--no-install") return false;
            if (!string.Equals(Path.GetExtension(exe), ".exe", StringComparison.OrdinalIgnoreCase)) return false;
            if (string.Equals(Path.GetFileNameWithoutExtension(exe), "dotnet", StringComparison.OrdinalIgnoreCase)) return false;
            string dir = Path.GetDirectoryName(exe).TrimEnd('\\');
            if (string.Equals(dir, InstallDir, StringComparison.OrdinalIgnoreCase)) return false;

            string target = Path.Combine(InstallDir, "music-widget.exe");
            if (File.Exists(target))
            {
                FileInfo fa = new FileInfo(exe), fb = new FileInfo(target);
                if (fa.Length == fb.Length && fa.LastWriteTimeUtc == fb.LastWriteTimeUtc)
                {
                    // the same version is already installed: just start it (if it is not running)
                    if (Process.GetProcessesByName("music-widget").Length == 0)
                        Process.Start(new ProcessStartInfo(target) { UseShellExecute = true, WorkingDirectory = InstallDir });
                    return true;
                }
            }

            int me = Process.GetCurrentProcess().Id;
            foreach (Process p in Process.GetProcessesByName("music-widget"))
            {
                if (p.Id == me) continue;
                try { p.Kill(); p.WaitForExit(4000); } catch { }
            }
            Directory.CreateDirectory(InstallDir);
            Exception last = null;
            for (int i = 0; i < 10; i++)
            {
                try { File.Copy(exe, target, true); last = null; break; }
                catch (Exception ex) { last = ex; Thread.Sleep(300); }
            }
            if (last != null) throw last;
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true, WorkingDirectory = InstallDir });
            return true;
        }
        catch (Exception ex)
        {
            Log("install: " + ex.Message);   // no window: the widget just runs from where it is
            return false;
        }
    }

    // ---------------- entry point ----------------
    [STAThread]
    static void Main()
    {
        if (TryInstall()) return;
        bool created;
        using (Mutex mtx = new Mutex(true, "MusicWidgetDesktop_single_instance", out created))
        {
            if (!created) return;

            // at logon: wait until the desktop shell is running
            for (int i = 0; i < 60 && Process.GetProcessesByName("explorer").Length == 0; i++) Thread.Sleep(1000);

            Application app = new Application();
            app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e)
            {
                Log("unhandled: " + e.Exception);
                e.Handled = true;
            };
            MusicWidget w = new MusicWidget();
            app.Run(w.Win);
        }
    }
}
