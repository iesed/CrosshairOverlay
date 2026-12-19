using System.Globalization;
using System.IO;
using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

namespace CrosshairOverlay;

internal static class Program
{
    private const string InstanceMutexName = @"Local\CrosshairOverlay.SingleInstance.1.2";
    private const string ShowSettingsEventName = @"Local\CrosshairOverlay.ShowSettings.1.2";

    [STAThread]
    public static void Main()
    {
        NativeMethods.TryEnablePerMonitorV2();
        using var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSettingsEventName);
        bool createdNew;
        using var mutex = new Mutex(true, InstanceMutexName, out createdNew);
        if (!createdNew)
        {
            try { showEvent.Set(); } catch { }
            return;
        }
        try
        {
            var app = new OverlayApp();
            app.InitializeComponent(showEvent);
            app.Run();
        }
        finally
        {
            try { mutex.ReleaseMutex(); } catch { }
        }
    }
}

internal sealed class OverlayApp : Application
{
    private EventWaitHandle? _showEvent;

    public void InitializeComponent(EventWaitHandle showEvent)
    {
        _showEvent = showEvent;
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        Theme.Initialize(Resources);
        var listener = new Thread(ListenForShowRequests) { IsBackground = true, Name = "CrosshairOverlay.ShowSettings" };
        listener.Start();
    }

    private void ListenForShowRequests()
    {
        var signal = _showEvent;
        if (signal == null) return;
        while (true)
        {
            try { signal.WaitOne(); }
            catch (ObjectDisposedException) { break; }
            try
            {
                Dispatcher.BeginInvoke(new Action(() => (MainWindow as MainWindow)?.RestoreSettingsWindow()), DispatcherPriority.Input);
            }
            catch { }
        }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var window = new MainWindow();
        MainWindow = window;
        window.Show();
    }
}

internal static class NativeMethods
{
    public const int GWL_EXSTYLE = -20;
    public const long WS_EX_TRANSPARENT = 0x00000020L;
    public const long WS_EX_TOOLWINDOW = 0x00000080L;
    public const long WS_EX_APPWINDOW = 0x00040000L;
    public const long WS_EX_LAYERED = 0x00080000L;
    public const long WS_EX_NOACTIVATE = 0x08000000L;
    public static readonly IntPtr HWND_TOPMOST = new(-1);
    public const uint SWP_NOSIZE = 0x0001;
    public const uint SWP_NOMOVE = 0x0002;
    public const uint SWP_NOZORDER = 0x0004;
    public const uint SWP_NOACTIVATE = 0x0010;
    public const uint SWP_SHOWWINDOW = 0x0040;
    public const uint SWP_NOOWNERZORDER = 0x0200;
    public const int WM_HOTKEY = 0x0312;
    public const int WM_DISPLAYCHANGE = 0x007E;
    public const int WM_DPICHANGED = 0x02E0;
    public const int WM_MOUSEACTIVATE = 0x0021;
    public const int WM_NCHITTEST = 0x0084;
    public const int MA_NOACTIVATE = 3;
    public const int HTTRANSPARENT = -1;
    public const uint MOD_ALT = 0x0001;
    public const uint MOD_CONTROL = 0x0002;
    public const uint MOD_SHIFT = 0x0004;
    public const uint MOD_WIN = 0x0008;
    public const uint MOD_NOREPEAT = 0x4000;
    public const uint MONITORINFOF_PRIMARY = 1;
    public const int SM_CXSCREEN = 0;
    public const int SM_CYSCREEN = 1;
    public static readonly IntPtr DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = new(-4);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetProcessDpiAwarenessContext(IntPtr value);

    [DllImport("shcore.dll")]
    public static extern int SetProcessDpiAwareness(int value);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetProcessDPIAware();

    public static void TryEnablePerMonitorV2()
    {
        try
        {
            if (SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2)) return;
        }
        catch { }
        try
        {
            if (SetProcessDpiAwareness(2) == 0) return;
        }
        catch { }
        try { SetProcessDPIAware(); } catch { }
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    public static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    public static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool BringWindowToTop(IntPtr hWnd);

    [DllImport("dwmapi.dll")]
    public static extern int DwmSetWindowAttribute(IntPtr hWnd, int attribute, ref int value, int size);

    public static void TryDarkTitleBar(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        try
        {
            int enabled = 1;
            if (DwmSetWindowAttribute(hwnd, 20, ref enabled, sizeof(int)) != 0)
                DwmSetWindowAttribute(hwnd, 19, ref enabled, sizeof(int));
            int caption = 0x00221F1A;
            DwmSetWindowAttribute(hwnd, 35, ref caption, sizeof(int));
        }
        catch { }
    }

    public static void ApplyExStyle(IntPtr hwnd, long add, long remove = 0)
    {
        if (hwnd == IntPtr.Zero) return;
        long style = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
        style = (style & ~remove) | add;
        SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(style));
    }

    [DllImport("user32.dll")]
    public static extern int GetSystemMetrics(int index);

    public delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, ref RECT rect, IntPtr data);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc callback, IntPtr data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX info);

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct MONITORINFOEX
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szDevice;
    }
}

internal enum HotkeyAction
{
    ToggleOverlay = 1,
    ToggleSettings = 2,
    Exit = 3
}

internal enum CrosshairShape
{
    Cross,
    TShape,
    DotCross,
    DotOnly
}

internal enum OutlineMode
{
    None,
    Half,
    Full
}

internal sealed class HotkeyDef
{
    public int Modifiers { get; set; }
    public int VirtualKey { get; set; }

    [JsonIgnore]
    public bool IsEmpty => VirtualKey == 0;

    public HotkeyDef Normalized()
    {
        if (VirtualKey is < 1 or > 255) return new HotkeyDef();
        return new HotkeyDef { Modifiers = Modifiers & 15, VirtualKey = VirtualKey };
    }

    public bool SameAs(HotkeyDef? other)
    {
        return other != null && VirtualKey == other.VirtualKey && (Modifiers & 15) == (other.Modifiers & 15);
    }
}

internal sealed class AppConfig
{
    public string Language { get; set; } = "ru";
    public string MonitorDevice { get; set; } = "";
    public bool UseNativeResolution { get; set; } = true;
    public int OverlayWidth { get; set; } = 1920;
    public int OverlayHeight { get; set; } = 1080;
    public HotkeyDef ToggleOverlayHotkey { get; set; } = new();
    public HotkeyDef ToggleSettingsHotkey { get; set; } = new();
    public HotkeyDef ExitHotkey { get; set; } = new();
    public string ActiveProfile { get; set; } = "Default";
    public bool OverlayEnabled { get; set; } = true;
    public string LastSeenVersion { get; set; } = "";
    public string SkippedUpdateVersion { get; set; } = "";

    public void Normalize()
    {
        if (Language != "en" && Language != "ru") Language = "ru";
        MonitorDevice = (MonitorDevice ?? "").Trim();
        LastSeenVersion = (LastSeenVersion ?? "").Trim();
        SkippedUpdateVersion = (SkippedUpdateVersion ?? "").Trim();
        if (string.IsNullOrWhiteSpace(ActiveProfile)) ActiveProfile = "Default";
        if (!UseNativeResolution)
        {
            OverlayWidth = Math.Clamp(OverlayWidth, 320, 16384);
            OverlayHeight = Math.Clamp(OverlayHeight, 320, 16384);
        }
        ToggleOverlayHotkey = (ToggleOverlayHotkey ?? new HotkeyDef()).Normalized();
        ToggleSettingsHotkey = (ToggleSettingsHotkey ?? new HotkeyDef()).Normalized();
        ExitHotkey = (ExitHotkey ?? new HotkeyDef()).Normalized();
    }
}

internal sealed class ProfileData
{
    public string Name { get; set; } = "Default";
    public int Thickness { get; set; } = 3;
    public int Length { get; set; } = 12;
    public int Gap { get; set; } = 0;
    public CrosshairShape Shape { get; set; } = CrosshairShape.Cross;
    public OutlineMode Outline { get; set; } = OutlineMode.Half;
    public bool DotEnabled { get; set; } = false;
    public int DotThickness { get; set; } = 4;
    public string Color { get; set; } = "#FFFF4D4D";
    public string OutlineColor { get; set; } = "#FF000000";

    public static ProfileData Default(string name)
    {
        return new ProfileData { Name = name };
    }

    public void Normalize()
    {
        Name = (Name ?? "").Trim();
        if (Name.Length > 40) Name = Name[..40].Trim();
        Thickness = Math.Clamp(Thickness, 1, 20);
        Length = Math.Clamp(Length, 1, 100);
        Gap = Math.Clamp(Gap, 0, 50);
        DotThickness = Math.Clamp(DotThickness, 1, 20);
        if (Shape == CrosshairShape.DotCross)
        {
            Shape = CrosshairShape.Cross;
            DotEnabled = true;
        }
        if (Shape == CrosshairShape.DotOnly) DotEnabled = true;
        if (Shape != CrosshairShape.Cross && Shape != CrosshairShape.TShape && Shape != CrosshairShape.DotOnly)
            Shape = CrosshairShape.Cross;
        if (!Enum.IsDefined(typeof(OutlineMode), Outline)) Outline = OutlineMode.Half;
        Color = ColorUtil.NormalizeHex(Color, "#FFFF4D4D");
        OutlineColor = ColorUtil.NormalizeHex(OutlineColor, "#FF000000");
    }

    public ProfileData Copy(string name)
    {
        return new ProfileData
        {
            Name = name, Thickness = Thickness, Length = Length, Gap = Gap, Shape = Shape,
            Outline = Outline, DotEnabled = DotEnabled, DotThickness = DotThickness,
            Color = Color, OutlineColor = OutlineColor
        };
    }
}

internal sealed class ProfilesFile
{
    public List<ProfileData> Profiles { get; set; } = new();
}

internal sealed class SharedProfileFile
{
    public string Format { get; set; } = "CrosshairOverlayProfile";
    public int FormatVersion { get; set; } = 1;
    public ProfileData? Profile { get; set; }
}

internal static class ProfileShareCodec
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string Serialize(ProfileData profile)
    {
        return JsonSerializer.Serialize(new SharedProfileFile { Profile = profile.Copy(profile.Name) }, JsonOptions);
    }

    public static ProfileData? Deserialize(string json, out string? error)
    {
        error = null;
        try
        {
            var file = JsonSerializer.Deserialize<SharedProfileFile>(json, JsonOptions);
            if (file == null || !string.Equals(file.Format, "CrosshairOverlayProfile", StringComparison.Ordinal) ||
                file.FormatVersion != 1 || file.Profile == null)
            {
                error = "invalid-format";
                return null;
            }
            var profile = file.Profile;
            profile.Normalize();
            if (string.IsNullOrWhiteSpace(profile.Name)) profile.Name = "Imported profile";
            return profile;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return null;
        }
    }
}

internal static class ColorUtil
{
    public static Color Parse(string? hex, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(hex)) return fallback;
        string s = hex.Trim();
        if (s.StartsWith('#')) s = s[1..];
        if (s.Length == 6) s = "FF" + s;
        if (s.Length != 8) return fallback;
        if (!uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint value)) return fallback;
        return Color.FromArgb((byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value);
    }

    public static string ToHex(Color c)
    {
        return $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";
    }

    public static string NormalizeHex(string? hex, string fallback)
    {
        return ToHex(Parse(hex, Parse(fallback, Colors.Red)));
    }

    public static Color HsvToColor(double h, double s, double v, byte alpha)
    {
        h = ((h % 360) + 360) % 360;
        s = Math.Clamp(s, 0, 1);
        v = Math.Clamp(v, 0, 1);
        double c = v * s;
        double x = c * (1 - Math.Abs((h / 60.0) % 2 - 1));
        double m = v - c;
        double r = 0, g = 0, b = 0;
        if (h < 60) { r = c; g = x; }
        else if (h < 120) { r = x; g = c; }
        else if (h < 180) { g = c; b = x; }
        else if (h < 240) { g = x; b = c; }
        else if (h < 300) { r = x; b = c; }
        else { r = c; b = x; }
        return Color.FromArgb(alpha,
            (byte)Math.Round((r + m) * 255), (byte)Math.Round((g + m) * 255), (byte)Math.Round((b + m) * 255));
    }

    public static void RgbToHsv(Color c, out double h, out double s, out double v)
    {
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double delta = max - min;
        v = max;
        s = max <= 0.00001 ? 0 : delta / max;
        if (delta <= 0.00001) { h = 0; return; }
        if (max == r) h = 60 * (((g - b) / delta) % 6);
        else if (max == g) h = 60 * (((b - r) / delta) + 2);
        else h = 60 * (((r - g) / delta) + 4);
        if (h < 0) h += 360;
    }
}

internal sealed class MonitorInfo
{
    public string DeviceName { get; set; } = "";
    public int Left { get; set; }
    public int Top { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public bool IsPrimary { get; set; }
}

internal static class MonitorService
{
    public static List<MonitorInfo> Enumerate()
    {
        var list = new List<MonitorInfo>();
        try
        {
            NativeMethods.MonitorEnumProc callback = (IntPtr monitor, IntPtr hdc, ref NativeMethods.RECT rect, IntPtr data) =>
            {
                var info = new NativeMethods.MONITORINFOEX
                {
                    cbSize = Marshal.SizeOf<NativeMethods.MONITORINFOEX>(),
                    szDevice = ""
                };
                if (NativeMethods.GetMonitorInfo(monitor, ref info))
                {
                    list.Add(new MonitorInfo
                    {
                        DeviceName = info.szDevice ?? "",
                        Left = info.rcMonitor.Left,
                        Top = info.rcMonitor.Top,
                        Width = info.rcMonitor.Right - info.rcMonitor.Left,
                        Height = info.rcMonitor.Bottom - info.rcMonitor.Top,
                        IsPrimary = (info.dwFlags & NativeMethods.MONITORINFOF_PRIMARY) != 0
                    });
                }
                return true;
            };
            NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero);
            GC.KeepAlive(callback);
        }
        catch { }
        if (list.Count == 0)
        {
            int w = Math.Max(NativeMethods.GetSystemMetrics(NativeMethods.SM_CXSCREEN), 640);
            int h = Math.Max(NativeMethods.GetSystemMetrics(NativeMethods.SM_CYSCREEN), 480);
            list.Add(new MonitorInfo { DeviceName = "", Left = 0, Top = 0, Width = w, Height = h, IsPrimary = true });
        }
        return list.OrderByDescending(m => m.IsPrimary).ThenBy(m => m.Left).ThenBy(m => m.Top).ToList();
    }
}

internal sealed class ConfigStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    public string DataDir { get; }
    public string SettingsFile => Path.Combine(DataDir, "settings.json");
    public string ProfilesFile => Path.Combine(DataDir, "profiles.json");

    public ConfigStore()
    {
        string? over = Environment.GetEnvironmentVariable("CROSSHAIR_OVERLAY_DATA");
        DataDir = !string.IsNullOrWhiteSpace(over)
            ? Path.GetFullPath(over)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CrosshairOverlay");
    }

    public AppConfig LoadSettings(out string? error)
    {
        error = null;
        if (!File.Exists(SettingsFile))
        {
            var fresh = new AppConfig();
            fresh.Normalize();
            return fresh;
        }
        try
        {
            var cfg = JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(SettingsFile, Encoding.UTF8), JsonOptions);
            if (cfg == null) throw new JsonException("Пустой объект настроек.");
            cfg.Normalize();
            return cfg;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            var fallback = new AppConfig();
            fallback.Normalize();
            return fallback;
        }
    }

    public List<ProfileData> LoadProfiles(out string? error)
    {
        error = null;
        if (!File.Exists(ProfilesFile)) return new List<ProfileData> { ProfileData.Default("Default") };
        try
        {
            var file = JsonSerializer.Deserialize<ProfilesFile>(File.ReadAllText(ProfilesFile, Encoding.UTF8), JsonOptions);
            if (file?.Profiles == null) throw new JsonException("В файле нет списка профилей.");
            var list = new List<ProfileData>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int index = 0;
            foreach (var raw in file.Profiles)
            {
                if (raw == null) continue;
                raw.Normalize();
                if (string.IsNullOrWhiteSpace(raw.Name)) raw.Name = "Profile " + (++index);
                string baseName = raw.Name;
                int suffix = 2;
                while (!seen.Add(raw.Name)) raw.Name = baseName + " (" + suffix++ + ")";
                list.Add(raw);
            }
            if (list.Count == 0) list.Add(ProfileData.Default("Default"));
            return list;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return new List<ProfileData> { ProfileData.Default("Default") };
        }
    }

    public string? Save(AppConfig config, List<ProfileData> profiles)
    {
        try
        {
            Directory.CreateDirectory(DataDir);
            string settingsText = JsonSerializer.Serialize(config, JsonOptions);
            string profilesText = JsonSerializer.Serialize(new ProfilesFile { Profiles = profiles }, JsonOptions);
            WriteAtomic(SettingsFile, settingsText);
            WriteAtomic(ProfilesFile, profilesText);
            return null;
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }

    private static void WriteAtomic(string path, string text)
    {
        string temp = path + ".tmp";
        try
        {
            File.WriteAllText(temp, text, new UTF8Encoding(false));
            File.Move(temp, path, true);
        }
        finally
        {
            try { if (File.Exists(temp)) File.Delete(temp); } catch { }
        }
    }

    public string? BackupCorrupt(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            string backup = path + ".broken-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".bak";
            File.Move(path, backup, true);
            return backup;
        }
        catch { return null; }
    }
}

internal sealed class HotkeyManager
{
    private readonly IntPtr _hwnd;
    public HotkeyManager(IntPtr hwnd) { _hwnd = hwnd; }

    public bool TryRegister(HotkeyAction action, HotkeyDef def)
    {
        if (def.IsEmpty) return true;
        uint mods = (uint)(def.Modifiers & 15) | NativeMethods.MOD_NOREPEAT;
        return NativeMethods.RegisterHotKey(_hwnd, (int)action, mods, (uint)def.VirtualKey);
    }

    public void Unregister(HotkeyAction action)
    {
        NativeMethods.UnregisterHotKey(_hwnd, (int)action);
    }

    public void UnregisterAll()
    {
        foreach (HotkeyAction action in Enum.GetValues(typeof(HotkeyAction))) Unregister(action);
    }
}

internal static class Theme
{
    public static readonly FontFamily Font = new("Segoe UI");
    public static readonly SolidColorBrush Bg = Hex("#14161A");
    public static readonly SolidColorBrush Side = Hex("#181B21");
    public static readonly SolidColorBrush Panel = Hex("#1C2027");
    public static readonly SolidColorBrush Card = Hex("#20242C");
    public static readonly SolidColorBrush Card2 = Hex("#272C36");
    public static readonly SolidColorBrush Input = Hex("#111419");
    public static readonly SolidColorBrush Line = Hex("#394252");
    public static readonly SolidColorBrush LineSoft = Hex("#2C333F");
    public static readonly SolidColorBrush Text = Hex("#F2F4F8");
    public static readonly SolidColorBrush Muted = Hex("#9DA7B7");
    public static readonly SolidColorBrush Dim = Hex("#6F7A8C");
    public static readonly SolidColorBrush Accent = Hex("#6EA8FF");
    public static readonly SolidColorBrush AccentHover = Hex("#8AB9FF");
    public static readonly SolidColorBrush AccentButton = Hex("#3F7DF0");
    public static readonly SolidColorBrush AccentButtonHover = Hex("#5A93FF");
    public static readonly SolidColorBrush AccentButtonPressed = Hex("#326BD6");
    public static readonly SolidColorBrush AccentDim = Hex("#263D5D");
    public static readonly SolidColorBrush Danger = Hex("#FF9CA6");
    public static readonly SolidColorBrush DangerBg = Hex("#38232A");
    public static readonly SolidColorBrush DangerBorder = Hex("#5D303B");
    public static readonly SolidColorBrush DangerHover = Hex("#4A2C35");
    public static readonly SolidColorBrush DangerPressed = Hex("#2D1C22");
    public static readonly SolidColorBrush Warn = Hex("#F2BD6B");
    public static readonly SolidColorBrush Success = Hex("#6DD5A3");
    public static readonly SolidColorBrush White = Hex("#FFFFFF");
    public static readonly Brush Checker = BuildChecker();

    public static SolidColorBrush Hex(string hex)
    {
        var c = (Color)ColorConverter.ConvertFromString(hex);
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    private static Brush BuildChecker()
    {
        var group = new DrawingGroup();
        var dark = Hex("#2A2E36");
        var light = Hex("#3A404B");
        group.Children.Add(new GeometryDrawing(dark, null, new RectangleGeometry(new Rect(0, 0, 16, 16))));
        group.Children.Add(new GeometryDrawing(light, null, new RectangleGeometry(new Rect(0, 0, 8, 8))));
        group.Children.Add(new GeometryDrawing(light, null, new RectangleGeometry(new Rect(8, 8, 8, 8))));
        group.Freeze();
        var brush = new DrawingBrush(group)
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0, 0, 16, 16),
            ViewportUnits = BrushMappingMode.Absolute,
            Stretch = Stretch.None
        };
        brush.Freeze();
        return brush;
    }

    public static Style Style(string key)
    {
        return (Style)Application.Current.FindResource(key);
    }

    public static void Use(FrameworkElement element, string key)
    {
        element.Style = Style(key);
    }

    public static void Initialize(ResourceDictionary res)
    {
        var secondary = MakeButtonStyle(Card2, Hex("#333A47"), Hex("#2A303B"), Text, Line, Hex("#55647D"));
        secondary.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(13, 7, 13, 7)));

        var primary = MakeButtonStyle(AccentButton, AccentButtonHover, AccentButtonPressed, White, AccentButton, AccentHover);
        primary.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(15, 8, 15, 8)));

        var ghost = MakeButtonStyle(Brushes.Transparent, Hex("#2A303B"), Hex("#222730"), Muted, Brushes.Transparent, Brushes.Transparent);
        ghost.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(10, 5, 10, 5)));
        ghost.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Normal));

        var danger = MakeButtonStyle(DangerBg, DangerHover, DangerPressed, Danger, DangerBorder, Hex("#884455"));
        danger.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(13, 7, 13, 7)));

        var dropItem = MakeButtonStyle(Brushes.Transparent, Hex("#2C3442"), Hex("#253040"), Text, Brushes.Transparent, Brushes.Transparent);
        dropItem.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(10, 7, 10, 7)));
        dropItem.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Normal));
        dropItem.Setters.Add(new Setter(Control.HorizontalAlignmentProperty, HorizontalAlignment.Stretch));
        dropItem.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
        dropItem.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 30.0));

        var icon = MakeButtonStyle(Brushes.Transparent, Hex("#2E3542"), Hex("#252B36"), Muted, Brushes.Transparent, Brushes.Transparent);
        icon.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
        icon.Setters.Add(new Setter(Control.FontSizeProperty, 14.0));
        icon.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Normal));
        icon.Setters.Add(new Setter(FrameworkElement.WidthProperty, 30.0));
        icon.Setters.Add(new Setter(FrameworkElement.HeightProperty, 30.0));
        icon.Setters.Add(new Setter(Control.MinHeightProperty, 30.0));

        res["PrimaryButton"] = primary;
        res["SecondaryButton"] = secondary;
        res["GhostButton"] = ghost;
        res["DangerButton"] = danger;
        res["DropdownItemButton"] = dropItem;
        res["IconButton"] = icon;
        res["OptionRadio"] = MakeOptionRadioStyle(false);
        res["NavRadio"] = MakeOptionRadioStyle(true);
        res["InputTextBox"] = MakeTextBoxStyle();
        res["Switch"] = MakeSwitchStyle();
        res["DarkListBox"] = MakeListBoxStyle();
        res["ProfileItem"] = MakeProfileItemStyle();
    }

    private static Style MakeButtonStyle(Brush bg, Brush hover, Brush pressed, Brush fg, Brush border, Brush hoverBorder)
    {
        var bd = new FrameworkElementFactory(typeof(Border), "bd");
        bd.SetValue(Border.BackgroundProperty, bg);
        bd.SetValue(Border.BorderBrushProperty, border);
        bd.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
        bd.SetValue(Border.SnapsToDevicePixelsProperty, true);

        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(ContentPresenter.ContentProperty, new TemplateBindingExtension(ContentControl.ContentProperty));
        cp.SetValue(ContentPresenter.ContentTemplateProperty, new TemplateBindingExtension(ContentControl.ContentTemplateProperty));
        cp.SetValue(ContentPresenter.RecognizesAccessKeyProperty, true);
        cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
        cp.SetValue(FrameworkElement.VerticalAlignmentProperty, new TemplateBindingExtension(Control.VerticalContentAlignmentProperty));
        cp.SetValue(TextElement.ForegroundProperty, new TemplateBindingExtension(Control.ForegroundProperty));
        cp.SetValue(TextElement.FontFamilyProperty, new TemplateBindingExtension(Control.FontFamilyProperty));
        cp.SetValue(TextElement.FontSizeProperty, new TemplateBindingExtension(Control.FontSizeProperty));
        cp.SetValue(TextElement.FontWeightProperty, new TemplateBindingExtension(Control.FontWeightProperty));
        cp.SetValue(TextElement.FontStyleProperty, new TemplateBindingExtension(Control.FontStyleProperty));
        bd.AppendChild(cp);

        var template = new ControlTemplate(typeof(Button)) { VisualTree = bd };
        template.Triggers.Add(new Trigger { Property = UIElement.IsMouseOverProperty, Value = true, Setters = { new Setter(Border.BackgroundProperty, hover, "bd"), new Setter(Border.BorderBrushProperty, hoverBorder, "bd") } });
        template.Triggers.Add(new Trigger { Property = ButtonBase.IsPressedProperty, Value = true, Setters = { new Setter(Border.BackgroundProperty, pressed, "bd") } });
        template.Triggers.Add(new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true, Setters = { new Setter(Border.BorderBrushProperty, Accent, "bd") } });
        template.Triggers.Add(new Trigger { Property = UIElement.IsEnabledProperty, Value = false, Setters = { new Setter(UIElement.OpacityProperty, 0.42, "bd") } });

        var style = new Style(typeof(Button));
        style.Setters.Add(new Setter(Control.ForegroundProperty, fg));
        style.Setters.Add(new Setter(Control.BackgroundProperty, bg));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, border));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(14, 8, 14, 8)));
        style.Setters.Add(new Setter(Control.FontSizeProperty, 13.0));
        style.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
        style.Setters.Add(new Setter(Control.CursorProperty, Cursors.Hand));
        style.Setters.Add(new Setter(Control.FocusVisualStyleProperty, null));
        style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Center));
        style.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center));
        style.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 34.0));
        style.Setters.Add(new Setter(Control.TemplateProperty, template));
        return style;
    }

    private static Style MakeOptionRadioStyle(bool nav)
    {
        var bd = new FrameworkElementFactory(typeof(Border), "bd");
        bd.SetValue(Border.BackgroundProperty, nav ? Brushes.Transparent : Card2);
        bd.SetValue(Border.BorderBrushProperty, nav ? Brushes.Transparent : LineSoft);
        bd.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(nav ? 8 : 9));
        bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
        bd.SetValue(Border.SnapsToDevicePixelsProperty, true);

        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(ContentPresenter.ContentProperty, new TemplateBindingExtension(ContentControl.ContentProperty));
        cp.SetValue(ContentPresenter.ContentTemplateProperty, new TemplateBindingExtension(ContentControl.ContentTemplateProperty));
        cp.SetValue(ContentPresenter.RecognizesAccessKeyProperty, false);
        cp.SetValue(TextElement.ForegroundProperty, new TemplateBindingExtension(Control.ForegroundProperty));
        cp.SetValue(TextElement.FontFamilyProperty, new TemplateBindingExtension(Control.FontFamilyProperty));
        cp.SetValue(TextElement.FontSizeProperty, new TemplateBindingExtension(Control.FontSizeProperty));
        cp.SetValue(TextElement.FontWeightProperty, new TemplateBindingExtension(Control.FontWeightProperty));
        bd.AppendChild(cp);

        var template = new ControlTemplate(typeof(RadioButton)) { VisualTree = bd };
        template.Triggers.Add(new Trigger { Property = UIElement.IsMouseOverProperty, Value = true, Setters = { new Setter(Border.BackgroundProperty, nav ? Hex("#222731") : Hex("#303643"), "bd") } });
        template.Triggers.Add(new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true, Setters = { new Setter(Border.BackgroundProperty, nav ? Hex("#26364F") : AccentDim, "bd"), new Setter(Border.BorderBrushProperty, nav ? Hex("#3B5682") : Accent, "bd"), new Setter(Control.ForegroundProperty, White) } });
        template.Triggers.Add(new Trigger { Property = UIElement.IsEnabledProperty, Value = false, Setters = { new Setter(UIElement.OpacityProperty, 0.5, "bd") } });

        var style = new Style(typeof(RadioButton));
        style.Setters.Add(new Setter(Control.ForegroundProperty, nav ? Hex("#B9C2D2") : Hex("#D8DEE9")));
        style.Setters.Add(new Setter(Control.PaddingProperty, nav ? new Thickness(12, 10, 12, 10) : new Thickness(12, 8, 12, 8)));
        style.Setters.Add(new Setter(Control.FontSizeProperty, nav ? 14.0 : 13.0));
        style.Setters.Add(new Setter(Control.FontWeightProperty, nav ? FontWeights.SemiBold : FontWeights.Normal));
        style.Setters.Add(new Setter(Control.CursorProperty, Cursors.Hand));
        style.Setters.Add(new Setter(Control.FocusVisualStyleProperty, null));
        style.Setters.Add(new Setter(Control.TemplateProperty, template));
        return style;
    }

    private static Style MakeTextBoxStyle()
    {
        var style = new Style(typeof(TextBox));
        style.Setters.Add(new Setter(Control.BackgroundProperty, Input));
        style.Setters.Add(new Setter(Control.ForegroundProperty, Text));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, Line));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(9, 6, 9, 6)));
        style.Setters.Add(new Setter(TextBoxBase.CaretBrushProperty, Accent));
        style.Setters.Add(new Setter(TextBox.SelectionBrushProperty, Hex("#3C65A8")));
        style.Setters.Add(new Setter(Control.FontSizeProperty, 13.0));
        style.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 34.0));
        style.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center));
        style.Setters.Add(new Setter(Control.FocusVisualStyleProperty, null));
        return style;
    }

    private static Style MakeSwitchStyle()
    {
        var bd = new FrameworkElementFactory(typeof(Border), "bd");
        bd.SetValue(FrameworkElement.WidthProperty, 40.0);
        bd.SetValue(FrameworkElement.HeightProperty, 22.0);
        bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(11));
        bd.SetValue(Border.BackgroundProperty, Hex("#3A4352"));
        var thumb = new FrameworkElementFactory(typeof(Border), "thumb");
        thumb.SetValue(FrameworkElement.WidthProperty, 16.0);
        thumb.SetValue(FrameworkElement.HeightProperty, 16.0);
        thumb.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        thumb.SetValue(Border.BackgroundProperty, Hex("#EDF2FA"));
        thumb.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
        thumb.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        thumb.SetValue(FrameworkElement.MarginProperty, new Thickness(3, 0, 0, 0));
        bd.AppendChild(thumb);
        var template = new ControlTemplate(typeof(CheckBox)) { VisualTree = bd };
        template.Triggers.Add(new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true, Setters = { new Setter(Border.BackgroundProperty, AccentButton, "bd"), new Setter(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right, "thumb"), new Setter(FrameworkElement.MarginProperty, new Thickness(0, 0, 3, 0), "thumb"), new Setter(Border.BackgroundProperty, White, "thumb") } });
        template.Triggers.Add(new Trigger { Property = UIElement.IsEnabledProperty, Value = false, Setters = { new Setter(UIElement.OpacityProperty, 0.45, "bd") } });
        var style = new Style(typeof(CheckBox));
        style.Setters.Add(new Setter(FrameworkElement.WidthProperty, 40.0));
        style.Setters.Add(new Setter(FrameworkElement.HeightProperty, 22.0));
        style.Setters.Add(new Setter(Control.CursorProperty, Cursors.Hand));
        style.Setters.Add(new Setter(Control.FocusVisualStyleProperty, null));
        style.Setters.Add(new Setter(Control.TemplateProperty, template));
        return style;
    }

    private static Style MakeListBoxStyle()
    {
        var bd = new FrameworkElementFactory(typeof(Border), "bd");
        bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        bd.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
        var sv = new FrameworkElementFactory(typeof(ScrollViewer), "PART_ScrollViewer");
        sv.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Hidden);
        sv.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled);
        sv.SetValue(FrameworkElement.FocusableProperty, false);
        sv.SetValue(ScrollViewer.CanContentScrollProperty, false);
        var items = new FrameworkElementFactory(typeof(ItemsPresenter));
        sv.AppendChild(items);
        bd.AppendChild(sv);
        var style = new Style(typeof(ListBox));
        style.Setters.Add(new Setter(Control.BackgroundProperty, Input));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, LineSoft));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(4)));
        style.Setters.Add(new Setter(Control.TemplateProperty, new ControlTemplate(typeof(ListBox)) { VisualTree = bd }));
        style.Setters.Add(new Setter(Control.FocusVisualStyleProperty, null));
        return style;
    }

    private static Style MakeProfileItemStyle()
    {
        var bd = new FrameworkElementFactory(typeof(Border), "bd");
        bd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
        bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(ContentPresenter.ContentProperty, new TemplateBindingExtension(ContentControl.ContentProperty));
        cp.SetValue(ContentPresenter.ContentTemplateProperty, new TemplateBindingExtension(ContentControl.ContentTemplateProperty));
        cp.SetValue(TextElement.ForegroundProperty, new TemplateBindingExtension(Control.ForegroundProperty));
        cp.SetValue(TextElement.FontFamilyProperty, new TemplateBindingExtension(Control.FontFamilyProperty));
        cp.SetValue(TextElement.FontSizeProperty, new TemplateBindingExtension(Control.FontSizeProperty));
        cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        bd.AppendChild(cp);
        var template = new ControlTemplate(typeof(ListBoxItem)) { VisualTree = bd };
        template.Triggers.Add(new Trigger { Property = UIElement.IsMouseOverProperty, Value = true, Setters = { new Setter(Border.BackgroundProperty, Hex("#29303C"), "bd") } });
        template.Triggers.Add(new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true, Setters = { new Setter(Border.BackgroundProperty, Hex("#293C5B"), "bd"), new Setter(Control.ForegroundProperty, White) } });
        var style = new Style(typeof(ListBoxItem));
        style.Setters.Add(new Setter(Control.ForegroundProperty, Hex("#DCE2EC")));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8, 5, 8, 5)));
        style.Setters.Add(new Setter(Control.FontSizeProperty, 13.0));
        style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
        style.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 31.0));
        style.Setters.Add(new Setter(Control.FocusVisualStyleProperty, null));
        style.Setters.Add(new Setter(Control.TemplateProperty, template));
        return style;
    }
}

internal static class Ui
{
    public static TextBlock Text(string text, double size = 13, Brush? foreground = null, FontWeight? weight = null, bool wrap = false)
    {
        return new TextBlock
        {
            Text = text,
            FontSize = size,
            Foreground = foreground ?? Theme.Text,
            FontWeight = weight ?? FontWeights.Normal,
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
            VerticalAlignment = VerticalAlignment.Center
        };
    }

    public static Border Card(UIElement child, double padding = 18, Brush? background = null)
    {
        return new Border
        {
            Background = background ?? Theme.Card,
            BorderBrush = Theme.LineSoft,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(padding),
            Child = child
        };
    }

    public static StackPanel VStack(double gap, params FrameworkElement[] children)
    {
        var panel = new StackPanel { Orientation = Orientation.Vertical };
        for (int i = 0; i < children.Length; i++)
        {
            if (i < children.Length - 1)
            {
                var m = children[i].Margin;
                children[i].Margin = new Thickness(m.Left, m.Top, m.Right, m.Bottom + gap);
            }
            panel.Children.Add(children[i]);
        }
        return panel;
    }

    public static StackPanel HStack(double gap, params FrameworkElement[] children)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        for (int i = 0; i < children.Length; i++)
        {
            if (i < children.Length - 1)
            {
                var m = children[i].Margin;
                children[i].Margin = new Thickness(m.Left, m.Top, m.Right + gap, m.Bottom);
            }
            children[i].VerticalAlignment = VerticalAlignment.Center;
            panel.Children.Add(children[i]);
        }
        return panel;
    }

    public static WrapPanel Wrap(double gap, params FrameworkElement[] children)
    {
        var panel = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var child in children)
        {
            child.Margin = new Thickness(0, 0, gap, gap);
            panel.Children.Add(child);
        }
        return panel;
    }

    public static TextBox Input(string text = "")
    {
        return new TextBox { Text = text, Style = Theme.Style("InputTextBox") };
    }

    public static Button Button(string text, string styleKey)
    {
        return new Button { Content = text, Style = Theme.Style(styleKey) };
    }

    public static FrameworkElement Swatch(string hex, out Border colorLayer)
    {
        var grid = new Grid { Width = 78, Height = 26, ClipToBounds = true };
        grid.Children.Add(new Border { Background = Theme.Checker, CornerRadius = new CornerRadius(4) });
        colorLayer = new Border { Background = new SolidColorBrush(ColorUtil.Parse(hex, Colors.Red)), CornerRadius = new CornerRadius(4) };
        grid.Children.Add(colorLayer);
        return grid;
    }
}

internal sealed class ValueSlider : FrameworkElement
{
    private double _value;
    private bool _hover;

    public double Minimum { get; set; } = 1;
    public double Maximum { get; set; } = 20;
    public bool Integer { get; set; } = true;
    public event EventHandler? ValueChanged;

    public ValueSlider()
    {
        Height = 30;
        Focusable = true;
        Cursor = Cursors.Hand;
        SnapsToDevicePixels = true;
        MouseEnter += (_, _) => { _hover = true; InvalidateVisual(); };
        MouseLeave += (_, _) => { _hover = false; InvalidateVisual(); };
    }

    public double Value
    {
        get => _value;
        set
        {
            double v = Math.Clamp(value, Minimum, Maximum);
            if (Integer) v = Math.Round(v, MidpointRounding.AwayFromZero);
            if (Math.Abs(v - _value) < 0.0001) return;
            _value = v;
            InvalidateVisual();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private double Fraction => Maximum <= Minimum ? 0 : (_value - Minimum) / (Maximum - Minimum);
    private const double Pad = 9;

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        double w = ActualWidth, h = ActualHeight;
        if (w > 0 && h > 0) dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));
        if (w <= 2 * Pad) return;
        double y = h / 2;
        double x = Pad + (w - 2 * Pad) * Math.Clamp(Fraction, 0, 1);
        var track = new Rect(Pad, y - 2, w - 2 * Pad, 4);
        dc.DrawRoundedRectangle(Theme.Hex("#343C49"), null, track, 2, 2);
        if (x > Pad + 0.5)
        {
            var fill = new Rect(Pad, y - 2, x - Pad, 4);
            dc.DrawRoundedRectangle(Theme.AccentButton, null, fill, 2, 2);
        }
        var thumbBrush = (_hover || IsMouseCaptured) ? Theme.AccentHover : Theme.Accent;
        dc.DrawEllipse(thumbBrush, new Pen(Theme.Panel, 2), new Point(x, y), 7.2, 7.2);
        if (IsKeyboardFocused)
            dc.DrawEllipse(null, new Pen(Theme.White, 1.2), new Point(x, y), 10.5, 10.5);
    }

    private void SetFromX(double x)
    {
        double usable = Math.Max(1, ActualWidth - 2 * Pad);
        double t = Math.Clamp((x - Pad) / usable, 0, 1);
        Value = Minimum + (Maximum - Minimum) * t;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (!IsEnabled) return;
        Focus();
        CaptureMouse();
        SetFromX(e.GetPosition(this).X);
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed) SetFromX(e.GetPosition(this).X);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (IsMouseCaptured) ReleaseMouseCapture();
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        InvalidateVisual();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (!IsEnabled) return;
        double step = Integer ? 1 : (Maximum - Minimum) / 100.0;
        if (e.Key == Key.Left || e.Key == Key.Down) { Value -= step; e.Handled = true; }
        else if (e.Key == Key.Right || e.Key == Key.Up) { Value += step; e.Handled = true; }
        else if (e.Key == Key.Home) { Value = Minimum; e.Handled = true; }
        else if (e.Key == Key.End) { Value = Maximum; e.Handled = true; }
        if (e.Handled) base.OnKeyDown(e);
    }

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        InvalidateVisual();
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        InvalidateVisual();
    }
}

internal sealed class CrosshairElement : FrameworkElement
{
    private ProfileData? _profile;

    public bool UsePhysicalPixels { get; set; }
    public Point CenterPhysicalPixels { get; set; }

    public ProfileData? Profile
    {
        get => _profile;
        set { _profile = value; InvalidateVisual(); }
    }

    public CrosshairElement()
    {
        IsHitTestVisible = false;
        SnapsToDevicePixels = true;
    }

    private static double HalfExtent(ProfileData p)
    {
        double t = Math.Clamp(p.Thickness, 1, 20);
        double length = Math.Clamp(p.Length, 1, 100);
        double halfGap = Math.Clamp(p.Gap, 0, 50) / 2.0;
        double outline = p.Outline == OutlineMode.None ? 0 : Math.Max(1.0, t / 2.0);
        double dotRadius = (p.DotEnabled || p.Shape == CrosshairShape.DotOnly) ? Math.Clamp(p.DotThickness, 1, 20) / 2.0 : 0;
        if (p.Shape == CrosshairShape.DotOnly) return dotRadius + outline;
        double bound = Math.Max(halfGap + length, Math.Max(t / 2.0, dotRadius));
        return bound + outline;
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var p = _profile;
        if (p == null || ActualWidth <= 0 || ActualHeight <= 0) return;

        if (UsePhysicalPixels)
        {
            var dpi = VisualTreeHelper.GetDpi(this);
            dc.PushTransform(new ScaleTransform(1.0 / dpi.DpiScaleX, 1.0 / dpi.DpiScaleY));
            DrawCrosshair(dc, p, CenterPhysicalPixels.X, CenterPhysicalPixels.Y, 1.0, true);
            dc.Pop();
            return;
        }

        double extent = HalfExtent(p);
        if (extent <= 0) return;
        double available = Math.Min(ActualWidth - 28, ActualHeight - 28);
        double scale = Math.Clamp(available / (extent * 2), 0.25, 1.6);
        DrawCrosshair(dc, p, ActualWidth / 2.0, ActualHeight / 2.0, scale, false);
    }

    private static SolidColorBrush FrozenBrush(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    private static double SnapCenter(double value, double thickness)
    {
        double shift = ((int)Math.Round(thickness) & 1) == 1 ? 0.5 : 0.0;
        return Math.Round(value - shift, MidpointRounding.AwayFromZero) + shift;
    }

    private static void DrawCrosshair(DrawingContext dc, ProfileData p, double cx, double cy, double scale, bool pixelAligned)
    {
        double baseThickness = Math.Clamp(p.Thickness, 1, 20);
        double t = baseThickness * scale;
        double length = Math.Clamp(p.Length, 1, 100) * scale;
        double halfGap = Math.Clamp(p.Gap, 0, 50) * scale / 2.0;
        double outline = (p.Outline == OutlineMode.None ? 0 : Math.Max(1.0, baseThickness / 2.0)) * scale;
        double dotDiameter = (p.DotEnabled || p.Shape == CrosshairShape.DotOnly) ? Math.Clamp(p.DotThickness, 1, 20) * scale : 0;
        double dotRadius = dotDiameter / 2.0;
        if (pixelAligned)
        {
            cx = SnapCenter(cx, baseThickness);
            cy = SnapCenter(cy, baseThickness);
        }
        double dotCx = pixelAligned && dotRadius > 0 ? SnapCenter(cx, dotDiameter) : cx;
        double dotCy = pixelAligned && dotRadius > 0 ? SnapCenter(cy, dotDiameter) : cy;

        var rects = new List<Rect>();
        if (p.Shape != CrosshairShape.DotOnly)
        {
            rects.Add(new Rect(cx - halfGap - length, cy - t / 2.0, length, t));
            rects.Add(new Rect(cx + halfGap, cy - t / 2.0, length, t));
            if (p.Shape == CrosshairShape.TShape)
            {
                rects.Add(new Rect(cx - t / 2.0, cy + halfGap, t, length));
            }
            else
            {
                rects.Add(new Rect(cx - t / 2.0, cy - halfGap - length, t, length));
                rects.Add(new Rect(cx - t / 2.0, cy + halfGap, t, length));
            }
        }

        var color = ColorUtil.Parse(p.Color, Colors.Red);
        var outlineColor = ColorUtil.Parse(p.OutlineColor, Colors.Black);
        var fillBrush = FrozenBrush(color);
        var outlineBrush = FrozenBrush(outlineColor);

        if (outline > 0)
        {
            if (p.Outline == OutlineMode.Half)
            {
                foreach (var r in rects)
                    dc.DrawRectangle(outlineBrush, null, new Rect(r.X - outline, r.Y - outline, r.Width, r.Height));
                if (dotRadius > 0) DrawTopLeftDotOutline(dc, outlineBrush, dotCx, dotCy, dotRadius, outline);
            }
            else
            {
                foreach (var r in rects)
                {
                    var expanded = new Rect(r.X - outline, r.Y - outline, r.Width + outline * 2, r.Height + outline * 2);
                    dc.DrawRectangle(outlineBrush, null, expanded);
                }
                if (dotRadius > 0) dc.DrawEllipse(outlineBrush, null, new Point(dotCx, dotCy), dotRadius + outline, dotRadius + outline);
            }
        }
        foreach (var r in rects) dc.DrawRectangle(fillBrush, null, r);
        if (dotRadius > 0) dc.DrawEllipse(fillBrush, null, new Point(dotCx, dotCy), dotRadius, dotRadius);
    }

    private static void DrawTopLeftDotOutline(DrawingContext dc, Brush brush, double cx, double cy, double dotRadius, double outline)
    {
        double ringRadius = dotRadius + outline / 2.0;
        double a1 = 135 * Math.PI / 180.0;
        double a2 = 315 * Math.PI / 180.0;
        var start = new Point(cx + ringRadius * Math.Cos(a1), cy + ringRadius * Math.Sin(a1));
        var end = new Point(cx + ringRadius * Math.Cos(a2), cy + ringRadius * Math.Sin(a2));
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(start, false, false);
            ctx.ArcTo(end, new Size(ringRadius, ringRadius), 0, false, SweepDirection.Clockwise, true, false);
        }
        geometry.Freeze();
        var pen = new Pen(brush, outline) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat };
        pen.Freeze();
        dc.DrawGeometry(null, pen, geometry);
    }
}

internal sealed class OverlayWindow : Window
{
    private readonly CrosshairElement _surface = new() { UsePhysicalPixels = true };
    private IntPtr _hwnd;
    private HwndSource? _source;
    private int _left, _top, _width, _height;
    private bool _hasBounds;

    public event Action? DisplayChanged;
    public CrosshairElement Surface => _surface;

    public OverlayWindow()
    {
        Title = "Crosshair Overlay";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Focusable = false;
        IsHitTestVisible = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = 0;
        Top = 0;
        Width = 1;
        Height = 1;
        Content = _surface;
        RenderOptions.SetEdgeMode(_surface, EdgeMode.Aliased);
        SourceInitialized += OnSourceInitialized;
        Loaded += (_, _) => ApplyBounds();
        Closed += (_, _) => { if (_source != null) { _source.RemoveHook(WndProc); _source = null; } };
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(new Action(() =>
        {
            ApplyBounds();
            DisplayChanged?.Invoke();
        }), DispatcherPriority.Background);
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        NativeMethods.ApplyExStyle(_hwnd,
            NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE,
            NativeMethods.WS_EX_APPWINDOW);
        _source = HwndSource.FromHwnd(_hwnd);
        _source?.AddHook(WndProc);
    }

    public void SetLayout(MonitorInfo monitor, double centerPxX, double centerPxY)
    {
        _left = monitor.Left;
        _top = monitor.Top;
        _width = monitor.Width;
        _height = monitor.Height;
        _hasBounds = true;
        _surface.CenterPhysicalPixels = new Point(centerPxX, centerPxY);
        _surface.InvalidateVisual();
        if (_hwnd != IntPtr.Zero) ApplyBounds();
    }

    public void ApplyBounds()
    {
        if (_hwnd == IntPtr.Zero || !_hasBounds) return;
        uint flags = NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_NOOWNERZORDER;
        if (IsVisible) flags |= NativeMethods.SWP_SHOWWINDOW;
        NativeMethods.SetWindowPos(_hwnd, NativeMethods.HWND_TOPMOST, _left, _top, _width, _height, flags);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_MOUSEACTIVATE)
        {
            handled = true;
            return new IntPtr(NativeMethods.MA_NOACTIVATE);
        }
        if (msg == NativeMethods.WM_NCHITTEST)
        {
            handled = true;
            return new IntPtr(NativeMethods.HTTRANSPARENT);
        }
        if (msg == NativeMethods.WM_DISPLAYCHANGE || msg == NativeMethods.WM_DPICHANGED)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                ApplyBounds();
                DisplayChanged?.Invoke();
            }), DispatcherPriority.Background);
        }
        return IntPtr.Zero;
    }
}

internal sealed class DropdownItem
{
    public string Value { get; set; } = "";
    public string Text { get; set; } = "";
}

internal sealed class DropdownBox : Grid
{
    private readonly Button _button;
    private readonly TextBlock _textBlock;
    private readonly Popup _popup;
    private readonly Border _popupBorder;
    private readonly ScrollViewer _scroll;
    private readonly StackPanel _panel;
    private readonly List<DropdownItem> _items = new();
    private DropdownItem? _selected;
    private long _closedTick;
    private bool _updating;

    public event EventHandler? SelectionChanged;
    public string? SelectedValue => _selected?.Value;
    public Button ButtonControl => _button;

    public DropdownBox()
    {
        Height = 36;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        _textBlock = Ui.Text("", 13);
        _textBlock.TextTrimming = TextTrimming.CharacterEllipsis;
        _textBlock.Margin = new Thickness(0, 0, 8, 0);
        var arrow = Ui.Text("▾", 12, Theme.Muted);
        arrow.VerticalAlignment = VerticalAlignment.Center;
        var content = new Grid();
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_textBlock, 0);
        Grid.SetColumn(arrow, 1);
        content.Children.Add(_textBlock);
        content.Children.Add(arrow);

        _button = new Button
        {
            Style = Theme.Style("SecondaryButton"),
            Content = content,
            Padding = new Thickness(12, 0, 10, 0),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            Height = 36,
            MinHeight = 36
        };
        _button.Click += (_, _) => Toggle();
        Children.Add(_button);

        _panel = new StackPanel();
        _scroll = new ScrollViewer
        {
            Content = _panel,
            MaxHeight = 360,
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
            CanContentScroll = false
        };
        _popupBorder = new Border
        {
            Background = Theme.Panel,
            BorderBrush = Theme.Line,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(4),
            Child = _scroll
        };
        _popup = new Popup
        {
            Child = _popupBorder,
            Placement = PlacementMode.Bottom,
            PlacementTarget = _button,
            StaysOpen = false,
            AllowsTransparency = true,
            Focusable = false,
            PopupAnimation = PopupAnimation.None,
            VerticalOffset = 5
        };
        _popup.Closed += (_, _) => _closedTick = Environment.TickCount64;
    }

    public void SetItems(IEnumerable<DropdownItem> items, string? selectedValue)
    {
        _updating = true;
        _popup.IsOpen = false;
        _items.Clear();
        _items.AddRange(items);
        _selected = _items.FirstOrDefault(i => i.Value == selectedValue) ?? _items.FirstOrDefault();
        RebuildRows();
        UpdateText();
        _updating = false;
    }

    private void RebuildRows()
    {
        _panel.Children.Clear();
        foreach (var item in _items)
        {
            bool selected = item == _selected;
            var row = new Button
            {
                Content = item.Text,
                Style = Theme.Style("DropdownItemButton"),
                Tag = item,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Foreground = selected ? Theme.Accent : Theme.Text,
                FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal,
                Margin = new Thickness(0, 0, 0, 2)
            };
            row.Click += (_, _) => Choose(item);
            _panel.Children.Add(row);
        }
    }

    private void Choose(DropdownItem item)
    {
        bool changed = _selected != item;
        _selected = item;
        UpdateText();
        _popup.IsOpen = false;
        if (changed && !_updating) SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateText()
    {
        _textBlock.Text = _selected?.Text ?? "";
        _textBlock.Foreground = _selected == null ? Theme.Muted : Theme.Text;
    }

    private void Toggle()
    {
        if (_updating) return;
        if (Environment.TickCount64 - _closedTick < 180) return;
        if (_popup.IsOpen)
        {
            _popup.IsOpen = false;
            return;
        }
        _popupBorder.Width = Math.Max(_button.ActualWidth, 260);
        _popup.IsOpen = true;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            var selected = _panel.Children.OfType<Button>().FirstOrDefault(b => ReferenceEquals(b.Tag, _selected));
            selected?.BringIntoView();
        }), DispatcherPriority.Loaded);
    }

    public void ClosePopup()
    {
        _popup.IsOpen = false;
    }
}

internal sealed class ColorPlane : FrameworkElement
{
    public double Hue { get; set; }
    public double Saturation { get; set; }
    public double Value { get; set; }
    public Action<double, double>? Edited { get; set; }

    public ColorPlane()
    {
        Cursor = Cursors.Cross;
        Focusable = false;
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0) return;
        var rect = new Rect(0, 0, w, h);
        dc.PushClip(new RectangleGeometry(rect, 4, 4));
        var hueColor = ColorUtil.HsvToColor(Hue, 1, 1, 255);
        var saturation = new LinearGradientBrush(Colors.White, hueColor, new Point(0, 0), new Point(1, 0));
        saturation.Freeze();
        dc.DrawRectangle(saturation, null, rect);
        var shade = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Colors.Black, new Point(0, 0), new Point(0, 1));
        shade.Freeze();
        dc.DrawRectangle(shade, null, rect);
        dc.Pop();

        double x = Math.Clamp(Saturation, 0, 1) * w;
        double y = (1 - Math.Clamp(Value, 0, 1)) * h;
        var p = new Point(x, y);
        dc.DrawEllipse(null, new Pen(Brushes.Black, 4), p, 6.5, 6.5);
        dc.DrawEllipse(null, new Pen(Brushes.White, 2), p, 6.5, 6.5);
    }

    private void Pick(Point p)
    {
        if (ActualWidth <= 0 || ActualHeight <= 0) return;
        Saturation = Math.Clamp(p.X / ActualWidth, 0, 1);
        Value = 1 - Math.Clamp(p.Y / ActualHeight, 0, 1);
        InvalidateVisual();
        Edited?.Invoke(Saturation, Value);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        CaptureMouse();
        Pick(e.GetPosition(this));
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed) Pick(e.GetPosition(this));
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (IsMouseCaptured) ReleaseMouseCapture();
        e.Handled = true;
    }
}

internal sealed class HueBar : FrameworkElement
{
    public double Hue { get; set; }
    public Action<double>? Edited { get; set; }

    public HueBar()
    {
        Cursor = Cursors.Cross;
        Focusable = false;
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0) return;
        var rect = new Rect(0, 0, w, h);
        dc.PushClip(new RectangleGeometry(rect, 4, 4));
        var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        for (int i = 0; i <= 6; i++)
            brush.GradientStops.Add(new GradientStop(ColorUtil.HsvToColor(i * 60, 1, 1, 255), i / 6.0));
        brush.Freeze();
        dc.DrawRectangle(brush, null, rect);
        dc.Pop();

        double x = Math.Clamp(Hue / 360.0, 0, 1) * w;
        var p = new Point(x, h / 2);
        dc.DrawEllipse(null, new Pen(Brushes.Black, 4), p, 6.5, 6.5);
        dc.DrawEllipse(null, new Pen(Brushes.White, 2), p, 6.5, 6.5);
    }

    private void Pick(Point p)
    {
        if (ActualWidth <= 0) return;
        double t = Math.Clamp(p.X / ActualWidth, 0, 1);
        Hue = t * 359.999;
        InvalidateVisual();
        Edited?.Invoke(Hue);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        CaptureMouse();
        Pick(e.GetPosition(this));
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed) Pick(e.GetPosition(this));
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (IsMouseCaptured) ReleaseMouseCapture();
        e.Handled = true;
    }
}

internal sealed class AlphaBar : FrameworkElement
{
    public int Alpha { get; set; } = 255;
    public Color OpaqueColor { get; set; } = Colors.Red;
    public Action<int>? Edited { get; set; }

    public AlphaBar()
    {
        Cursor = Cursors.Cross;
        Focusable = false;
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0) return;
        var rect = new Rect(0, 0, w, h);
        dc.PushClip(new RectangleGeometry(rect, 4, 4));
        dc.DrawRectangle(Theme.Checker, null, rect);
        var clear = Color.FromArgb(0, OpaqueColor.R, OpaqueColor.G, OpaqueColor.B);
        var opaque = Color.FromArgb(255, OpaqueColor.R, OpaqueColor.G, OpaqueColor.B);
        var brush = new LinearGradientBrush(clear, opaque, new Point(0, 0), new Point(1, 0));
        brush.Freeze();
        dc.DrawRectangle(brush, null, rect);
        dc.Pop();

        double x = Math.Clamp(Alpha / 255.0, 0, 1) * w;
        var p = new Point(x, h / 2);
        dc.DrawEllipse(null, new Pen(Brushes.Black, 4), p, 6.5, 6.5);
        dc.DrawEllipse(null, new Pen(Brushes.White, 2), p, 6.5, 6.5);
    }

    private void Pick(Point p)
    {
        if (ActualWidth <= 0) return;
        Alpha = (int)Math.Round(Math.Clamp(p.X / ActualWidth, 0, 1) * 255);
        InvalidateVisual();
        Edited?.Invoke(Alpha);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        CaptureMouse();
        Pick(e.GetPosition(this));
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed) Pick(e.GetPosition(this));
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (IsMouseCaptured) ReleaseMouseCapture();
        e.Handled = true;
    }
}

internal sealed class ColorPickerWindow : Window
{
    private readonly Func<string, string, string> _tr;
    private readonly Color _initialColor;
    private double _h, _s, _v;
    private int _a;
    private bool _syncing;

    private readonly ColorPlane _svPlane = new() { Height = 268 };
    private readonly HueBar _hueBar = new() { Height = 24 };
    private readonly AlphaBar _alphaBar = new() { Height = 24 };
    private readonly TextBlock _hueValue = Ui.Text("", 12, Theme.Muted);
    private readonly TextBlock _alphaValue = Ui.Text("", 12, Theme.Muted);
    private readonly TextBlock _newValue = Ui.Text("", 12, Theme.Muted);
    private readonly TextBlock _currentValue = Ui.Text("", 12, Theme.Muted);
    private readonly Border _newSwatch = new();
    private readonly Border _currentSwatch = new();
    private readonly TextBox _rBox = Ui.Input();
    private readonly TextBox _gBox = Ui.Input();
    private readonly TextBox _bBox = Ui.Input();
    private readonly TextBox _hexBox = Ui.Input();
    private readonly TextBox _aBox = Ui.Input();
    private readonly TextBlock _errorText;

    public string ResultHex { get; private set; } = "";

    public ColorPickerWindow(string initialHex, Func<string, string, string> tr)
    {
        _tr = tr;
        _initialColor = ColorUtil.Parse(initialHex, Color.FromArgb(255, 255, 77, 77));
        _a = _initialColor.A;
        ColorUtil.RgbToHsv(_initialColor, out _h, out _s, out _v);
        _errorText = Ui.Text("", 12, Theme.Danger);
        _errorText.Visibility = Visibility.Collapsed;

        Title = _tr("Выбор цвета", "Choose color");
        Width = 752;
        Height = 548;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Topmost = true;
        ShowInTaskbar = false;
        Background = Theme.Hex("#2D2D30");
        Foreground = Theme.Text;
        FontFamily = Theme.Font;
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;

        Content = BuildContent();
        _svPlane.Edited = (s, v) => { _s = s; _v = v; SyncFromState(null); };
        _hueBar.Edited = h => { _h = h; SyncFromState(null); };
        _alphaBar.Edited = a => { _a = a; SyncFromState(null); };
        _rBox.TextChanged += (_, _) => OnChannelChanged(0);
        _gBox.TextChanged += (_, _) => OnChannelChanged(1);
        _bBox.TextChanged += (_, _) => OnChannelChanged(2);
        _aBox.TextChanged += (_, _) => OnAlphaChanged();
        _hexBox.TextChanged += (_, _) => OnHexChanged();
        foreach (var box in new[] { _rBox, _gBox, _bBox, _hexBox, _aBox })
            box.LostKeyboardFocus += (_, _) => NormalizeField(box);
        SyncFromState(null);
    }

    private Color CurrentColor => ColorUtil.HsvToColor(_h, _s, _v, (byte)_a);

    private UIElement BuildContent()
    {
        var root = new Border
        {
            Background = Theme.Hex("#2D2D30"),
            BorderBrush = Theme.Hex("#4A4D55"),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(22, 18, 22, 18)
        };
        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = new Grid { Margin = new Thickness(0, 0, 0, 14) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var title = Ui.Text(_tr("Выбор цвета", "Choose color"), 20, Theme.Text, FontWeights.SemiBold);
        var titleHost = new Border { Background = Brushes.Transparent, Child = title, HorizontalAlignment = HorizontalAlignment.Left };
        titleHost.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState == MouseButtonState.Pressed) { try { DragMove(); } catch { } }
        };
        header.Children.Add(titleHost);
        var close = new Button { Content = "✕", Style = Theme.Style("IconButton"), ToolTip = _tr("Закрыть", "Close") };
        close.Click += (_, _) => Cancel();
        Grid.SetColumn(close, 1);
        header.Children.Add(close);
        layout.Children.Add(header);

        var body = new Grid();
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(242) });
        Grid.SetRow(body, 1);
        layout.Children.Add(body);

        var left = new StackPanel();
        _svPlane.HorizontalAlignment = HorizontalAlignment.Stretch;
        left.Children.Add(_svPlane);
        left.Children.Add(MakeBarLabel(_tr("Оттенок", "Hue"), _hueValue));
        _hueBar.HorizontalAlignment = HorizontalAlignment.Stretch;
        left.Children.Add(_hueBar);
        left.Children.Add(MakeBarLabel(_tr("Непрозрачность (Alpha)", "Opacity (Alpha)"), _alphaValue));
        _alphaBar.HorizontalAlignment = HorizontalAlignment.Stretch;
        left.Children.Add(_alphaBar);
        body.Children.Add(left);

        var right = new StackPanel();
        Grid.SetColumn(right, 2);
        body.Children.Add(right);

        var previews = new Grid { Margin = new Thickness(0, 0, 0, 14) };
        previews.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        previews.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        previews.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        previews.Children.Add(BuildPreview(_tr("Новый", "New"), _newSwatch, _newValue, 0));
        previews.Children.Add(BuildPreview(_tr("Текущий", "Current"), _currentSwatch, _currentValue, 2));
        _currentSwatch.Background = new SolidColorBrush(_initialColor);
        _currentValue.Text = ColorUtil.ToHex(_initialColor);
        right.Children.Add(previews);

        foreach (var b in new[] { _rBox, _gBox, _bBox, _hexBox, _aBox })
        {
            b.Height = 32;
            b.MinHeight = 32;
            b.Padding = new Thickness(8, 4, 8, 4);
        }
        _rBox.MaxLength = 3;
        _gBox.MaxLength = 3;
        _bBox.MaxLength = 3;
        _aBox.MaxLength = 3;
        _hexBox.MaxLength = 9;
        _hexBox.CharacterCasing = CharacterCasing.Upper;
        right.Children.Add(BuildFieldRow("R", _rBox));
        right.Children.Add(BuildFieldRow("G", _gBox));
        right.Children.Add(BuildFieldRow("B", _bBox));
        right.Children.Add(BuildFieldRow("# HEX", _hexBox));
        right.Children.Add(BuildFieldRow("A (0–255)", _aBox));

        var footer = new Grid { Margin = new Thickness(0, 14, 0, 0) };
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetRow(footer, 2);
        footer.Children.Add(_errorText);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        var cancel = Ui.Button(_tr("ОТМЕНА", "CANCEL"), "SecondaryButton");
        cancel.MinWidth = 104;
        cancel.Margin = new Thickness(0, 0, 10, 0);
        cancel.Click += (_, _) => Cancel();
        cancel.IsCancel = true;
        var accept = Ui.Button(_tr("ПРИНЯТЬ", "ACCEPT"), "PrimaryButton");
        accept.MinWidth = 112;
        accept.Click += (_, _) => Accept();
        accept.IsDefault = true;
        buttons.Children.Add(cancel);
        buttons.Children.Add(accept);
        Grid.SetColumn(buttons, 1);
        footer.Children.Add(buttons);
        layout.Children.Add(footer);

        root.Child = layout;
        return root;
    }

    private FrameworkElement BuildPreview(string label, Border swatch, TextBlock value, int column)
    {
        var panel = new StackPanel();
        var head = new Grid { Margin = new Thickness(0, 0, 0, 5) };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.Children.Add(Ui.Text(label, 12, Theme.Hex("#C9CDD5")));
        value.FontSize = 10;
        Grid.SetColumn(value, 1);
        head.Children.Add(value);
        panel.Children.Add(head);
        swatch.CornerRadius = new CornerRadius(5);
        var host = new Border
        {
            Height = 56,
            CornerRadius = new CornerRadius(5),
            Background = Theme.Checker,
            BorderBrush = Theme.Hex("#4B4F59"),
            BorderThickness = new Thickness(1),
            Child = swatch
        };
        panel.Children.Add(host);
        Grid.SetColumn(panel, column);
        return panel;
    }

    private FrameworkElement MakeBarLabel(string label, TextBlock value)
    {
        var g = new Grid { Margin = new Thickness(0, 11, 0, 5) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.Children.Add(Ui.Text(label, 12, Theme.Hex("#C9CDD5")));
        Grid.SetColumn(value, 1);
        g.Children.Add(value);
        return g;
    }

    private FrameworkElement BuildFieldRow(string label, TextBox box)
    {
        var g = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(82) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.Children.Add(Ui.Text(label, 12, Theme.Hex("#C9CDD5")));
        Grid.SetColumn(box, 1);
        g.Children.Add(box);
        return g;
    }

    private static bool TryByte(string text, out int value)
    {
        return int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value) && value is >= 0 and <= 255;
    }

    private bool IsHexText(string text)
    {
        string s = text.Trim();
        if (s.StartsWith('#')) s = s[1..];
        if (s.Length != 6 && s.Length != 8) return false;
        return s.All(Uri.IsHexDigit);
    }

    private bool IsFieldValid(TextBox box)
    {
        if (ReferenceEquals(box, _hexBox)) return IsHexText(box.Text);
        return TryByte(box.Text, out _);
    }

    private static void MarkValid(TextBox box, bool valid)
    {
        if (valid)
        {
            box.ClearValue(Control.ForegroundProperty);
            box.ClearValue(Control.BorderBrushProperty);
        }
        else
        {
            box.Foreground = Theme.Danger;
            box.BorderBrush = Theme.Danger;
        }
    }

    private void ApplyRgb(byte r, byte g, byte b)
    {
        var c = Color.FromRgb(r, g, b);
        ColorUtil.RgbToHsv(c, out double h, out double s, out double v);
        if (s > 0.00001) _h = h;
        _s = s;
        _v = v;
    }

    private void OnChannelChanged(int channel)
    {
        if (_syncing) return;
        var box = channel == 0 ? _rBox : channel == 1 ? _gBox : _bBox;
        if (!TryByte(box.Text, out int value))
        {
            MarkValid(box, false);
            return;
        }
        var c = CurrentColor;
        byte r = channel == 0 ? (byte)value : c.R;
        byte g = channel == 1 ? (byte)value : c.G;
        byte b = channel == 2 ? (byte)value : c.B;
        ApplyRgb(r, g, b);
        SyncFromState(box);
    }

    private void OnAlphaChanged()
    {
        if (_syncing) return;
        if (!TryByte(_aBox.Text, out int value))
        {
            MarkValid(_aBox, false);
            return;
        }
        _a = value;
        SyncFromState(_aBox);
    }

    private void OnHexChanged()
    {
        if (_syncing) return;
        if (!IsHexText(_hexBox.Text))
        {
            MarkValid(_hexBox, false);
            return;
        }
        string s = _hexBox.Text.Trim().TrimStart('#');
        bool withAlpha = s.Length == 8;
        var c = ColorUtil.Parse(s, CurrentColor);
        ApplyRgb(c.R, c.G, c.B);
        if (withAlpha) _a = c.A;
        SyncFromState(withAlpha ? null : _hexBox);
    }

    private void NormalizeField(TextBox box)
    {
        if (!IsFieldValid(box))
        {
            SyncFromState(null);
            return;
        }
        if (ReferenceEquals(box, _hexBox))
        {
            var c = CurrentColor;
            _syncing = true;
            _hexBox.Text = $"#{c.R:X2}{c.G:X2}{c.B:X2}";
            MarkValid(_hexBox, true);
            _syncing = false;
        }
        MarkValid(box, true);
    }

    private void SyncFromState(TextBox? source)
    {
        _syncing = true;
        try
        {
            var c = CurrentColor;
            if (!ReferenceEquals(source, _rBox)) { _rBox.Text = c.R.ToString(CultureInfo.InvariantCulture); MarkValid(_rBox, true); }
            if (!ReferenceEquals(source, _gBox)) { _gBox.Text = c.G.ToString(CultureInfo.InvariantCulture); MarkValid(_gBox, true); }
            if (!ReferenceEquals(source, _bBox)) { _bBox.Text = c.B.ToString(CultureInfo.InvariantCulture); MarkValid(_bBox, true); }
            if (!ReferenceEquals(source, _hexBox)) { _hexBox.Text = $"#{c.R:X2}{c.G:X2}{c.B:X2}"; MarkValid(_hexBox, true); }
            if (!ReferenceEquals(source, _aBox)) { _aBox.Text = _a.ToString(CultureInfo.InvariantCulture); MarkValid(_aBox, true); }
            if (source != null) MarkValid(source, true);
            _errorText.Visibility = Visibility.Collapsed;

            _svPlane.Hue = _h;
            _svPlane.Saturation = _s;
            _svPlane.Value = _v;
            _svPlane.InvalidateVisual();
            _hueBar.Hue = _h;
            _hueBar.InvalidateVisual();
            _alphaBar.OpaqueColor = Color.FromRgb(c.R, c.G, c.B);
            _alphaBar.Alpha = _a;
            _alphaBar.InvalidateVisual();
            _hueValue.Text = $"{Math.Round(_h)}°";
            _alphaValue.Text = $"{_a} / 255";
            var newBrush = new SolidColorBrush(c);
            _newSwatch.Background = newBrush;
            _newValue.Text = ColorUtil.ToHex(c);
        }
        finally { _syncing = false; }
    }

    private void Cancel()
    {
        try { DialogResult = false; } catch { Close(); }
    }

    private void Accept()
    {
        bool ok = true;
        foreach (var box in new[] { _rBox, _gBox, _bBox, _hexBox, _aBox })
        {
            bool valid = IsFieldValid(box);
            MarkValid(box, valid);
            if (!valid) ok = false;
        }
        if (!ok)
        {
            _errorText.Text = _tr("Проверьте значения полей.", "Check the input values.");
            _errorText.Visibility = Visibility.Visible;
            return;
        }
        ResultHex = ColorUtil.ToHex(CurrentColor);
        DialogResult = true;
    }
}

internal sealed class DialogWindow : Window
{
    public DialogWindow(string title, string message, string okText, string cancelText, bool danger)
    {
        Title = title;
        Width = 480;
        SizeToContent = SizeToContent.Height;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true;
        ShowInTaskbar = false;
        Background = Theme.Panel;
        Foreground = Theme.Text;
        FontFamily = Theme.Font;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;

        var root = new Border
        {
            Background = Theme.Panel,
            BorderBrush = Theme.Line,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(22, 18, 22, 18)
        };
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var titleHost = new Border { Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Left, Child = Ui.Text(title, 18, Theme.Text, FontWeights.SemiBold) };
        titleHost.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) { try { DragMove(); } catch { } } };
        header.Children.Add(titleHost);
        var close = new Button { Content = "✕", Style = Theme.Style("IconButton") };
        close.Click += (_, _) => { try { DialogResult = false; } catch { Close(); } };
        Grid.SetColumn(close, 1);
        header.Children.Add(close);
        grid.Children.Add(header);

        var body = Ui.Text(message, 13.5, Theme.Hex("#D6DDE9"), null, true);
        body.Margin = new Thickness(0, 14, 0, 20);
        body.LineHeight = 20;
        Grid.SetRow(body, 1);
        grid.Children.Add(body);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        if (!string.IsNullOrEmpty(cancelText))
        {
            var cancel = Ui.Button(cancelText, "SecondaryButton");
            cancel.MinWidth = 96;
            cancel.Margin = new Thickness(0, 0, 10, 0);
            cancel.IsCancel = true;
            cancel.Click += (_, _) => { try { DialogResult = false; } catch { Close(); } };
            buttons.Children.Add(cancel);
        }
        var ok = Ui.Button(okText, danger ? "DangerButton" : "PrimaryButton");
        ok.MinWidth = 96;
        ok.IsDefault = true;
        ok.Click += (_, _) =>
        {
            if (string.IsNullOrEmpty(cancelText)) Close();
            else DialogResult = true;
        };
        buttons.Children.Add(ok);
        Grid.SetRow(buttons, 2);
        grid.Children.Add(buttons);

        root.Child = grid;
        Content = root;
    }
}

internal enum UpdatePromptChoice
{
    Skip,
    AutoUpdate,
    Manual
}

internal sealed class UpdatePromptWindow : Window
{
    public UpdatePromptChoice Choice { get; private set; } = UpdatePromptChoice.Skip;

    public UpdatePromptWindow(string title, string transition, string subtitle, string autoText, string manualText, string skipText)
    {
        Title = title;
        Width = 560;
        SizeToContent = SizeToContent.Height;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true;
        ShowInTaskbar = false;
        Background = Theme.Panel;
        Foreground = Theme.Text;
        FontFamily = Theme.Font;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;

        var root = new Border
        {
            Background = Theme.Panel,
            BorderBrush = Theme.Line,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(22, 18, 22, 18)
        };
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var titleHost = new Border { Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Left, Child = Ui.Text(title, 18, Theme.Text, FontWeights.SemiBold) };
        titleHost.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) { try { DragMove(); } catch { } } };
        header.Children.Add(titleHost);
        var close = new Button { Content = "✕", Style = Theme.Style("IconButton") };
        close.Click += (_, _) => { Choice = UpdatePromptChoice.Skip; try { DialogResult = false; } catch { Close(); } };
        Grid.SetColumn(close, 1);
        header.Children.Add(close);
        grid.Children.Add(header);

        var transitionText = Ui.Text(transition, 23, Theme.Text, FontWeights.SemiBold, true);
        transitionText.Margin = new Thickness(0, 14, 0, 6);
        Grid.SetRow(transitionText, 1);
        grid.Children.Add(transitionText);

        var sub = Ui.Text(subtitle, 13.5, Theme.Muted, null, true);
        sub.Margin = new Thickness(0, 0, 0, 18);
        sub.LineHeight = 20;
        Grid.SetRow(sub, 2);
        grid.Children.Add(sub);

        var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, -8, -8) };
        var auto = Ui.Button(autoText, "PrimaryButton");
        auto.MinWidth = 140;
        auto.IsDefault = true;
        auto.Margin = new Thickness(0, 0, 8, 8);
        auto.Click += (_, _) => Choose(UpdatePromptChoice.AutoUpdate);
        var manual = Ui.Button(manualText, "SecondaryButton");
        manual.MinWidth = 150;
        manual.Margin = new Thickness(0, 0, 8, 8);
        manual.Click += (_, _) => Choose(UpdatePromptChoice.Manual);
        var skip = Ui.Button(skipText, "GhostButton");
        skip.MinWidth = 92;
        skip.IsCancel = true;
        skip.Margin = new Thickness(0, 0, 8, 8);
        skip.Click += (_, _) => Choose(UpdatePromptChoice.Skip);
        buttons.Children.Add(auto);
        buttons.Children.Add(manual);
        buttons.Children.Add(skip);
        Grid.SetRow(buttons, 3);
        grid.Children.Add(buttons);

        root.Child = grid;
        Content = root;
    }

    private void Choose(UpdatePromptChoice choice)
    {
        Choice = choice;
        try { DialogResult = true; } catch { Close(); }
    }

    public static UpdatePromptChoice Show(Window? owner, string title, string transition, string subtitle,
        string autoText, string manualText, string skipText)
    {
        var window = new UpdatePromptWindow(title, transition, subtitle, autoText, manualText, skipText);
        if (owner != null && owner.IsVisible && owner.IsLoaded && owner.WindowState != WindowState.Minimized)
        {
            window.Owner = owner;
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        window.ShowDialog();
        return window.Choice;
    }
}

internal sealed class WhatsNewWindow : Window
{
    public WhatsNewWindow(string title, IReadOnlyList<string> items, string okText)
    {
        Title = title;
        Width = 580;
        SizeToContent = SizeToContent.Height;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true;
        ShowInTaskbar = false;
        Background = Theme.Panel;
        Foreground = Theme.Text;
        FontFamily = Theme.Font;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;

        var root = new Border
        {
            Background = Theme.Panel,
            BorderBrush = Theme.Line,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(24, 20, 24, 20)
        };
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var titleHost = new Border { Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Left, Child = Ui.Text(title, 20, Theme.Text, FontWeights.SemiBold, true) };
        titleHost.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) { try { DragMove(); } catch { } } };
        header.Children.Add(titleHost);
        var close = new Button { Content = "✕", Style = Theme.Style("IconButton") };
        close.Click += (_, _) => { try { DialogResult = false; } catch { Close(); } };
        Grid.SetColumn(close, 1);
        header.Children.Add(close);
        grid.Children.Add(header);

        var list = new StackPanel { Margin = new Thickness(0, 16, 0, 22) };
        foreach (string item in items)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var bullet = Ui.Text("•", 16, Theme.Accent, FontWeights.SemiBold);
            bullet.Margin = new Thickness(0, -1, 10, 0);
            bullet.VerticalAlignment = VerticalAlignment.Top;
            row.Children.Add(bullet);
            var text = Ui.Text(item, 14, Theme.Hex("#D6DDE9"), null, true);
            text.LineHeight = 21;
            Grid.SetColumn(text, 1);
            row.Children.Add(text);
            list.Children.Add(row);
        }
        Grid.SetRow(list, 1);
        grid.Children.Add(list);

        var ok = Ui.Button(okText, "PrimaryButton");
        ok.MinWidth = 110;
        ok.HorizontalAlignment = HorizontalAlignment.Right;
        ok.IsDefault = true;
        ok.IsCancel = true;
        ok.Click += (_, _) => { try { DialogResult = true; } catch { Close(); } };
        Grid.SetRow(ok, 2);
        grid.Children.Add(ok);

        root.Child = grid;
        Content = root;
    }

    public static void Show(Window? owner, string title, IReadOnlyList<string> items, string okText)
    {
        var window = new WhatsNewWindow(title, items, okText);
        if (owner != null && owner.IsVisible && owner.IsLoaded && owner.WindowState != WindowState.Minimized)
        {
            window.Owner = owner;
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        window.ShowDialog();
    }
}

internal static class Dialogs
{
    private static void AttachOwner(Window dialog, Window? owner)
    {
        if (owner != null && owner.IsVisible && owner.IsLoaded && owner.WindowState != WindowState.Minimized)
        {
            dialog.Owner = owner;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
    }

    public static void Alert(Window? owner, string title, string message, string okText)
    {
        var w = new DialogWindow(title, message, okText, "", false);
        AttachOwner(w, owner);
        w.ShowDialog();
    }

    public static bool Confirm(Window? owner, string title, string message, string okText, string cancelText, bool danger = false)
    {
        var w = new DialogWindow(title, message, okText, cancelText, danger);
        AttachOwner(w, owner);
        return w.ShowDialog() == true;
    }
}

internal sealed class TextPromptWindow : Window
{
    private readonly Func<string, string?> _validator;
    private readonly Func<string, string, string> _tr;
    private readonly TextBox _box;
    private readonly TextBlock _error;

    public string Result { get; private set; } = "";

    public TextPromptWindow(string title, string message, string initial, string okText, string cancelText,
        Func<string, string, string> tr, Func<string, string?> validator)
    {
        _tr = tr;
        _validator = validator;
        _box = Ui.Input(initial);
        _box.MaxLength = 40;
        _error = Ui.Text("", 12, Theme.Danger);
        _error.Visibility = Visibility.Collapsed;

        Title = title;
        Width = 450;
        SizeToContent = SizeToContent.Height;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true;
        ShowInTaskbar = false;
        Background = Theme.Panel;
        Foreground = Theme.Text;
        FontFamily = Theme.Font;
        UseLayoutRounding = true;

        var root = new Border { Background = Theme.Panel, BorderBrush = Theme.Line, BorderThickness = new Thickness(1), Padding = new Thickness(22, 18, 22, 18) };
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var titleHost = new Border { Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Left, Child = Ui.Text(title, 18, Theme.Text, FontWeights.SemiBold) };
        titleHost.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) { try { DragMove(); } catch { } } };
        header.Children.Add(titleHost);
        var close = new Button { Content = "✕", Style = Theme.Style("IconButton") };
        close.Click += (_, _) => { try { DialogResult = false; } catch { Close(); } };
        Grid.SetColumn(close, 1);
        header.Children.Add(close);
        grid.Children.Add(header);

        if (!string.IsNullOrEmpty(message))
        {
            var caption = Ui.Text(message, 13, Theme.Muted, null, true);
            caption.Margin = new Thickness(0, 10, 0, 10);
            Grid.SetRow(caption, 1);
            grid.Children.Add(caption);
        }
        _box.Margin = new Thickness(0, string.IsNullOrEmpty(message) ? 14 : 0, 0, 0);
        Grid.SetRow(_box, 2);
        grid.Children.Add(_box);
        _error.Margin = new Thickness(0, 6, 0, 0);
        Grid.SetRow(_error, 3);
        grid.Children.Add(_error);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
        var cancel = Ui.Button(cancelText, "SecondaryButton");
        cancel.MinWidth = 96;
        cancel.Margin = new Thickness(0, 0, 10, 0);
        cancel.IsCancel = true;
        cancel.Click += (_, _) => { try { DialogResult = false; } catch { Close(); } };
        var ok = Ui.Button(okText, "PrimaryButton");
        ok.MinWidth = 96;
        ok.IsDefault = true;
        ok.Click += (_, _) => TryAccept();
        buttons.Children.Add(cancel);
        buttons.Children.Add(ok);
        Grid.SetRow(buttons, 4);
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.Children.Add(buttons);

        root.Child = grid;
        Content = root;
        Loaded += (_, _) => Dispatcher.BeginInvoke(new Action(() => { _box.Focus(); _box.SelectAll(); }), DispatcherPriority.Input);
    }

    private void TryAccept()
    {
        string value = _box.Text.Trim();
        string? error = string.IsNullOrEmpty(value) ? _tr("Имя не может быть пустым.", "The name cannot be empty.") : _validator(value);
        if (!string.IsNullOrEmpty(error))
        {
            _error.Text = error;
            _error.Visibility = Visibility.Visible;
            _box.Focus();
            return;
        }
        Result = value;
        DialogResult = true;
    }

    public static string? Prompt(Window owner, string title, string message, string initial, string okText, string cancelText,
        Func<string, string, string> tr, Func<string, string?> validator)
    {
        var w = new TextPromptWindow(title, message, initial, okText, cancelText, tr, validator);
        if (owner.IsVisible && owner.IsLoaded && owner.WindowState != WindowState.Minimized)
        {
            w.Owner = owner;
            w.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        return w.ShowDialog() == true ? w.Result : null;
    }
}

internal sealed class HotkeyCaptureWindow : Window
{
    private readonly Func<string, string, string> _tr;
    private readonly TextBlock _error;
    private readonly string _actionName;

    public HotkeyDef? Candidate { get; private set; }

    public HotkeyCaptureWindow(string actionName, Func<string, string, string> tr)
    {
        _tr = tr;
        _actionName = actionName;
        _error = Ui.Text("", 12.5, Theme.Warn, null, true);
        _error.MinHeight = 20;

        Title = _tr("Назначение горячей клавиши", "Assign a hotkey");
        Width = 500;
        SizeToContent = SizeToContent.Height;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true;
        ShowInTaskbar = false;
        Background = Theme.Panel;
        Foreground = Theme.Text;
        FontFamily = Theme.Font;
        UseLayoutRounding = true;
        Focusable = true;

        var root = new Border { Background = Theme.Panel, BorderBrush = Theme.Line, BorderThickness = new Thickness(1), Padding = new Thickness(22, 18, 22, 18) };
        var stack = new StackPanel();
        var header = new Grid { Margin = new Thickness(0, 0, 0, 14) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var titleHost = new Border { Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Left, Child = Ui.Text(Title, 18, Theme.Text, FontWeights.SemiBold) };
        titleHost.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) { try { DragMove(); } catch { } } };
        header.Children.Add(titleHost);
        var close = new Button { Content = "✕", Style = Theme.Style("IconButton") };
        close.Click += (_, _) => { try { DialogResult = false; } catch { Close(); } };
        Grid.SetColumn(close, 1);
        header.Children.Add(close);
        stack.Children.Add(header);

        stack.Children.Add(Ui.Text(_tr("Действие: ", "Action: ") + actionName, 13, Theme.Accent));
        var hint = Ui.Text(_tr(
            "Нажмите нужное сочетание клавиш. Оно назначится сразу. Esc — отмена.",
            "Press the key combination you want. It is assigned immediately. Esc cancels."), 13, Theme.Muted, null, true);
        hint.Margin = new Thickness(0, 10, 0, 8);
        hint.LineHeight = 19;
        stack.Children.Add(hint);
        var note = Ui.Text(_tr(
            "Для букв, цифр и обычных клавиш нужен модификатор Ctrl, Alt, Shift или Win. Без модификатора разрешены F1–F24 (кроме F12).",
            "Letters, digits, and regular keys require Ctrl, Alt, Shift, or Win. F1–F24 are allowed without a modifier (except F12)."), 12, Theme.Dim, null, true);
        note.Margin = new Thickness(0, 0, 0, 10);
        note.LineHeight = 18;
        stack.Children.Add(note);
        stack.Children.Add(_error);
        var cancel = Ui.Button(_tr("Отмена", "Cancel"), "SecondaryButton");
        cancel.HorizontalAlignment = HorizontalAlignment.Right;
        cancel.MinWidth = 96;
        cancel.Margin = new Thickness(0, 12, 0, 0);
        cancel.Click += (_, _) => { try { DialogResult = false; } catch { Close(); } };
        stack.Children.Add(cancel);
        root.Child = stack;
        Content = root;

        PreviewKeyDown += OnPreviewKeyDown;
        Loaded += (_, _) => Focus();
    }

    private static bool IsModifierKey(Key key)
    {
        return key is Key.LeftAlt or Key.RightAlt or Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift
            or Key.LWin or Key.RWin or Key.System;
    }

    private void ShowError(string text)
    {
        _error.Text = text;
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (IsModifierKey(key)) return;
        ModifierKeys mods = Keyboard.Modifiers;
        if (key == Key.Escape && mods == ModifierKeys.None)
        {
            e.Handled = true;
            try { DialogResult = false; } catch { Close(); }
            return;
        }
        int vk = KeyInterop.VirtualKeyFromKey(key);
        if (vk <= 0) return;
        var flags = mods & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift | ModifierKeys.Windows);
        bool hasModifier = flags != ModifierKeys.None;
        bool isFunction = vk >= 0x70 && vk <= 0x87;
        if (!hasModifier && !isFunction)
        {
            ShowError(_tr("Для этой клавиши добавьте Ctrl, Alt, Shift или Win и нажмите сочетание ещё раз.",
                "Add Ctrl, Alt, Shift, or Win for this key and press the combination again."));
            e.Handled = true;
            return;
        }
        if (vk == 0x7B)
        {
            ShowError(_tr("F12 зарезервирована системой. Выберите другую клавишу.", "F12 is reserved by Windows. Choose another key."));
            e.Handled = true;
            return;
        }
        Candidate = new HotkeyDef { Modifiers = (int)flags, VirtualKey = vk };
        e.Handled = true;
        DialogResult = true;
    }

    public static HotkeyDef? Show(Window owner, string actionName, Func<string, string, string> tr)
    {
        var w = new HotkeyCaptureWindow(actionName, tr);
        if (owner.IsVisible && owner.IsLoaded && owner.WindowState != WindowState.Minimized)
        {
            w.Owner = owner;
            w.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        return w.ShowDialog() == true ? w.Candidate : null;
    }
}

internal sealed class ToastWindow : Window
{
    public ToastWindow(string text)
    {
        Title = "Crosshair Overlay";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Focusable = false;
        IsHitTestVisible = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        SizeToContent = SizeToContent.WidthAndHeight;
        FontFamily = Theme.Font;
        var tb = Ui.Text(text, 13.5, Theme.Text, null, true);
        tb.LineHeight = 19;
        var border = new Border
        {
            Background = Theme.Hex("#F21B1F27"),
            BorderBrush = Theme.Hex("#56677F"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(18, 12, 18, 12),
            MaxWidth = 560,
            Child = tb
        };
        Content = border;
        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            NativeMethods.ApplyExStyle(hwnd,
                NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TRANSPARENT,
                NativeMethods.WS_EX_APPWINDOW);
        };
    }

    public void ShowAtBottom()
    {
        Show();
        UpdateLayout();
        var work = SystemParameters.WorkArea;
        Left = work.Left + (work.Width - ActualWidth) / 2;
        Top = work.Bottom - ActualHeight - 56;
    }
}

internal static class HotkeyUtil
{
    public static HotkeyDef Copy(HotkeyDef def)
    {
        return new HotkeyDef { Modifiers = def.Modifiers, VirtualKey = def.VirtualKey };
    }

    public static string Format(HotkeyDef def)
    {
        if (def.IsEmpty) return "";
        var parts = new List<string>();
        if ((def.Modifiers & 2) != 0) parts.Add("Ctrl");
        if ((def.Modifiers & 1) != 0) parts.Add("Alt");
        if ((def.Modifiers & 4) != 0) parts.Add("Shift");
        if ((def.Modifiers & 8) != 0) parts.Add("Win");
        parts.Add(KeyName(def.VirtualKey));
        return string.Join(" + ", parts);
    }

    private static string KeyName(int vk)
    {
        if (vk >= 0x41 && vk <= 0x5A) return ((char)vk).ToString();
        if (vk >= 0x30 && vk <= 0x39) return ((char)vk).ToString();
        if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x6F);
        if (vk >= 0x60 && vk <= 0x69) return "Num " + (vk - 0x60);
        return vk switch
        {
            0x08 => "Backspace",
            0x09 => "Tab",
            0x0D => "Enter",
            0x13 => "Pause",
            0x14 => "CapsLock",
            0x1B => "Esc",
            0x20 => "Space",
            0x21 => "PageUp",
            0x22 => "PageDown",
            0x23 => "End",
            0x24 => "Home",
            0x25 => "Left",
            0x26 => "Up",
            0x27 => "Right",
            0x28 => "Down",
            0x2C => "PrintScreen",
            0x2D => "Insert",
            0x2E => "Delete",
            0x6A => "Num *",
            0x6B => "Num +",
            0x6D => "Num -",
            0x6E => "Num .",
            0x6F => "Num /",
            0x90 => "NumLock",
            0x91 => "ScrollLock",
            0xBA => ";",
            0xBB => "=",
            0xBC => ",",
            0xBD => "-",
            0xBE => ".",
            0xBF => "/",
            0xC0 => "`",
            0xDB => "[",
            0xDC => "\\",
            0xDD => "]",
            0xDE => "'",
            0x5B => "LWin",
            0x5C => "RWin",
            _ => KeyInterop.KeyFromVirtualKey(vk) is Key.None ? $"VK {vk:X2}" : KeyInterop.KeyFromVirtualKey(vk).ToString()
        };
    }

    public static bool IsRisky(HotkeyDef def)
    {
        if (def.IsEmpty) return false;
        int mods = def.Modifiers & 15;
        int vk = def.VirtualKey;
        if ((mods & 8) != 0) return true;
        if (vk is 0x7B or 0x2C or 0x79) return true;
        if (vk == 0x73 && (mods & 1) != 0) return true;
        if (vk == 0x09 && (mods & 1) != 0) return true;
        if (vk == 0x1B && (mods & 3) != 0) return true;
        if (vk == 0x2E && (mods & 3) == 3) return true;
        return false;
    }
}

internal sealed class MainWindow : Window
{
    private sealed class HotkeyRowUi
    {
        public TextBox ComboText = null!;
        public Button ResetButton = null!;
        public TextBlock HintText = null!;
    }

    private enum UpdateCheckState
    {
        Idle, Checking, UpToDate, Available, NewerLocal, NoReleases, RateLimited,
        CheckError, Downloading, Verifying, ReadyToRestart, DownloadError
    }

    private static readonly HotkeyAction[] AllHotkeys =
    {
        HotkeyAction.ToggleOverlay, HotkeyAction.ToggleSettings, HotkeyAction.Exit
    };

    private const string GitHubOwner = "iesed";
    private const string GitHubRepo = "CrosshairOverlay";
    private const string LatestReleaseApiUrl = "https://api.github.com/repos/iesed/CrosshairOverlay/releases/latest";
    private const string ReleasesPageUrl = "https://github.com/iesed/CrosshairOverlay/releases/latest";
    private static readonly Version CurrentAppVersion = NormalizeVersion(Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 5, 1));
    private static readonly string CurrentAppVersionText = $"{CurrentAppVersion.Major}.{CurrentAppVersion.Minor}.{CurrentAppVersion.Build}";
    private static readonly HttpClient UpdateHttpClient = CreateUpdateHttpClient();

    private static readonly (int W, int H)[] ResolutionPresets =
    {
        (1024, 768), (1280, 720), (1280, 800), (1366, 768), (1440, 900), (1600, 900),
        (1680, 1050), (1920, 1080), (1920, 1200), (2560, 1440), (2560, 1600),
        (3440, 1440), (3840, 2160)
    };

    private readonly ConfigStore _store = new();
    private AppConfig _settings = new();
    private List<ProfileData> _profiles = new();
    private ProfileData _active = ProfileData.Default("Default");
    private string _selectedProfile = "Default";
    private List<MonitorInfo> _monitors = new();
    private readonly List<string> _startupErrors = new();

    private OverlayWindow? _overlay;
    private HotkeyManager? _hotkeys;
    private IntPtr _hwnd;
    private HwndSource? _source;
    private bool _exiting;
    private bool _buildingUi;
    private bool _profileListUpdating;
    private bool _exitPromptOpen;
    private DateTime _exitArmedAt = DateTime.MinValue;
    private ToastWindow? _toast;
    private readonly DispatcherTimer _saveTimer;
    private readonly DispatcherTimer _exitTimer;
    private readonly DispatcherTimer _statusTimer;

    private string _currentPage = "crosshair";
    private readonly Dictionary<string, ScrollViewer> _pages = new();
    private Grid _pageHost = new();
    private Border _banner = new();
    private TextBlock _bannerText = new();
    private RadioButton? _navCrosshair;
    private RadioButton? _navApp;

    private CrosshairElement _preview = new();
    private CheckBox? _overlaySwitch;
    private ValueSlider? _thicknessSlider;
    private ValueSlider? _lengthSlider;
    private ValueSlider? _gapSlider;
    private Border? _sizeCard;
    private CheckBox? _dotSwitch;
    private FrameworkElement? _dotThicknessRow;
    private Border? _colorWell;
    private Border? _outlineWell;
    private TextBlock? _colorHexText;
    private TextBlock? _outlineHexText;
    private ListBox? _profileList;
    private TextBlock? _activeProfileLabel;
    private TextBlock? _profileHint;
    private TextBlock? _profileStatus;
    private TextBlock? _summaryText;
    private Button? _saveProfileBtn;
    private Button? _loadProfileBtn;
    private Button? _renameProfileBtn;
    private Button? _deleteProfileBtn;
    private readonly Dictionary<HotkeyAction, HotkeyRowUi> _hotkeyRows = new();
    private readonly Dictionary<HotkeyAction, bool> _hotkeyRegFailed = new();
    private readonly Dictionary<HotkeyAction, bool> _hotkeyDupFailed = new();

    private DropdownBox? _monitorDrop;
    private DropdownBox? _resolutionDrop;
    private TextBox? _manualW;
    private TextBox? _manualH;
    private TextBlock? _resolutionMsg;
    private TextBlock? _centerInfo;
    private TextBlock? _shortcutStatus;
    private Button? _updateCheckButton;
    private Button? _updateInstallButton;
    private Button? _updateActionButton;
    private TextBlock? _updateStatus;
    private UpdateCheckState _updateState = UpdateCheckState.Idle;
    private string? _updateErrorMessage;
    private string? _latestVersionText;
    private string? _latestReleaseUrl;
    private string? _latestDownloadUrl;
    private string? _latestDigest;
    private long _latestSize;
    private bool _updateBusy;

    public MainWindow()
    {
        _settings = _store.LoadSettings(out string? settingsError);
        if (settingsError != null)
        {
            string? backup = _store.BackupCorrupt(_store.SettingsFile);
            string sep = settingsError.TrimEnd().EndsWith(".") ? " " : ". ";
            string msg = L("Не удалось прочитать settings.json: ", "Could not read settings.json: ") + settingsError + sep +
                         L("Использованы значения по умолчанию.", "Defaults were used.");
            if (backup != null) msg += " " + L("Повреждённый файл сохранён: ", "The damaged file was saved as: ") + backup;
            _startupErrors.Add(msg);
        }
        _profiles = _store.LoadProfiles(out string? profilesError);
        if (profilesError != null)
        {
            string? backup = _store.BackupCorrupt(_store.ProfilesFile);
            string sep = profilesError.TrimEnd().EndsWith(".") ? " " : ". ";
            string msg = L("Не удалось прочитать profiles.json: ", "Could not read profiles.json: ") + profilesError + sep +
                         L("Загружен профиль по умолчанию.", "The default profile was loaded.");
            if (backup != null) msg += " " + L("Повреждённый файл сохранён: ", "The damaged file was saved as: ") + backup;
            _startupErrors.Add(msg);
        }
        var active = _profiles.FirstOrDefault(p => string.Equals(p.Name, _settings.ActiveProfile, StringComparison.OrdinalIgnoreCase));
        _active = active ?? _profiles[0];
        _settings.ActiveProfile = _active.Name;
        _selectedProfile = _active.Name;
        _monitors = MonitorService.Enumerate();

        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); SaveQuietly(); };
        _exitTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
        _exitTimer.Tick += (_, _) => { _exitTimer.Stop(); _exitArmedAt = DateTime.MinValue; CloseToast(); };
        _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
        _statusTimer.Tick += (_, _) => { _statusTimer.Stop(); if (_profileStatus != null) _profileStatus.Text = ""; };

        Title = "Crosshair Overlay";
        Background = Theme.Bg;
        Foreground = Theme.Text;
        FontFamily = Theme.Font;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        MinWidth = 820;
        MinHeight = 460;
        var work = SystemParameters.WorkArea;
        Width = Math.Clamp(1110, MinWidth, Math.Max(MinWidth, work.Width - 32));
        Height = Math.Clamp(780, MinHeight, Math.Max(MinHeight, work.Height - 32));
        Left = work.Left + Math.Max(0, (work.Width - Width) / 2);
        Top = work.Top + Math.Max(0, (work.Height - Height) / 2);

        BuildUi();
        SourceInitialized += OnMainSourceInitialized;
        Loaded += OnMainLoaded;
        Closing += OnMainClosing;
    }

    private string L(string ru, string en) => _settings.Language == "en" ? en : ru;

    private void OnMainSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        NativeMethods.TryDarkTitleBar(_hwnd);
        _source = HwndSource.FromHwnd(_hwnd);
        _source?.AddHook(MainWndProc);
        _hotkeys = new HotkeyManager(_hwnd);
        _overlay = new OverlayWindow();
        _overlay.DisplayChanged += OnDisplayChanged;
        new WindowInteropHelper(_overlay).EnsureHandle();
        foreach (var a in AllHotkeys)
        {
            _hotkeyRegFailed[a] = false;
            _hotkeyDupFailed[a] = false;
        }
        ApplyAllHotkeys();
        RefreshLayout();
    }

    private void OnMainLoaded(object sender, RoutedEventArgs e)
    {
        ApplyOverlayVisibility();
        RefreshLayout();
        Dispatcher.BeginInvoke(new Action(ShowStartupFlow), DispatcherPriority.ApplicationIdle);
    }

    private void ShowStartupFlow()
    {
        if (_exiting) return;
        ShowStartupNotices();
        if (!string.Equals(_settings.LastSeenVersion, CurrentAppVersionText, StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                WhatsNewWindow.Show(this,
                    string.Format(L("Что нового в версии {0}", "What's new in version {0}"), CurrentAppVersionText),
                    GetWhatsNewItems(), L("Понятно", "Got it"));
            }
            finally
            {
                _settings.LastSeenVersion = CurrentAppVersionText;
                QueueSave();
            }
        }
        _ = CheckForUpdatesAsync(true);
    }

    private string[] GetWhatsNewItems()
    {
        if (CurrentAppVersionText == "1.5.1")
        {
            return new[]
            {
                L("Добавлено окно-уведомление при запуске приложения, информирующее о новой версии.",
                  "Added a startup notification window that tells you about a new version."),
                L("Добавлено окно-уведомление о нововведениях текущей версии приложения при первом запуске.",
                  "Added a “What's new” window shown on the first launch after an update.")
            };
        }
        return new[] { L("Улучшения и исправления.", "Improvements and fixes.") };
    }

    private IntPtr MainWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_HOTKEY)
        {
            int id = wParam.ToInt32();
            if (Enum.IsDefined(typeof(HotkeyAction), id))
            {
                var action = (HotkeyAction)id;
                Dispatcher.BeginInvoke(new Action(() => HandleHotkey(action)), DispatcherPriority.Input);
                handled = true;
            }
        }
        else if (msg == NativeMethods.WM_DISPLAYCHANGE)
        {
            Dispatcher.BeginInvoke(new Action(OnDisplayChanged), DispatcherPriority.Background);
        }
        return IntPtr.Zero;
    }

    private void OnMainClosing(object? sender, CancelEventArgs e)
    {
        if (_exiting) return;
        e.Cancel = true;
        Dispatcher.BeginInvoke(new Action(() => RequestExit(true)), DispatcherPriority.Input);
    }

    private void ShowStartupNotices()
    {
        if (_startupErrors.Count > 0)
        {
            Dialogs.Alert(this, L("Ошибка чтения конфигурации", "Configuration read error"),
                string.Join("\n\n", _startupErrors), L("ОК", "OK"));
        }
        var failed = AllHotkeys.Where(IsHotkeyProblem).ToList();
        if (failed.Count > 0)
        {
            string lines = string.Join("\n", failed.Select(a => "• " + ActionName(a)));
            string message = L("Не удалось зарегистрировать сохранённые горячие клавиши:\n\n", "Could not register the saved hotkeys:\n\n") + lines +
                             L("\n\nКомбинации заняты другими приложениями или недопустимы. Назначьте новые в разделе «Настройки программы».",
                               "\n\nThey are taken by other applications or invalid. Assign new ones in Program settings.");
            Dialogs.Alert(this, L("Горячие клавиши", "Hotkeys"), message, L("ОК", "OK"));
        }
    }

    private void BuildUi()
    {
        _buildingUi = true;
        try
        {
            _monitorDrop?.ClosePopup();
            _resolutionDrop?.ClosePopup();
            _hotkeyRows.Clear();
            _colorWell = null;
            _outlineWell = null;
            _colorHexText = null;
            _outlineHexText = null;
            _profileList = null;
            _activeProfileLabel = null;
            _profileHint = null;
            _profileStatus = null;
            _summaryText = null;
            _monitorDrop = null;
            _resolutionDrop = null;
            _manualW = null;
            _manualH = null;
            _resolutionMsg = null;
            _centerInfo = null;
            _shortcutStatus = null;
            _updateCheckButton = null;
            _updateInstallButton = null;
            _updateActionButton = null;
            _updateStatus = null;
            _dotSwitch = null;
            _dotThicknessRow = null;
            _thicknessSlider = null;
            _lengthSlider = null;
            _gapSlider = null;
            _sizeCard = null;
            _pages.Clear();

            var root = new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(216) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var sidebar = BuildSidebar();
            root.Children.Add(sidebar);

            var area = new Grid { Margin = new Thickness(24, 20, 24, 20) };
            area.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            area.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            _banner = BuildBanner();
            Grid.SetRow(_banner, 0);
            area.Children.Add(_banner);
            _pageHost = new Grid();
            Grid.SetRow(_pageHost, 1);
            area.Children.Add(_pageHost);
            Grid.SetColumn(area, 1);
            root.Children.Add(area);
            Content = root;
            BuildPages();
            Title = L("Crosshair Overlay — настройки", "Crosshair Overlay — settings");
        }
        finally { _buildingUi = false; }
    }

    private Border BuildBanner()
    {
        var close = new Button { Content = "✕", Style = Theme.Style("IconButton"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top };
        close.Click += (_, _) => _banner.Visibility = Visibility.Collapsed;
        _bannerText = Ui.Text("", 13, Theme.Hex("#FFD7DA"), null, true);
        _bannerText.Margin = new Thickness(0, 0, 10, 0);
        _bannerText.LineHeight = 19;
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(_bannerText);
        Grid.SetColumn(close, 1);
        grid.Children.Add(close);
        return new Border
        {
            Background = Theme.Hex("#3B2329"),
            BorderBrush = Theme.Hex("#713A46"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(14, 10, 8, 10),
            Margin = new Thickness(0, 0, 0, 12),
            Visibility = Visibility.Collapsed,
            Child = grid
        };
    }

    private void ShowBanner(string text)
    {
        _bannerText.Text = text;
        _banner.Visibility = Visibility.Visible;
    }

    private void BuildPages()
    {
        _pageHost.Children.Clear();
        _pages.Clear();
        var cross = WrapScroll(BuildCrosshairPage());
        var app = WrapScroll(BuildSettingsPage());
        _pages["crosshair"] = cross;
        _pages["app"] = app;
        _pageHost.Children.Add(cross);
        _pageHost.Children.Add(app);
        foreach (var kv in _pages) kv.Value.Visibility = kv.Key == _currentPage ? Visibility.Visible : Visibility.Collapsed;
    }

    private static ScrollViewer WrapScroll(UIElement content)
    {
        return new ScrollViewer
        {
            Content = content,
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
            CanContentScroll = false
        };
    }

    private void SwitchPage(string page)
    {
        if (page != "crosshair" && page != "app") return;
        bool changed = _currentPage != page;
        _currentPage = page;
        _monitorDrop?.ClosePopup();
        _resolutionDrop?.ClosePopup();
        foreach (var kv in _pages) kv.Value.Visibility = kv.Key == page ? Visibility.Visible : Visibility.Collapsed;
        if (changed && _pages.TryGetValue(page, out var scroll)) scroll.ScrollToTop();
        _buildingUi = true;
        try
        {
            if (_navCrosshair != null) _navCrosshair.IsChecked = page == "crosshair";
            if (_navApp != null) _navApp.IsChecked = page == "app";
        }
        finally { _buildingUi = false; }
    }

    private FrameworkElement MakePageHeader(string title, string subtitle, FrameworkElement? trailing = null)
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 18) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var titles = Ui.VStack(5,
            Ui.Text(title, 27, Theme.Text, FontWeights.SemiBold),
            Ui.Text(subtitle, 13, Theme.Muted, null, true));
        titles.VerticalAlignment = VerticalAlignment.Center;
        grid.Children.Add(titles);
        if (trailing != null)
        {
            trailing.Margin = new Thickness(16, 0, 0, 0);
            trailing.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(trailing, 1);
            grid.Children.Add(trailing);
        }
        return grid;
    }

    private FrameworkElement BuildSidebar()
    {
        var logo = new Canvas { Width = 34, Height = 34, VerticalAlignment = VerticalAlignment.Center };
        var coral = Theme.Hex("#FF6169");
        void AddBar(double left, double top, double w, double h, double radius = 1)
        {
            var bar = new Border { Width = w, Height = h, Background = coral, CornerRadius = new CornerRadius(radius) };
            Canvas.SetLeft(bar, left);
            Canvas.SetTop(bar, top);
            logo.Children.Add(bar);
        }
        AddBar(4, 16, 9, 2);
        AddBar(21, 16, 9, 2);
        AddBar(16, 4, 2, 9);
        AddBar(16, 21, 2, 9);
        AddBar(14.5, 14.5, 5, 5, 2.5);

        var brandText = Ui.VStack(1,
            Ui.Text("Crosshair Overlay", 15.5, Theme.Text, FontWeights.SemiBold),
            Ui.Text("v1.5.1 · Windows", 11, Theme.Dim));
        var brand = Ui.HStack(10, logo, brandText);

        _navCrosshair = new RadioButton
        {
            Content = L("Прицел", "Crosshair"), Style = Theme.Style("NavRadio"), GroupName = "MainNav",
            Tag = "crosshair", IsChecked = _currentPage == "crosshair", Margin = new Thickness(0, 0, 0, 5)
        };
        _navApp = new RadioButton
        {
            Content = L("Настройки программы", "Program settings"), Style = Theme.Style("NavRadio"), GroupName = "MainNav",
            Tag = "app", IsChecked = _currentPage == "app", FontSize = 13.5
        };
        _navCrosshair.Checked += (_, _) => { if (!_buildingUi) SwitchPage("crosshair"); };
        _navApp.Checked += (_, _) => { if (!_buildingUi) SwitchPage("app"); };
        var section = Ui.Text(L("РАЗДЕЛЫ", "SECTIONS"), 10.5, Theme.Dim, FontWeights.SemiBold);
        section.Margin = new Thickness(12, 0, 0, 7);
        var navStack = new StackPanel { Margin = new Thickness(0, 26, 0, 0) };
        navStack.Children.Add(section);
        navStack.Children.Add(_navCrosshair);
        navStack.Children.Add(_navApp);

        var footer = Ui.Text(L(
            "Только визуальный оверлей. Без доступа к файлам и процессу игры.",
            "Visual overlay only. No access to game files or processes."), 11.5, Theme.Dim, null, true);
        footer.LineHeight = 17;

        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.Children.Add(brand);
        Grid.SetRow(navStack, 1);
        grid.Children.Add(navStack);
        Grid.SetRow(footer, 2);
        grid.Children.Add(footer);
        return new Border
        {
            Background = Theme.Side,
            BorderBrush = Theme.LineSoft,
            BorderThickness = new Thickness(0, 0, 1, 0),
            Padding = new Thickness(16, 22, 16, 18),
            Child = grid
        };
    }

    private static TextBlock CardTitle(string text) => Ui.Text(text, 15, Theme.Text, FontWeights.SemiBold);

    private static Brush PreviewBackground()
    {
        var b = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1),
            GradientStops =
            {
                new GradientStop(Color.FromRgb(0x0D, 0x11, 0x17), 0),
                new GradientStop(Color.FromRgb(0x19, 0x20, 0x2B), 0.55),
                new GradientStop(Color.FromRgb(0x23, 0x2A, 0x36), 1)
            }
        };
        b.Freeze();
        return b;
    }

    private FrameworkElement BuildCrosshairPage()
    {
        _preview = new CrosshairElement { Profile = _active, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
        _overlaySwitch = new CheckBox { Style = Theme.Style("Switch"), IsChecked = _settings.OverlayEnabled };
        _overlaySwitch.Checked += (_, _) => OnOverlaySwitchChanged();
        _overlaySwitch.Unchecked += (_, _) => OnOverlaySwitchChanged();
        var toggle = Ui.HStack(10,
            Ui.Text(L("Показывать прицел", "Show crosshair"), 13, Theme.Text),
            _overlaySwitch);
        toggle.VerticalAlignment = VerticalAlignment.Center;

        var root = new StackPanel();
        root.Children.Add(MakePageHeader(
            L("Прицел", "Crosshair"),
            L("Настройте форму и цвет. Изменения сразу отображаются на оверлее.",
              "Tune the shape and color. Changes appear on the overlay immediately."),
            toggle));

        var previewGrid = new Grid();
        previewGrid.Children.Add(_preview);
        var badge = new Border
        {
            Background = Theme.Hex("#B3141820"),
            BorderBrush = Theme.Hex("#324258"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 4, 8, 4),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(12),
            Child = Ui.Text(L("ПРЕВЬЮ В РЕАЛЬНОМ ВРЕМЕНИ", "LIVE PREVIEW"), 10.5, Theme.Hex("#9EB2CC"), FontWeights.SemiBold)
        };
        previewGrid.Children.Add(badge);
        var previewCard = new Border
        {
            Height = 194,
            CornerRadius = new CornerRadius(12),
            BorderBrush = Theme.LineSoft,
            BorderThickness = new Thickness(1),
            ClipToBounds = true,
            Background = PreviewBackground(),
            Margin = new Thickness(0, 0, 0, 16),
            Child = previewGrid
        };
        root.Children.Add(previewCard);

        var columns = new Grid();
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.38, GridUnitType.Star) });
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var left = Ui.VStack(16, BuildShapeCard(), BuildOutlineCard(), BuildDotCard(), BuildSizeCard(), BuildColorsCard());
        var right = Ui.VStack(16, BuildProfilesCard(), BuildHotkeyNoteCard());
        columns.Children.Add(left);
        Grid.SetColumn(right, 2);
        columns.Children.Add(right);
        root.Children.Add(columns);
        ApplyShapeUiState();
        return root;
    }

    private string ShapeName(CrosshairShape shape)
    {
        return shape switch
        {
            CrosshairShape.Cross => L("Крест из 4 линий", "4-line cross"),
            CrosshairShape.TShape => L("T-образный", "T-shaped"),
            CrosshairShape.DotOnly => L("Только точка", "Dot only"),
            _ => shape.ToString()
        };
    }

    private string OutlineName(OutlineMode mode)
    {
        return mode switch
        {
            OutlineMode.None => L("Без обводки", "No outline"),
            OutlineMode.Half => L("Половина обводки", "Half outline"),
            OutlineMode.Full => L("Полная обводка", "Full outline"),
            _ => mode.ToString()
        };
    }

    private Border BuildShapeCard()
    {
        var wrap = new WrapPanel { Margin = new Thickness(0, 10, 0, -8) };
        foreach (CrosshairShape shape in new[] { CrosshairShape.Cross, CrosshairShape.TShape, CrosshairShape.DotOnly })
        {
            var local = shape;
            var rb = new RadioButton
            {
                Content = ShapeName(local), GroupName = "ShapeGroup", Style = Theme.Style("OptionRadio"),
                Tag = local, IsChecked = _active.Shape == local, Margin = new Thickness(0, 0, 8, 8)
            };
            rb.Checked += (_, _) =>
            {
                if (_buildingUi || _active.Shape == local) return;
                _active.Shape = local;
                if (local == CrosshairShape.DotOnly) _active.DotEnabled = true;
                ApplyShapeUiState();
                UpdateCrosshairViews();
                QueueSave();
            };
            wrap.Children.Add(rb);
        }
        return Ui.Card(Ui.VStack(0, CardTitle(L("Форма прицела", "Crosshair shape")), wrap));
    }

    private Border BuildDotCard()
    {
        _dotSwitch = new CheckBox
        {
            Style = Theme.Style("Switch"),
            IsChecked = _active.DotEnabled || _active.Shape == CrosshairShape.DotOnly,
            IsEnabled = _active.Shape != CrosshairShape.DotOnly
        };
        _dotSwitch.Checked += (_, _) => OnDotToggleChanged();
        _dotSwitch.Unchecked += (_, _) => OnDotToggleChanged();
        var toggleRow = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        toggleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        toggleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var labelStack = Ui.VStack(2,
            Ui.Text(L("Показывать точку", "Show dot"), 13, Theme.Muted),
            Ui.Text(L("Отдельная точка в центре прицела.", "Separate dot at the crosshair center."), 11.5, Theme.Dim, null, true));
        labelStack.VerticalAlignment = VerticalAlignment.Center;
        toggleRow.Children.Add(labelStack);
        _dotSwitch.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(_dotSwitch, 1);
        toggleRow.Children.Add(_dotSwitch);

        var row = BuildSliderRow(L("Толщина точки", "Dot thickness"), 1, 20, _active.DotThickness, v =>
        {
            _active.DotThickness = v;
            UpdateCrosshairViews();
            QueueSave();
        }, out _);
        row.Visibility = _active.DotEnabled || _active.Shape == CrosshairShape.DotOnly ? Visibility.Visible : Visibility.Collapsed;
        _dotThicknessRow = row;
        return Ui.Card(Ui.VStack(0, CardTitle(L("Точка в центре", "Center dot")), toggleRow, row));
    }

    private void OnDotToggleChanged()
    {
        if (_buildingUi || _dotSwitch == null) return;
        if (_active.Shape == CrosshairShape.DotOnly) return;
        bool enabled = _dotSwitch.IsChecked == true;
        if (_active.DotEnabled == enabled) return;
        _active.DotEnabled = enabled;
        if (_dotThicknessRow != null) _dotThicknessRow.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        UpdateCrosshairViews();
        QueueSave();
    }

    private void ApplyShapeUiState()
    {
        bool dotOnly = _active.Shape == CrosshairShape.DotOnly;
        if (dotOnly) _active.DotEnabled = true;
        if (_dotSwitch != null)
        {
            bool previous = _buildingUi;
            _buildingUi = true;
            try
            {
                _dotSwitch.IsChecked = _active.DotEnabled;
                _dotSwitch.IsEnabled = !dotOnly;
            }
            finally { _buildingUi = previous; }
        }
        if (_dotThicknessRow != null) _dotThicknessRow.Visibility = _active.DotEnabled ? Visibility.Visible : Visibility.Collapsed;
        if (_thicknessSlider != null) _thicknessSlider.IsEnabled = !dotOnly;
        if (_lengthSlider != null) _lengthSlider.IsEnabled = !dotOnly;
        if (_gapSlider != null) _gapSlider.IsEnabled = !dotOnly;
        if (_sizeCard != null) _sizeCard.Opacity = dotOnly ? 0.42 : 1.0;
    }

    private Border BuildOutlineCard()
    {
        var wrap = new WrapPanel { Margin = new Thickness(0, 10, 0, -8) };
        foreach (OutlineMode mode in Enum.GetValues<OutlineMode>())
        {
            var local = mode;
            var rb = new RadioButton
            {
                Content = OutlineName(local), GroupName = "OutlineGroup", Style = Theme.Style("OptionRadio"),
                Tag = local, IsChecked = _active.Outline == local, Margin = new Thickness(0, 0, 8, 8)
            };
            rb.Checked += (_, _) =>
            {
                if (_buildingUi || _active.Outline == local) return;
                _active.Outline = local;
                UpdateCrosshairViews();
                QueueSave();
            };
            wrap.Children.Add(rb);
        }
        var hint = Ui.Text(L(
            "Половинчатая — только верхние и левые грани; полная — по всему контуру с той же толщиной.",
            "Half — top and left edges only; full — around the whole contour at the same width."), 11.5, Theme.Dim, null, true);
        hint.Margin = new Thickness(0, 4, 0, 0);
        hint.LineHeight = 17;
        return Ui.Card(Ui.VStack(0, CardTitle(L("Обводка", "Outline")), wrap, hint));
    }

    private FrameworkElement BuildSliderRow(string label, double min, double max, int initial, Action<int> changed, out ValueSlider slider)
    {
        var local = new ValueSlider
        {
            Minimum = min, Maximum = max, Value = initial, Integer = true,
            Margin = new Thickness(-4, 7, -4, 0)
        };
        slider = local;
        var grid = new Grid { Margin = new Thickness(0, 13, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var labelTb = Ui.Text(label, 13, Theme.Muted);
        grid.Children.Add(labelTb);
        var valueText = Ui.Text($"{initial} px", 13, Theme.Text, FontWeights.SemiBold);
        Grid.SetColumn(valueText, 1);
        grid.Children.Add(valueText);
        Grid.SetRow(local, 1);
        Grid.SetColumnSpan(local, 2);
        grid.Children.Add(local);
        local.ValueChanged += (_, _) =>
        {
            if (_buildingUi) return;
            int v = (int)Math.Round(local.Value);
            valueText.Text = v + " px";
            changed(v);
        };
        return grid;
    }

    private Border BuildSizeCard()
    {
        var tRow = BuildSliderRow(L("Толщина линий", "Line thickness"), 1, 20, _active.Thickness, v =>
        {
            _active.Thickness = v;
            UpdateCrosshairViews();
            QueueSave();
        }, out var thickness);
        _thicknessSlider = thickness;
        var lRow = BuildSliderRow(L("Длина линий", "Line length"), 1, 100, _active.Length, v =>
        {
            _active.Length = v;
            UpdateCrosshairViews();
            QueueSave();
        }, out var length);
        _lengthSlider = length;
        lRow.Margin = new Thickness(0, 8, 0, 0);
        var gRow = BuildSliderRow(L("Зазор между линиями", "Gap between lines"), 0, 50, _active.Gap, v =>
        {
            _active.Gap = v;
            UpdateCrosshairViews();
            QueueSave();
        }, out var gap);
        _gapSlider = gap;
        gRow.Margin = new Thickness(0, 8, 0, 0);
        _sizeCard = Ui.Card(Ui.VStack(0, CardTitle(L("Размеры", "Size")), tRow, lRow, gRow));
        return _sizeCard;
    }

    private Border BuildColorsCard()
    {
        var colorButton = new Button { Style = Theme.Style("SecondaryButton"), Padding = new Thickness(5), MinHeight = 38, HorizontalAlignment = HorizontalAlignment.Right };
        colorButton.Content = Ui.Swatch(_active.Color, out var colorLayer);
        _colorWell = colorLayer;
        colorButton.Click += (_, _) => OpenColorPicker(false);
        _colorHexText = Ui.Text(_active.Color, 11.5, Theme.Dim);
        _colorHexText.FontFamily = new FontFamily("Consolas");
        var colorRow = new Grid { Margin = new Thickness(0, 13, 0, 10) };
        colorRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        colorRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        colorRow.Children.Add(Ui.VStack(3, Ui.Text(L("Цвет прицела", "Crosshair color"), 13, Theme.Muted), _colorHexText));
        Grid.SetColumn(colorButton, 1);
        colorRow.Children.Add(colorButton);

        var outlineButton = new Button { Style = Theme.Style("SecondaryButton"), Padding = new Thickness(5), MinHeight = 38, HorizontalAlignment = HorizontalAlignment.Right };
        outlineButton.Content = Ui.Swatch(_active.OutlineColor, out var outlineLayer);
        _outlineWell = outlineLayer;
        outlineButton.Click += (_, _) => OpenColorPicker(true);
        _outlineHexText = Ui.Text(_active.OutlineColor, 11.5, Theme.Dim);
        _outlineHexText.FontFamily = new FontFamily("Consolas");
        var outlineRow = new Grid();
        outlineRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        outlineRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        outlineRow.Children.Add(Ui.VStack(3, Ui.Text(L("Цвет обводки", "Outline color"), 13, Theme.Muted), _outlineHexText));
        Grid.SetColumn(outlineButton, 1);
        outlineRow.Children.Add(outlineButton);

        return Ui.Card(Ui.VStack(0, CardTitle(L("Цвета", "Colors")), colorRow, outlineRow));
    }

    private void OpenColorPicker(bool outline)
    {
        string initial = outline ? _active.OutlineColor : _active.Color;
        var dialog = new ColorPickerWindow(initial, L) { Owner = this };
        if (dialog.ShowDialog() == true && !string.IsNullOrEmpty(dialog.ResultHex))
        {
            if (outline) _active.OutlineColor = dialog.ResultHex;
            else _active.Color = dialog.ResultHex;
            UpdateCrosshairViews();
            UpdateSwatchViews();
            QueueSave();
        }
    }

    private void UpdateSwatchViews()
    {
        if (_colorWell != null) _colorWell.Background = new SolidColorBrush(ColorUtil.Parse(_active.Color, Colors.Red));
        if (_outlineWell != null) _outlineWell.Background = new SolidColorBrush(ColorUtil.Parse(_active.OutlineColor, Colors.Black));
        if (_colorHexText != null) _colorHexText.Text = _active.Color;
        if (_outlineHexText != null) _outlineHexText.Text = _active.OutlineColor;
    }

    private Border BuildProfilesCard()
    {
        _activeProfileLabel = Ui.Text(L("Активный: ", "Active: ") + _active.Name, 12, Theme.Muted, null, true);
        _activeProfileLabel.Margin = new Thickness(0, 4, 0, 0);
        _profileList = new ListBox
        {
            Style = Theme.Style("DarkListBox"),
            Height = 176,
            Margin = new Thickness(0, 12, 0, 8),
            SelectionMode = SelectionMode.Single
        };
        PopulateProfileList();
        _profileList.SelectionChanged += OnProfileSelectionChanged;
        _profileHint = Ui.Text("", 11.5, Theme.Dim, null, true);
        _profileHint.LineHeight = 17;
        _profileHint.Margin = new Thickness(0, 0, 0, 10);
        RefreshProfileHint();

        _saveProfileBtn = Ui.Button(L("Сохранить", "Save"), "PrimaryButton");
        _loadProfileBtn = Ui.Button(L("Загрузить", "Load"), "SecondaryButton");
        var newBtn = Ui.Button(L("Создать", "New"), "SecondaryButton");
        _renameProfileBtn = Ui.Button(L("Переименовать", "Rename"), "SecondaryButton");
        _deleteProfileBtn = Ui.Button(L("Удалить", "Delete"), "DangerButton");
        var shareBtn = Ui.Button(L("Поделиться", "Share"), "SecondaryButton");
        var importBtn = Ui.Button(L("Загрузить из файла…", "Import from file…"), "SecondaryButton");
        var buttons = new WrapPanel { Margin = new Thickness(0, 0, -8, -8) };
        void AddButton(Button b)
        {
            b.Margin = new Thickness(0, 0, 8, 8);
            buttons.Children.Add(b);
        }
        AddButton(_saveProfileBtn);
        AddButton(_loadProfileBtn);
        AddButton(newBtn);
        AddButton(_renameProfileBtn);
        AddButton(_deleteProfileBtn);
        AddButton(shareBtn);
        AddButton(importBtn);
        _saveProfileBtn.Click += (_, _) => SaveActiveProfile();
        _loadProfileBtn.Click += (_, _) => LoadSelectedProfile();
        newBtn.Click += (_, _) => CreateProfile();
        _renameProfileBtn.Click += (_, _) => RenameSelectedProfile();
        _deleteProfileBtn.Click += (_, _) => DeleteSelectedProfile();
        shareBtn.Click += (_, _) => ShareActiveProfile();
        importBtn.Click += (_, _) => ImportSharedProfile();

        _profileStatus = Ui.Text("", 12, Theme.Success, null, true);
        _profileStatus.Margin = new Thickness(0, 6, 0, 0);
        RefreshProfileButtons();
        return Ui.Card(Ui.VStack(0, CardTitle(L("Профили", "Profiles")), _activeProfileLabel, _profileList, _profileHint, buttons, _profileStatus));
    }

    private void PopulateProfileList()
    {
        if (_profileList == null) return;
        _profileListUpdating = true;
        try
        {
            _profileList.Items.Clear();
            ListBoxItem? toSelect = null;
            foreach (var p in _profiles)
            {
                bool isActive = ReferenceEquals(p, _active) || string.Equals(p.Name, _active.Name, StringComparison.OrdinalIgnoreCase);
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(new Border
                {
                    Width = 6, Height = 6, CornerRadius = new CornerRadius(3),
                    Background = isActive ? Theme.Accent : Brushes.Transparent,
                    VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0)
                });
                row.Children.Add(Ui.Text(p.Name, 13, isActive ? Theme.Text : Theme.Hex("#D6DCE8"), isActive ? FontWeights.SemiBold : FontWeights.Normal));
                var item = new ListBoxItem { Content = row, Tag = p.Name, Style = Theme.Style("ProfileItem") };
                _profileList.Items.Add(item);
                if (string.Equals(p.Name, _selectedProfile, StringComparison.Ordinal)) toSelect = item;
            }
            _profileList.SelectedItem = toSelect;
        }
        finally { _profileListUpdating = false; }
    }

    private void OnProfileSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_buildingUi || _profileListUpdating) return;
        if (_profileList?.SelectedItem is ListBoxItem li && li.Tag is string name)
        {
            _selectedProfile = name;
            RefreshProfileHint();
            RefreshProfileButtons();
        }
    }

    private void RefreshProfileHint()
    {
        if (_profileHint == null) return;
        if (!_profiles.Any(p => p.Name == _selectedProfile)) _profileHint.Text = "";
        else if (string.Equals(_selectedProfile, _active.Name, StringComparison.OrdinalIgnoreCase))
            _profileHint.Text = L("Выбран активный профиль.", "The active profile is selected.");
        else
            _profileHint.Text = string.Format(L(
                "Выбран «{0}». Нажмите «Загрузить», чтобы применить.",
                "Selected “{0}”. Click Load to apply."), _selectedProfile);
    }

    private void RefreshProfileButtons()
    {
        bool has = _profiles.Any(p => p.Name == _selectedProfile);
        if (_loadProfileBtn != null) _loadProfileBtn.IsEnabled = has && !string.Equals(_selectedProfile, _active.Name, StringComparison.OrdinalIgnoreCase);
        if (_renameProfileBtn != null) _renameProfileBtn.IsEnabled = has;
        if (_deleteProfileBtn != null) _deleteProfileBtn.IsEnabled = has;
    }

    private void ShowProfileStatus(string text)
    {
        if (_profileStatus == null) return;
        _profileStatus.Text = text;
        _statusTimer.Stop();
        _statusTimer.Start();
    }

    private string? ValidateProfileName(string name, string? except = null)
    {
        if (_profiles.Any(p => !string.Equals(p.Name, except, StringComparison.OrdinalIgnoreCase) &&
                               string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)))
            return L("Профиль с таким именем уже существует.", "A profile with this name already exists.");
        return null;
    }

    private void SaveActiveProfile()
    {
        if (TrySaveState(out string? error))
            ShowProfileStatus(L("Сохранено", "Saved"));
        else
            ShowSaveErrorDialog(error!);
    }

    private void LoadSelectedProfile()
    {
        var target = _profiles.FirstOrDefault(p => p.Name == _selectedProfile);
        if (target == null) return;
        _active = target;
        _settings.ActiveProfile = target.Name;
        _selectedProfile = target.Name;
        UpdateCrosshairViews();
        BuildUi();
        ShowProfileStatus(L("Профиль загружен", "Profile loaded"));
        QueueSave();
    }

    private void CreateProfile()
    {
        string baseName = L("Новый профиль", "New profile");
        string suggested = baseName;
        int n = 2;
        while (_profiles.Any(p => string.Equals(p.Name, suggested, StringComparison.OrdinalIgnoreCase)))
            suggested = baseName + " " + n++;
        string? name = TextPromptWindow.Prompt(this,
            L("Новый профиль", "New profile"),
            L("Введите имя нового профиля. Он начнётся с текущих настроек прицела.",
              "Enter a name for the new profile. It starts with the current crosshair settings."),
            suggested, L("Создать", "Create"), L("Отмена", "Cancel"), L,
            value => ValidateProfileName(value));
        if (name == null) return;
        var profile = _active.Copy(name);
        _profiles.Add(profile);
        _active = profile;
        _settings.ActiveProfile = name;
        _selectedProfile = name;
        UpdateCrosshairViews();
        BuildUi();
        ShowProfileStatus(L("Профиль создан", "Profile created"));
        QueueSave();
    }

    private void RenameSelectedProfile()
    {
        var profile = _profiles.FirstOrDefault(p => p.Name == _selectedProfile);
        if (profile == null) return;
        string oldName = profile.Name;
        string? name = TextPromptWindow.Prompt(this,
            L("Переименовать профиль", "Rename profile"),
            L("Введите новое имя профиля.", "Enter a new profile name."),
            oldName, L("Переименовать", "Rename"), L("Отмена", "Cancel"), L,
            value => ValidateProfileName(value, oldName));
        if (name == null || string.Equals(name, oldName, StringComparison.Ordinal)) return;
        bool wasActive = ReferenceEquals(profile, _active);
        profile.Name = name;
        if (wasActive) _settings.ActiveProfile = name;
        _selectedProfile = name;
        BuildUi();
        ShowProfileStatus(L("Профиль переименован", "Profile renamed"));
        QueueSave();
    }

    private void DeleteSelectedProfile()
    {
        var profile = _profiles.FirstOrDefault(p => p.Name == _selectedProfile);
        if (profile == null) return;
        if (_profiles.Count <= 1)
        {
            Dialogs.Alert(this, L("Профили", "Profiles"),
                L("Нельзя удалить единственный профиль.", "The only profile cannot be deleted."), L("ОК", "OK"));
            return;
        }
        bool confirmed = Dialogs.Confirm(this, L("Удалить профиль", "Delete profile"),
            string.Format(L("Удалить профиль «{0}»? Это действие нельзя отменить.", "Delete the profile “{0}”? This cannot be undone."), profile.Name),
            L("Удалить", "Delete"), L("Отмена", "Cancel"), true);
        if (!confirmed) return;
        bool wasActive = ReferenceEquals(profile, _active);
        _profiles.Remove(profile);
        if (wasActive)
        {
            _active = _profiles[0];
            _settings.ActiveProfile = _active.Name;
        }
        _selectedProfile = _active.Name;
        UpdateCrosshairViews();
        BuildUi();
        ShowProfileStatus(L("Профиль удалён", "Profile deleted"));
        QueueSave();
    }

    private void ShareActiveProfile()
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = L("Поделиться профилем", "Share profile"),
            FileName = SafeProfileFileName(_active.Name),
            DefaultExt = ".json",
            Filter = L("Профиль Crosshair Overlay (*.json)|*.json|Все файлы (*.*)|*.*",
                "Crosshair Overlay profile (*.json)|*.json|All files (*.*)|*.*"),
            AddExtension = true,
            OverwritePrompt = true,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            File.WriteAllText(dialog.FileName, ProfileShareCodec.Serialize(_active), new UTF8Encoding(false));
            ShowProfileStatus(string.Format(L("Профиль сохранён в файл: {0}", "Profile saved to file: {0}"), dialog.FileName));
        }
        catch (Exception ex)
        {
            Dialogs.Alert(this, L("Ошибка сохранения профиля", "Profile save error"),
                L("Не удалось сохранить профиль в файл.\n\n", "Could not save the profile to the file.\n\n") + ex.Message,
                L("ОК", "OK"));
        }
    }

    private void ImportSharedProfile()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = L("Загрузить профиль из файла", "Import profile from file"),
            Filter = L("Профиль Crosshair Overlay (*.json)|*.json|Все файлы (*.*)|*.*",
                "Crosshair Overlay profile (*.json)|*.json|All files (*.*)|*.*"),
            CheckFileExists = true,
            Multiselect = false,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var info = new FileInfo(dialog.FileName);
            if (info.Length > 1024 * 1024)
            {
                Dialogs.Alert(this, L("Профиль не загружен", "Profile not imported"),
                    L("Файл слишком большой для профиля прицела (максимум 1 МБ).",
                      "The file is too large to be a crosshair profile (1 MB maximum)."), L("ОК", "OK"));
                return;
            }
            var imported = ProfileShareCodec.Deserialize(File.ReadAllText(dialog.FileName, Encoding.UTF8), out string? error);
            if (imported == null)
            {
                string message = error == "invalid-format"
                    ? L("Файл не является профилем Crosshair Overlay (ожидается формат CrosshairOverlayProfile, версия 1).",
                        "The file is not a Crosshair Overlay profile (format CrosshairOverlayProfile, version 1 expected).")
                    : L("Не удалось прочитать профиль: ", "Could not read the profile: ") + error;
                Dialogs.Alert(this, L("Профиль не загружен", "Profile not imported"), message, L("ОК", "OK"));
                return;
            }
            imported.Name = MakeUniqueProfileName(imported.Name);
            _profiles.Add(imported);
            _active = imported;
            _settings.ActiveProfile = imported.Name;
            _selectedProfile = imported.Name;
            UpdateCrosshairViews();
            BuildUi();
            ShowProfileStatus(string.Format(L("Профиль загружен из файла: {0}", "Profile imported as: {0}"), imported.Name));
            QueueSave();
        }
        catch (Exception ex)
        {
            Dialogs.Alert(this, L("Профиль не загружен", "Profile not imported"),
                L("Не удалось загрузить профиль из файла.\n\n", "Could not import the profile from the file.\n\n") + ex.Message,
                L("ОК", "OK"));
        }
    }

    private string MakeUniqueProfileName(string baseName)
    {
        string root = (baseName ?? "").Trim();
        if (root.Length == 0) root = L("Импортированный профиль", "Imported profile");
        if (root.Length > 40) root = root[..40].Trim();
        string candidate = root;
        int suffixNumber = 2;
        while (_profiles.Any(p => string.Equals(p.Name, candidate, StringComparison.OrdinalIgnoreCase)))
        {
            string suffix = " (" + suffixNumber++ + ")";
            string prefix = root.Length + suffix.Length > 40 ? root[..(40 - suffix.Length)].TrimEnd() : root;
            candidate = prefix + suffix;
        }
        return candidate;
    }

    private static string SafeProfileFileName(string name)
    {
        string value = (name ?? "").Trim();
        if (string.IsNullOrWhiteSpace(value)) value = "profile";
        char[] invalid = Path.GetInvalidFileNameChars();
        char[] chars = value.Select(ch => invalid.Contains(ch) || char.IsControl(ch) ? '_' : ch).ToArray();
        string safe = new string(chars).Trim().TrimEnd('.');
        if (safe.Length == 0) safe = "profile";
        if (safe.Length > 48) safe = safe[..48].Trim().TrimEnd('.');
        if (safe.Length == 0) safe = "profile";
        return "CrosshairOverlay-profile-" + safe + ".json";
    }

    private Border BuildHotkeyNoteCard()
    {
        _summaryText = Ui.Text(BuildHotkeySummary(), 12.5, Theme.Muted, null, true);
        _summaryText.LineHeight = 20;
        _summaryText.Margin = new Thickness(0, 8, 0, 0);
        var hint = Ui.Text(L("Назначаются в разделе «Настройки программы». По умолчанию не заданы.",
            "Set them in Program settings. None are assigned by default."), 11.5, Theme.Dim, null, true);
        hint.Margin = new Thickness(0, 8, 0, 0);
        hint.LineHeight = 17;
        return Ui.Card(Ui.VStack(0, CardTitle(L("Горячие клавиши", "Hotkeys")), _summaryText, hint));
    }

    private string BuildHotkeySummary()
    {
        var lines = new List<string>();
        foreach (var action in AllHotkeys)
        {
            var def = GetHotkey(action);
            lines.Add(ActionName(action) + ": " + (def.IsEmpty ? L("не назначена", "not set") : HotkeyUtil.Format(def)));
        }
        return string.Join("\n", lines);
    }

    private void RefreshHotkeySummary()
    {
        if (_summaryText != null) _summaryText.Text = BuildHotkeySummary();
    }

    private FrameworkElement BuildSettingsPage()
    {
        var root = new StackPanel();
        root.Children.Add(MakePageHeader(
            L("Настройки программы", "Program settings"),
            L("Язык интерфейса, положение прицела, ярлык, обновления и глобальные горячие клавиши.",
              "Interface language, crosshair position, desktop shortcut, updates, and global hotkeys.")));
        root.Children.Add(Ui.VStack(16, BuildLanguageCard(), BuildDisplayCard(), BuildShortcutCard(), BuildUpdatesCard(), BuildHotkeysCard()));
        var path = Ui.Text(string.Format(L(
            "Файлы конфигурации: {0} (settings.json, profiles.json)",
            "Configuration files: {0} (settings.json, profiles.json)"), _store.DataDir), 11.5, Theme.Dim, null, true);
        path.Margin = new Thickness(2, 14, 0, 0);
        path.LineHeight = 17;
        root.Children.Add(path);
        return root;
    }

    private Border BuildLanguageCard()
    {
        var row = new WrapPanel { Margin = new Thickness(0, 12, 0, -8) };
        var ru = new RadioButton
        {
            Content = "Русский", GroupName = "LangGroup", Style = Theme.Style("OptionRadio"),
            Tag = "ru", IsChecked = _settings.Language == "ru", Margin = new Thickness(0, 0, 8, 8)
        };
        var en = new RadioButton
        {
            Content = "English", GroupName = "LangGroup", Style = Theme.Style("OptionRadio"),
            Tag = "en", IsChecked = _settings.Language == "en", Margin = new Thickness(0, 0, 8, 8)
        };
        ru.Checked += (_, _) => { if (!_buildingUi) ChangeLanguage("ru"); };
        en.Checked += (_, _) => { if (!_buildingUi) ChangeLanguage("en"); };
        row.Children.Add(ru);
        row.Children.Add(en);
        return Ui.Card(Ui.VStack(0, CardTitle(L("Язык интерфейса", "Interface language")), row));
    }

    private void ChangeLanguage(string language)
    {
        if (language == _settings.Language) return;
        _settings.Language = language;
        BuildUi();
        if (!TrySaveState(out string? error)) ShowSaveErrorDialog(error!);
    }

    private Border BuildDisplayCard()
    {
        var stack = new StackPanel();
        stack.Children.Add(CardTitle(L("Позиция прицела", "Crosshair position")));
        var sub = Ui.Text(L(
            "Выберите монитор и разрешение. Разрешение задаёт прямоугольник от левого верхнего угла монитора; центр этого прямоугольника — центр прицела.",
            "Choose a monitor and a resolution. The resolution defines a rectangle from the monitor's top-left corner; the center of that rectangle is the crosshair center."), 12.5, Theme.Muted, null, true);
        sub.Margin = new Thickness(0, 4, 0, 14);
        sub.LineHeight = 18;
        stack.Children.Add(sub);

        var monitorLabel = Ui.Text(L("Монитор", "Monitor"), 12, Theme.Muted);
        monitorLabel.Margin = new Thickness(0, 0, 0, 5);
        stack.Children.Add(monitorLabel);
        _monitorDrop = new DropdownBox();
        _monitorDrop.SelectionChanged += (_, _) => OnMonitorChanged();
        stack.Children.Add(_monitorDrop);

        var resolutionLabel = Ui.Text(L("Разрешение", "Resolution"), 12, Theme.Muted);
        resolutionLabel.Margin = new Thickness(0, 12, 0, 5);
        stack.Children.Add(resolutionLabel);
        _resolutionDrop = new DropdownBox();
        _resolutionDrop.SelectionChanged += (_, _) => OnResolutionChanged();
        stack.Children.Add(_resolutionDrop);

        _manualW = new TextBox
        {
            Style = Theme.Style("InputTextBox"), Width = 82, MaxLength = 5,
            TextAlignment = TextAlignment.Center, Height = 34, MinHeight = 34, Margin = new Thickness(0)
        };
        _manualH = new TextBox
        {
            Style = Theme.Style("InputTextBox"), Width = 82, MaxLength = 5,
            TextAlignment = TextAlignment.Center, Height = 34, MinHeight = 34, Margin = new Thickness(0)
        };
        _manualW.KeyDown += ManualFieldKeyDown;
        _manualH.KeyDown += ManualFieldKeyDown;
        var apply = Ui.Button(L("Применить", "Apply"), "SecondaryButton");
        apply.Padding = new Thickness(12, 6, 12, 6);
        apply.Click += (_, _) => ApplyResolution();
        var manualRow = Ui.HStack(8,
            Ui.Text(L("Ширина", "Width"), 12.5, Theme.Muted), _manualW, Ui.Text("px", 12, Theme.Dim),
            Ui.Text("×", 14, Theme.Dim),
            Ui.Text(L("Высота", "Height"), 12.5, Theme.Muted), _manualH, Ui.Text("px", 12, Theme.Dim), apply);
        manualRow.Margin = new Thickness(0, 12, 0, 0);
        stack.Children.Add(manualRow);

        _resolutionMsg = Ui.Text("", 12.5, Theme.Danger, null, true);
        _resolutionMsg.Margin = new Thickness(0, 10, 0, 0);
        _resolutionMsg.LineHeight = 18;
        _resolutionMsg.Visibility = Visibility.Collapsed;
        stack.Children.Add(_resolutionMsg);

        _centerInfo = Ui.Text("", 12.5, Theme.Hex("#B9C9E6"), null, true);
        _centerInfo.Margin = new Thickness(0, 8, 0, 0);
        _centerInfo.LineHeight = 18;
        stack.Children.Add(_centerInfo);
        RefreshDisplayControls(true);
        return Ui.Card(stack);
    }

    private List<DropdownItem> BuildMonitorItems()
    {
        var items = new List<DropdownItem>();
        int nonPrimary = 0;
        foreach (var m in _monitors)
        {
            string prefix = m.IsPrimary ? L("Основной", "Primary") : L("Монитор ", "Monitor ") + (++nonPrimary);
            string text = $"{prefix} · {m.Width}×{m.Height}";
            if (!string.IsNullOrEmpty(m.DeviceName)) text += " · " + m.DeviceName;
            items.Add(new DropdownItem { Value = m.DeviceName, Text = text });
        }
        return items;
    }

    private MonitorInfo ResolveMonitor()
    {
        if (!string.IsNullOrEmpty(_settings.MonitorDevice))
        {
            var exact = _monitors.FirstOrDefault(m => m.DeviceName == _settings.MonitorDevice);
            if (exact != null) return exact;
        }
        return _monitors.FirstOrDefault(m => m.IsPrimary) ?? _monitors[0];
    }

    private (int W, int H) EffectiveResolution(MonitorInfo monitor, out bool fallback)
    {
        fallback = false;
        if (_settings.UseNativeResolution) return (monitor.Width, monitor.Height);
        if (_settings.OverlayWidth > monitor.Width || _settings.OverlayHeight > monitor.Height)
        {
            fallback = true;
            return (monitor.Width, monitor.Height);
        }
        return (_settings.OverlayWidth, _settings.OverlayHeight);
    }

    private void RefreshDisplayControls(bool refillFields)
    {
        if (_monitorDrop == null || _resolutionDrop == null) return;
        var mon = ResolveMonitor();
        _monitorDrop.SetItems(BuildMonitorItems(), mon.DeviceName);
        var choices = new List<DropdownItem>
        {
            new() { Value = "native", Text = string.Format(L("Текущее разрешение ({0}×{1})", "Current resolution ({0}×{1})"), mon.Width, mon.Height) }
        };
        foreach (var p in ResolutionPresets)
        {
            if (p.W <= mon.Width && p.H <= mon.Height)
                choices.Add(new DropdownItem { Value = $"{p.W}x{p.H}", Text = $"{p.W} × {p.H}" });
        }
        choices.Add(new DropdownItem { Value = "custom", Text = L("Другое (вручную)…", "Custom…") });
        string selected = "native";
        if (!_settings.UseNativeResolution)
        {
            var match = ResolutionPresets.FirstOrDefault(p => p.W == _settings.OverlayWidth && p.H == _settings.OverlayHeight && p.W <= mon.Width && p.H <= mon.Height);
            selected = match.W > 0 ? $"{match.W}x{match.H}" : "custom";
        }
        _resolutionDrop.SetItems(choices, selected);
        if (refillFields && _manualW != null && _manualH != null)
        {
            if (_settings.UseNativeResolution)
            {
                _manualW.Text = mon.Width.ToString(CultureInfo.InvariantCulture);
                _manualH.Text = mon.Height.ToString(CultureInfo.InvariantCulture);
            }
            else
            {
                _manualW.Text = _settings.OverlayWidth.ToString(CultureInfo.InvariantCulture);
                _manualH.Text = _settings.OverlayHeight.ToString(CultureInfo.InvariantCulture);
            }
        }
        UpdateResolutionInfo(mon);
    }

    private void UpdateResolutionInfo(MonitorInfo mon)
    {
        var (w, h) = EffectiveResolution(mon, out bool fallback);
        if (_resolutionMsg != null)
        {
            if (!_settings.UseNativeResolution && fallback)
            {
                _resolutionMsg.Text = L(
                    "Пользовательское разрешение больше выбранного монитора — временно используется текущее разрешение монитора.",
                    "The custom resolution is larger than the selected monitor — its current resolution is used temporarily.");
                _resolutionMsg.Foreground = Theme.Warn;
                _resolutionMsg.Visibility = Visibility.Visible;
            }
            else
            {
                _resolutionMsg.Visibility = Visibility.Collapsed;
            }
        }
        if (_centerInfo != null)
            _centerInfo.Text = string.Format(L(
                "Центр прицела: X = {0:0.#} px, Y = {1:0.#} px от левого верхнего угла монитора.",
                "Crosshair center: X = {0:0.#} px, Y = {1:0.#} px from the monitor's top-left corner."), w / 2.0, h / 2.0);
    }

    private void SetResolutionMessage(string text, bool warning = false)
    {
        if (_resolutionMsg == null) return;
        _resolutionMsg.Text = text;
        _resolutionMsg.Foreground = warning ? Theme.Warn : Theme.Danger;
        _resolutionMsg.Visibility = Visibility.Visible;
    }

    private void ClearResolutionMessage()
    {
        if (_resolutionMsg != null) _resolutionMsg.Visibility = Visibility.Collapsed;
    }

    private void OnMonitorChanged()
    {
        if (_buildingUi || _monitorDrop == null) return;
        string? value = _monitorDrop.SelectedValue;
        if (value == null || !_monitors.Any(m => m.DeviceName == value)) return;
        _settings.MonitorDevice = value;
        ClearResolutionMessage();
        RefreshDisplayControls(true);
        RefreshLayout();
        QueueSave();
    }

    private static bool TryParseResolutionKey(string key, out int w, out int h)
    {
        w = h = 0;
        var parts = key.Split('x');
        return parts.Length == 2 && int.TryParse(parts[0], out w) && int.TryParse(parts[1], out h);
    }

    private void OnResolutionChanged()
    {
        if (_buildingUi || _resolutionDrop == null) return;
        string value = _resolutionDrop.SelectedValue ?? "native";
        var mon = ResolveMonitor();
        if (value == "native")
        {
            _settings.UseNativeResolution = true;
        }
        else if (value == "custom")
        {
            if (_settings.UseNativeResolution)
            {
                _settings.OverlayWidth = mon.Width;
                _settings.OverlayHeight = mon.Height;
            }
            _settings.UseNativeResolution = false;
        }
        else if (TryParseResolutionKey(value, out int w, out int h) && w >= 320 && h >= 320 && w <= mon.Width && h <= mon.Height)
        {
            _settings.UseNativeResolution = false;
            _settings.OverlayWidth = w;
            _settings.OverlayHeight = h;
        }
        else
        {
            RefreshDisplayControls(true);
            SetResolutionMessage(string.Format(L(
                "Разрешение не может превышать размеры выбранного монитора ({0}×{1}).",
                "The resolution cannot exceed the selected monitor ({0}×{1})."), mon.Width, mon.Height));
            return;
        }
        ClearResolutionMessage();
        RefreshDisplayControls(true);
        RefreshLayout();
        QueueSave();
        if (value == "custom" && _manualW != null)
        {
            _manualW.Focus();
            _manualW.SelectAll();
        }
    }

    private void ManualFieldKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            ApplyResolution();
        }
    }

    private void ApplyResolution()
    {
        if (_buildingUi) return;
        var mon = ResolveMonitor();
        string ws = _manualW?.Text.Trim() ?? "";
        string hs = _manualH?.Text.Trim() ?? "";
        if (!int.TryParse(ws, NumberStyles.None, CultureInfo.InvariantCulture, out int w) ||
            !int.TryParse(hs, NumberStyles.None, CultureInfo.InvariantCulture, out int h))
        {
            SetResolutionMessage(L("Введите ширину и высоту целыми числами.", "Enter width and height as whole numbers."));
            return;
        }
        if (w < 320 || h < 320 || w > 16384 || h > 16384)
        {
            SetResolutionMessage(L("Допустимый диапазон: 320–16384 px.", "Allowed range: 320–16384 px."));
            return;
        }
        if (w > mon.Width || h > mon.Height)
        {
            SetResolutionMessage(string.Format(L(
                "Разрешение не может превышать размеры выбранного монитора ({0}×{1}).",
                "The resolution cannot exceed the selected monitor ({0}×{1})."), mon.Width, mon.Height));
            return;
        }
        _settings.UseNativeResolution = false;
        _settings.OverlayWidth = w;
        _settings.OverlayHeight = h;
        ClearResolutionMessage();
        RefreshDisplayControls(true);
        RefreshLayout();
        QueueSave();
    }

    private Border BuildShortcutCard()
    {
        var desc = Ui.Text(L(
            "Ярлык будет указывать на этот exe и использовать иконку прицела. Права администратора не нужны.",
            "The shortcut will point to this exe and use the crosshair icon. Administrator rights are not required."), 12.5, Theme.Muted, null, true);
        desc.Margin = new Thickness(0, 4, 0, 0);
        desc.LineHeight = 18;
        var createButton = Ui.Button(L("Создать ярлык на рабочем столе", "Create desktop shortcut"), "SecondaryButton");
        createButton.Click += (_, _) => CreateShortcutFromUi();
        var deleteButton = Ui.Button(L("Удалить ярлык с рабочего стола", "Delete desktop shortcut"), "SecondaryButton");
        deleteButton.Click += (_, _) => DeleteShortcutFromUi();
        var buttonRow = new WrapPanel { Margin = new Thickness(0, 12, -10, -8) };
        createButton.Margin = new Thickness(0, 0, 10, 8);
        deleteButton.Margin = new Thickness(0, 0, 10, 8);
        buttonRow.Children.Add(createButton);
        buttonRow.Children.Add(deleteButton);
        _shortcutStatus = Ui.Text("", 12.5, Theme.Success, null, true);
        _shortcutStatus.Margin = new Thickness(0, 10, 0, 0);
        _shortcutStatus.LineHeight = 18;
        _shortcutStatus.Visibility = Visibility.Collapsed;
        return Ui.Card(Ui.VStack(0, CardTitle(L("Ярлык на рабочем столе", "Desktop shortcut")), desc, buttonRow, _shortcutStatus));
    }

    private void CreateShortcutFromUi()
    {
        string? path = CreateDesktopShortcut(out string? error);
        if (_shortcutStatus == null) return;
        if (path != null)
        {
            _shortcutStatus.Text = string.Format(L("Ярлык создан: {0}", "Shortcut created: {0}"), path);
            _shortcutStatus.Foreground = Theme.Success;
        }
        else
        {
            _shortcutStatus.Text = L("Не удалось создать ярлык: ", "Could not create the shortcut: ") + error;
            _shortcutStatus.Foreground = Theme.Danger;
        }
        _shortcutStatus.Visibility = Visibility.Visible;
    }

    private void DeleteShortcutFromUi()
    {
        if (_shortcutStatus == null) return;
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        string shortcutPath = Path.Combine(desktop, "Crosshair Overlay.lnk");
        if (string.IsNullOrWhiteSpace(desktop) || !File.Exists(shortcutPath))
        {
            _shortcutStatus.Text = L("Ярлык на рабочем столе не найден.", "No desktop shortcut was found.");
            _shortcutStatus.Foreground = Theme.Muted;
        }
        else
        {
            try
            {
                File.Delete(shortcutPath);
                _shortcutStatus.Text = L("Ярлык удалён с рабочего стола.", "Desktop shortcut deleted.");
                _shortcutStatus.Foreground = Theme.Success;
            }
            catch (Exception ex)
            {
                _shortcutStatus.Text = L("Не удалось удалить ярлык: ", "Could not delete the shortcut: ") + ex.Message;
                _shortcutStatus.Foreground = Theme.Danger;
            }
        }
        _shortcutStatus.Visibility = Visibility.Visible;
    }

    private static string? CreateDesktopShortcut(out string? error)
    {
        error = null;
        object? shell = null;
        object? shortcut = null;
        try
        {
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (string.IsNullOrWhiteSpace(desktop)) throw new InvalidOperationException("Папка рабочего стола не найдена.");
            string candidate = Path.Combine(AppContext.BaseDirectory, "CrosshairOverlay.exe");
            string exe = File.Exists(candidate) ? candidate : (Environment.ProcessPath ?? "");
            if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) throw new InvalidOperationException("Не найден исполняемый файл приложения.");
            string shortcutPath = Path.Combine(desktop, "Crosshair Overlay.lnk");
            Type? shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) throw new InvalidOperationException("Компонент WScript.Shell недоступен.");
            shell = Activator.CreateInstance(shellType);
            if (shell == null) throw new InvalidOperationException("Не удалось создать WScript.Shell.");
            shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { shortcutPath });
            if (shortcut == null) throw new InvalidOperationException("Не удалось создать объект ярлыка.");
            Type shortcutType = shortcut.GetType();
            shortcutType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { exe });
            shortcutType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { Path.GetDirectoryName(exe) ?? "" });
            shortcutType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { exe + ",0" });
            shortcutType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { "Crosshair Overlay" });
            shortcutType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
            return shortcutPath;
        }
        catch (Exception ex)
        {
            error = ex.GetBaseException().Message;
            return null;
        }
        finally
        {
            if (shortcut != null) { try { Marshal.FinalReleaseComObject(shortcut); } catch { } }
            if (shell != null) { try { Marshal.FinalReleaseComObject(shell); } catch { } }
        }
    }

    private static Version NormalizeVersion(Version version)
    {
        return new Version(version.Major, version.Minor, Math.Max(0, version.Build), Math.Max(0, version.Revision));
    }

    private static HttpClient CreateUpdateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("CrosshairOverlay/" + CurrentAppVersionText);
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        client.DefaultRequestHeaders.TryAddWithoutValidation("X-GitHub-Api-Version", "2022-11-28");
        return client;
    }

    private static Version? ParseReleaseVersion(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return null;
        string value = tag.Trim();
        if (value.StartsWith('v') || value.StartsWith('V')) value = value[1..];
        int cut = value.IndexOfAny(new[] { '-', '+', ' ' });
        if (cut >= 0) value = value[..cut];
        string[] parts = value.Split('.');
        if (parts.Length < 2 || parts.Length > 4) return null;
        var numbers = new int[4];
        for (int i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]) || numbers[i] < 0) return null;
        }
        return new Version(numbers[0], numbers[1], numbers[2], numbers[3]);
    }

    private static bool IsAllowedReleaseUrl(string url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
               uri.Scheme == Uri.UriSchemeHttps &&
               uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase) &&
               uri.AbsolutePath.StartsWith("/" + GitHubOwner + "/" + GitHubRepo + "/", StringComparison.OrdinalIgnoreCase);
    }

    private Border BuildUpdatesCard()
    {
        var desc = Ui.Text(L(
            "Проверяет последний опубликованный релиз на GitHub при запуске и по кнопке. Новую версию можно скачать вручную или установить автоматически.",
            "Checks the latest published GitHub release at startup and on demand. A new version can be downloaded manually or installed automatically."), 12.5, Theme.Muted, null, true);
        desc.Margin = new Thickness(0, 4, 0, 0);
        desc.LineHeight = 18;
        var current = Ui.Text(string.Format(L("Текущая версия: {0}", "Current version: {0}"), CurrentAppVersionText), 12.5, Theme.Muted);
        current.Margin = new Thickness(0, 8, 0, 0);
        _updateCheckButton = Ui.Button(L("Проверить обновления", "Check for updates"), "SecondaryButton");
        _updateCheckButton.Margin = new Thickness(0, 12, 10, 0);
        _updateCheckButton.Click += async (_, _) => await CheckForUpdatesAsync();
        _updateInstallButton = Ui.Button(L("Автообновление", "Auto-update"), "PrimaryButton");
        _updateInstallButton.Margin = new Thickness(0, 12, 10, 0);
        _updateInstallButton.Visibility = Visibility.Collapsed;
        _updateInstallButton.Click += async (_, _) => await BeginAutoUpdateAsync();
        _updateActionButton = Ui.Button(L("Открыть релиз", "Open release"), "SecondaryButton");
        _updateActionButton.Margin = new Thickness(0, 12, 0, 0);
        _updateActionButton.Visibility = Visibility.Collapsed;
        _updateActionButton.Click += (_, _) => OpenUpdateRelease();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        buttons.Children.Add(_updateCheckButton);
        buttons.Children.Add(_updateInstallButton);
        buttons.Children.Add(_updateActionButton);
        _updateStatus = Ui.Text("", 12.5, Theme.Muted, null, true);
        _updateStatus.Margin = new Thickness(0, 10, 0, 0);
        _updateStatus.LineHeight = 18;
        ApplyUpdateView();
        return Ui.Card(Ui.VStack(0, CardTitle(L("Обновления", "Updates")), desc, current, buttons, _updateStatus));
    }

    private void ApplyUpdateView()
    {
        if (_updateStatus == null) return;
        bool busy = _updateBusy;
        bool actions = _updateState is UpdateCheckState.Available or UpdateCheckState.DownloadError;
        bool canAutoInstall = actions && !string.IsNullOrEmpty(_latestDownloadUrl) && !string.IsNullOrEmpty(_latestDigest);
        if (_updateCheckButton != null)
        {
            _updateCheckButton.IsEnabled = !busy;
            _updateCheckButton.Content = _updateState == UpdateCheckState.Checking
                ? L("Проверка…", "Checking…") : L("Проверить обновления", "Check for updates");
        }
        if (_updateInstallButton != null)
        {
            _updateInstallButton.IsEnabled = !busy;
            _updateInstallButton.Visibility = canAutoInstall && !busy ? Visibility.Visible : Visibility.Collapsed;
            _updateInstallButton.Content = _updateState switch
            {
                UpdateCheckState.Downloading => L("Скачивание…", "Downloading…"),
                UpdateCheckState.Verifying => L("Проверка файла…", "Verifying…"),
                _ => L("Автообновление", "Auto-update")
            };
        }
        if (_updateActionButton != null)
        {
            _updateActionButton.IsEnabled = !busy;
            _updateActionButton.Visibility = actions && !busy ? Visibility.Visible : Visibility.Collapsed;
        }

        string text;
        Brush color = Theme.Muted;
        switch (_updateState)
        {
            case UpdateCheckState.Checking:
                text = L("Проверяем GitHub…", "Checking GitHub…");
                break;
            case UpdateCheckState.UpToDate:
                text = string.Format(L("Установлена последняя версия: {0}.", "You have the latest version installed: {0}."), CurrentAppVersionText);
                color = Theme.Success;
                break;
            case UpdateCheckState.Available:
                text = string.Format(L("Доступна новая версия {0} (установлена {1}).", "A new version {0} is available (installed: {1})."),
                    _latestVersionText ?? "?", CurrentAppVersionText);
                color = Theme.Success;
                break;
            case UpdateCheckState.NewerLocal:
                text = string.Format(L("Установлена версия {0}; на GitHub опубликована {1}.", "Installed version is {0}; GitHub has {1} published."),
                    CurrentAppVersionText, _latestVersionText ?? "?");
                break;
            case UpdateCheckState.NoReleases:
                text = L("На GitHub пока нет опубликованных релизов.", "No published releases were found on GitHub.");
                color = Theme.Warn;
                break;
            case UpdateCheckState.RateLimited:
                text = L("GitHub временно ограничил запросы. Попробуйте позже.", "GitHub temporarily rate-limited requests. Try again later.");
                color = Theme.Warn;
                break;
            case UpdateCheckState.CheckError:
                text = L("Не удалось проверить обновления: ", "Could not check for updates: ") + (_updateErrorMessage ?? "");
                color = Theme.Danger;
                break;
            case UpdateCheckState.Downloading:
                text = string.Format(L("Скачивание обновления {0}…", "Downloading update {0}…"), _latestVersionText ?? "");
                break;
            case UpdateCheckState.Verifying:
                text = L("Проверка контрольной суммы скачанного файла…", "Verifying the downloaded file checksum…");
                break;
            case UpdateCheckState.ReadyToRestart:
                text = L("Обновление готово. Перезапуск приложения…", "The update is ready. Restarting the app…");
                color = Theme.Success;
                break;
            case UpdateCheckState.DownloadError:
                text = L("Не удалось скачать или установить обновление: ", "Could not download or install the update: ") + (_updateErrorMessage ?? "");
                color = Theme.Danger;
                break;
            default:
                text = L("Проверка ещё не выполнялась.", "Not checked yet.");
                break;
        }
        _updateStatus.Text = text;
        _updateStatus.Foreground = color;
    }

    private async Task CheckForUpdatesAsync(bool showPrompt = false)
    {
        if (_updateBusy) return;
        _updateBusy = true;
        _updateState = UpdateCheckState.Checking;
        _updateErrorMessage = null;
        _latestVersionText = null;
        _latestReleaseUrl = null;
        _latestDownloadUrl = null;
        _latestDigest = null;
        _latestSize = 0;
        ApplyUpdateView();
        try
        {
            using var response = await UpdateHttpClient.GetAsync(LatestReleaseApiUrl);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                _updateState = UpdateCheckState.NoReleases;
                return;
            }
            if (response.StatusCode == HttpStatusCode.Forbidden || response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                _updateState = UpdateCheckState.RateLimited;
                return;
            }
            if (!response.IsSuccessStatusCode)
            {
                _updateErrorMessage = string.Format(L("GitHub вернул HTTP {0}.", "GitHub returned HTTP {0}."), (int)response.StatusCode);
                _updateState = UpdateCheckState.CheckError;
                return;
            }
            string json = await response.Content.ReadAsStringAsync();
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            string tag = root.TryGetProperty("tag_name", out var tagElement) ? (tagElement.GetString() ?? "") : "";
            string releaseUrl = root.TryGetProperty("html_url", out var urlElement) ? (urlElement.GetString() ?? "") : "";
            Version? latest = ParseReleaseVersion(tag);
            if (latest == null)
            {
                _updateErrorMessage = string.Format(L("не удалось разобрать версию релиза «{0}».", "could not parse the release version “{0}”."), tag);
                _updateState = UpdateCheckState.CheckError;
                return;
            }
            _latestVersionText = $"{latest.Major}.{latest.Minor}.{latest.Build}";
            _latestReleaseUrl = IsAllowedReleaseUrl(releaseUrl) ? releaseUrl : ReleasesPageUrl;
            if (root.TryGetProperty("assets", out var assetsElement) && assetsElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assetsElement.EnumerateArray())
                {
                    string name = asset.TryGetProperty("name", out var assetName) ? (assetName.GetString() ?? "") : "";
                    if (!name.Equals("CrosshairOverlay.exe", StringComparison.OrdinalIgnoreCase)) continue;
                    string url = asset.TryGetProperty("browser_download_url", out var assetUrl) ? (assetUrl.GetString() ?? "") : "";
                    if (!IsAllowedReleaseUrl(url)) continue;
                    _latestDownloadUrl = url;
                    if (asset.TryGetProperty("size", out var sizeElement) && sizeElement.TryGetInt64(out long size)) _latestSize = size;
                    string digest = asset.TryGetProperty("digest", out var digestElement) ? (digestElement.GetString() ?? "").Trim() : "";
                    if (digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) && digest.Length == 7 + 64 && digest[7..].All(Uri.IsHexDigit))
                        _latestDigest = digest;
                    break;
                }
            }
            if (latest > CurrentAppVersion) _updateState = UpdateCheckState.Available;
            else if (latest == CurrentAppVersion) _updateState = UpdateCheckState.UpToDate;
            else _updateState = UpdateCheckState.NewerLocal;
        }
        catch (TaskCanceledException)
        {
            _updateErrorMessage = L("GitHub не ответил вовремя.", "GitHub did not respond in time.");
            _updateState = UpdateCheckState.CheckError;
        }
        catch (Exception ex)
        {
            _updateErrorMessage = ex.Message;
            _updateState = UpdateCheckState.CheckError;
        }
        finally
        {
            _updateBusy = false;
            ApplyUpdateView();
        }
        if (showPrompt && _updateState == UpdateCheckState.Available && !string.IsNullOrEmpty(_latestVersionText) &&
            !string.Equals(_settings.SkippedUpdateVersion, _latestVersionText, StringComparison.OrdinalIgnoreCase))
        {
            var choice = UpdatePromptWindow.Show(this,
                L("Доступно обновление", "Update available"),
                string.Format(L("Обновление: {0} → {1}", "Update: {0} → {1}"), CurrentAppVersionText, _latestVersionText),
                L("Вышла новая версия. Установить автоматически или скачать вручную?",
                  "A new version is out. Install it automatically or download it manually?"),
                L("Автообновление", "Auto-update"),
                L("Обновить вручную", "Update manually"),
                L("Пропустить", "Skip"));
            if (choice == UpdatePromptChoice.AutoUpdate)
            {
                SwitchPage("app");
                _ = BeginAutoUpdateAsync();
            }
            else if (choice == UpdatePromptChoice.Manual)
            {
                OpenUpdateRelease();
            }
            else
            {
                _settings.SkippedUpdateVersion = _latestVersionText ?? "";
                QueueSave();
            }
        }
    }

    private static string GetUpdateTargetExecutable()
    {
        string candidate = Path.Combine(AppContext.BaseDirectory, "CrosshairOverlay.exe");
        string process = Environment.ProcessPath ?? "";
        if (string.Equals(Path.GetFileName(process), "CrosshairOverlay.exe", StringComparison.OrdinalIgnoreCase)) return process;
        return File.Exists(candidate) ? candidate : process;
    }

    private async Task BeginAutoUpdateAsync()
    {
        if (_updateBusy) return;
        if (_updateState != UpdateCheckState.Available && _updateState != UpdateCheckState.DownloadError) return;
        if (string.IsNullOrEmpty(_latestDownloadUrl) || !IsAllowedReleaseUrl(_latestDownloadUrl) || string.IsNullOrEmpty(_latestDigest))
        {
            _updateState = UpdateCheckState.DownloadError;
            _updateErrorMessage = L("для этого релиза недоступен автоматический файл обновления. Скачайте его вручную со страницы релиза.",
                "an automatic update file is not available for this release. Download it manually from the release page.");
            ApplyUpdateView();
            return;
        }
        string targetExe = GetUpdateTargetExecutable();
        string targetDir = Path.GetDirectoryName(targetExe) ?? "";
        if (string.IsNullOrEmpty(targetDir) || !File.Exists(targetExe))
        {
            _updateState = UpdateCheckState.DownloadError;
            _updateErrorMessage = L("не найден текущий исполняемый файл приложения.", "the current application executable was not found.");
            ApplyUpdateView();
            return;
        }
        try
        {
            string probe = Path.Combine(targetDir, ".crosshairoverlay-update-" + Guid.NewGuid().ToString("N") + ".tmp");
            using (File.Create(probe)) { }
            File.Delete(probe);
        }
        catch (Exception ex)
        {
            _updateState = UpdateCheckState.DownloadError;
            _updateErrorMessage = L("нет прав на запись в папку с приложением. Скачайте обновление вручную со страницы релиза. ",
                "no write access to the application folder. Download the update manually from the release page. ") + ex.Message;
            ApplyUpdateView();
            return;
        }

        _updateBusy = true;
        _updateState = UpdateCheckState.Downloading;
        _updateErrorMessage = null;
        ApplyUpdateView();
        string tempDir = Path.Combine(Path.GetTempPath(), "CrosshairOverlay");
        string tempDownload = Path.Combine(tempDir, "CrosshairOverlay-update-" + Guid.NewGuid().ToString("N") + ".download");
        string tempExe = Path.Combine(tempDir, "CrosshairOverlay-update-" + Guid.NewGuid().ToString("N") + ".exe");
        bool exitingForUpdate = false;
        try
        {
            Directory.CreateDirectory(tempDir);
            using (var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2)))
            using (var response = await UpdateHttpClient.GetAsync(_latestDownloadUrl, HttpCompletionOption.ResponseHeadersRead, timeout.Token))
            {
                if (!response.IsSuccessStatusCode)
                    throw new InvalidOperationException(string.Format(L("GitHub вернул HTTP {0}.", "GitHub returned HTTP {0}."), (int)response.StatusCode));
                long? contentLength = response.Content.Headers.ContentLength;
                if (contentLength.HasValue && _latestSize > 0 && contentLength.Value != _latestSize)
                    throw new InvalidOperationException(L("размер файла не совпадает с данными релиза.", "the file size does not match the release data."));
                using var input = await response.Content.ReadAsStreamAsync(timeout.Token);
                using var output = new FileStream(tempDownload, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
                await input.CopyToAsync(output, timeout.Token);
            }
            _updateState = UpdateCheckState.Verifying;
            ApplyUpdateView();
            var fileInfo = new FileInfo(tempDownload);
            if (_latestSize > 0 && fileInfo.Length != _latestSize)
                throw new InvalidOperationException(L("размер скачанного файла не совпадает с данными релиза.", "the downloaded file size does not match the release data."));
            if (fileInfo.Length < 10 * 1024 * 1024)
                throw new InvalidOperationException(L("скачанный файл слишком мал и не похож на приложение.", "the downloaded file is too small to be the application."));
            string expectedHash = _latestDigest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) ? _latestDigest[7..] : _latestDigest;
            string actualHash;
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(tempDownload))
                actualHash = Convert.ToHexString(await sha.ComputeHashAsync(stream));
            if (!string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(L("контрольная сумма скачанного файла не совпадает с релизом. Обновление отменено.",
                    "the downloaded file checksum does not match the release. Update cancelled."));
            using (var stream = File.OpenRead(tempDownload))
            {
                int b1 = stream.ReadByte(), b2 = stream.ReadByte();
                if (b1 != 'M' || b2 != 'Z') throw new InvalidOperationException(L("скачанный файл не является EXE.", "the downloaded file is not an EXE."));
            }
            File.Move(tempDownload, tempExe, true);

            string scriptPath = Path.Combine(tempDir, "apply-update.ps1");
            string helperScript = string.Join("\r\n", new[]
            {
                "param([int]$ProcessId,[string]$Source,[string]$Target)",
                "$ErrorActionPreference = 'SilentlyContinue'",
                "for ($i = 0; $i -lt 120; $i++) { if (-not (Get-Process -Id $ProcessId -ErrorAction SilentlyContinue)) { break }; Start-Sleep -Milliseconds 250 }",
                "Start-Sleep -Milliseconds 500",
                "for ($i = 0; $i -lt 80; $i++) {",
                "    try {",
                "        Copy-Item -LiteralPath $Source -Destination $Target -Force -ErrorAction Stop",
                "        Start-Sleep -Milliseconds 200",
                "        Start-Process -FilePath $Target -WorkingDirectory (Split-Path -LiteralPath $Target)",
                "        Remove-Item -LiteralPath $Source -Force -ErrorAction SilentlyContinue",
                "        exit 0",
                "    } catch { Start-Sleep -Milliseconds 250 }",
                "}",
                "exit 1"
            });
            File.WriteAllText(scriptPath, helperScript, new UTF8Encoding(false));
            if (!TrySaveState(out string? saveError))
                throw new InvalidOperationException(L("не удалось сохранить настройки перед обновлением: ", "could not save settings before updating: ") + saveError);

            string powershell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
            if (!File.Exists(powershell)) powershell = "powershell.exe";
            var startInfo = new ProcessStartInfo
            {
                FileName = powershell,
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            startInfo.ArgumentList.Add("-NoProfile");
            startInfo.ArgumentList.Add("-ExecutionPolicy");
            startInfo.ArgumentList.Add("Bypass");
            startInfo.ArgumentList.Add("-File");
            startInfo.ArgumentList.Add(scriptPath);
            startInfo.ArgumentList.Add("-ProcessId");
            startInfo.ArgumentList.Add(Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
            startInfo.ArgumentList.Add("-Source");
            startInfo.ArgumentList.Add(tempExe);
            startInfo.ArgumentList.Add("-Target");
            startInfo.ArgumentList.Add(targetExe);
            Process? helper = Process.Start(startInfo);
            if (helper == null) throw new InvalidOperationException(L("не удалось запустить помощник обновления.", "could not start the update helper."));
            _updateState = UpdateCheckState.ReadyToRestart;
            _updateErrorMessage = null;
            ApplyUpdateView();
            exitingForUpdate = true;
            BeginExit();
        }
        catch (Exception ex)
        {
            _updateState = UpdateCheckState.DownloadError;
            _updateErrorMessage = ex.Message;
            try { if (File.Exists(tempDownload)) File.Delete(tempDownload); } catch { }
            try { if (File.Exists(tempExe)) File.Delete(tempExe); } catch { }
        }
        finally
        {
            if (!exitingForUpdate)
            {
                _updateBusy = false;
                ApplyUpdateView();
            }
        }
    }

    private void OpenUpdateRelease()
    {
        string url = _latestReleaseUrl ?? ReleasesPageUrl;
        if (!IsAllowedReleaseUrl(url))
        {
            _updateState = UpdateCheckState.DownloadError;
            _updateErrorMessage = L("ссылка на релиз недоступна.", "the release link is unavailable.");
            ApplyUpdateView();
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            _updateState = UpdateCheckState.DownloadError;
            _updateErrorMessage = L("не удалось открыть ссылку: ", "could not open the link: ") + ex.Message;
            ApplyUpdateView();
        }
    }

    private Border BuildHotkeysCard()
    {
        var stack = new StackPanel();
        stack.Children.Add(CardTitle(L("Глобальные горячие клавиши", "Global hotkeys")));
        var sub = Ui.Text(L(
            "Работают при любом фокусе. По умолчанию сочетания не назначены: нажмите «Записать» и введите комбинацию; Esc — отмена.",
            "They work regardless of focus. No combinations are assigned by default: click Record and press a combination; Esc cancels."), 12.5, Theme.Muted, null, true);
        sub.Margin = new Thickness(0, 4, 0, 0);
        sub.LineHeight = 18;
        stack.Children.Add(sub);
        var note = Ui.Text(L(
            "Для букв, цифр и обычных клавиш нужен Ctrl, Alt, Shift или Win. F10, F12, PrintScreen и сочетания с Win могут конфликтовать с Windows — приложение предупредит об этом.",
            "Letters, digits, and regular keys need Ctrl, Alt, Shift, or Win. F10, F12, PrintScreen, and Win combinations may conflict with Windows — the app will warn you."), 11.5, Theme.Dim, null, true);
        note.Margin = new Thickness(0, 6, 0, 12);
        note.LineHeight = 17;
        stack.Children.Add(note);
        for (int i = 0; i < AllHotkeys.Length; i++)
        {
            var row = BuildHotkeyRow(AllHotkeys[i]);
            row.Margin = new Thickness(0, 0, 0, i == AllHotkeys.Length - 1 ? 0 : 10);
            stack.Children.Add(row);
        }
        return Ui.Card(stack);
    }

    private Border BuildHotkeyRow(HotkeyAction action)
    {
        var title = Ui.Text(ActionName(action), 13.5, Theme.Text, FontWeights.SemiBold);
        var desc = Ui.Text(ActionDescription(action), 12, Theme.Muted, null, true);
        desc.Margin = new Thickness(0, 3, 0, 9);
        desc.LineHeight = 18;
        var combo = new TextBox
        {
            Style = Theme.Style("InputTextBox"), IsReadOnly = true, Focusable = false, IsTabStop = false,
            Width = 210, Height = 34, MinHeight = 34, FontWeight = FontWeights.SemiBold
        };
        var record = Ui.Button(L("Записать", "Record"), "SecondaryButton");
        record.Padding = new Thickness(12, 6, 12, 6);
        record.MinHeight = 34;
        var reset = Ui.Button(L("Сбросить", "Reset"), "GhostButton");
        reset.Padding = new Thickness(10, 6, 10, 6);
        reset.MinHeight = 34;
        record.Click += (_, _) => BeginHotkeyCapture(action);
        reset.Click += (_, _) => ResetHotkey(action);
        var line = Ui.Wrap(8, combo, record, reset);
        line.Margin = new Thickness(0, 0, 0, -8);
        var hint = Ui.Text("", 12, Theme.Danger, null, true);
        hint.LineHeight = 18;
        hint.Margin = new Thickness(0, 8, 0, 0);
        hint.Visibility = Visibility.Collapsed;
        _hotkeyRows[action] = new HotkeyRowUi { ComboText = combo, ResetButton = reset, HintText = hint };
        RefreshHotkeyRow(action);
        var content = Ui.VStack(0, title, desc, line, hint);
        return new Border
        {
            Background = Theme.Card2,
            BorderBrush = Theme.LineSoft,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 12, 14, 12),
            Child = content
        };
    }

    private string ActionName(HotkeyAction action)
    {
        return action switch
        {
            HotkeyAction.ToggleOverlay => L("Показать / скрыть прицел", "Show / hide crosshair"),
            HotkeyAction.ToggleSettings => L("Открыть / закрыть настройки", "Open / close settings"),
            HotkeyAction.Exit => L("Полностью закрыть приложение", "Exit the application"),
            _ => action.ToString()
        };
    }

    private string ActionDescription(HotkeyAction action)
    {
        return action switch
        {
            HotkeyAction.ToggleOverlay => L("Скрывает или показывает оверлей, не закрывая приложение.",
                "Hides or shows the overlay without closing the app."),
            HotkeyAction.ToggleSettings => L("Показывает окно настроек поверх других окон или скрывает его.",
                "Shows the settings window above other windows or hides it."),
            HotkeyAction.Exit => L("Первое нажатие — подтверждение, второе в течение 1,5 с — выход с сохранением.",
                "First press asks for confirmation; a second press within 1.5 s exits and saves."),
            _ => ""
        };
    }

    private HotkeyDef GetHotkey(HotkeyAction action)
    {
        return action switch
        {
            HotkeyAction.ToggleOverlay => _settings.ToggleOverlayHotkey,
            HotkeyAction.ToggleSettings => _settings.ToggleSettingsHotkey,
            HotkeyAction.Exit => _settings.ExitHotkey,
            _ => new HotkeyDef()
        };
    }

    private void SetHotkey(HotkeyAction action, HotkeyDef def)
    {
        def = def.Normalized();
        switch (action)
        {
            case HotkeyAction.ToggleOverlay: _settings.ToggleOverlayHotkey = def; break;
            case HotkeyAction.ToggleSettings: _settings.ToggleSettingsHotkey = def; break;
            case HotkeyAction.Exit: _settings.ExitHotkey = def; break;
        }
    }

    private bool IsHotkeyProblem(HotkeyAction action)
    {
        return _hotkeyRegFailed.GetValueOrDefault(action) || _hotkeyDupFailed.GetValueOrDefault(action);
    }

    private void RefreshHotkeyRow(HotkeyAction action)
    {
        if (!_hotkeyRows.TryGetValue(action, out var ui)) return;
        var def = GetHotkey(action);
        bool empty = def.IsEmpty;
        ui.ComboText.Text = empty ? L("Не назначено", "Not assigned") : HotkeyUtil.Format(def);
        ui.ComboText.Foreground = empty ? Theme.Dim : Theme.Text;
        ui.ResetButton.IsEnabled = !empty;
        string? message = null;
        bool warning = false;
        if (_hotkeyDupFailed.GetValueOrDefault(action))
        {
            message = L("Комбинация совпадает с другим действием. Назначьте другую.",
                "This combination is already used by another action. Assign another one.");
        }
        else if (_hotkeyRegFailed.GetValueOrDefault(action))
        {
            message = L("Не удалось зарегистрировать комбинацию: она занята другим приложением или недопустима. Назначьте другую.",
                "Could not register this combination: it is taken by another app or invalid. Assign another one.");
        }
        else if (!empty && HotkeyUtil.IsRisky(def))
        {
            message = L("Может конфликтовать с системными сочетаниями Windows. Проверьте работу клавиши.",
                "May conflict with Windows system shortcuts. Test the key before relying on it.");
            warning = true;
        }
        ui.HintText.Text = message ?? "";
        ui.HintText.Foreground = warning ? Theme.Warn : Theme.Danger;
        ui.HintText.Visibility = string.IsNullOrEmpty(message) ? Visibility.Collapsed : Visibility.Visible;
    }

    private void ApplyAllHotkeys()
    {
        if (_hotkeys == null) return;
        _hotkeys.UnregisterAll();
        var configured = new List<HotkeyDef>();
        foreach (var action in AllHotkeys)
        {
            _hotkeyRegFailed[action] = false;
            _hotkeyDupFailed[action] = false;
        }
        foreach (var action in AllHotkeys)
        {
            var def = GetHotkey(action);
            if (def.IsEmpty)
            {
                RefreshHotkeyRow(action);
                continue;
            }
            if (configured.Any(d => d.SameAs(def)))
            {
                _hotkeyDupFailed[action] = true;
                RefreshHotkeyRow(action);
                continue;
            }
            configured.Add(def);
            if (!_hotkeys.TryRegister(action, def)) _hotkeyRegFailed[action] = true;
            RefreshHotkeyRow(action);
        }
    }

    private void BeginHotkeyCapture(HotkeyAction action)
    {
        if (_hotkeys == null) return;
        _exitTimer.Stop();
        _exitArmedAt = DateTime.MinValue;
        CloseToast();
        _hotkeys.UnregisterAll();
        HotkeyDef? candidate = null;
        try { candidate = HotkeyCaptureWindow.Show(this, ActionName(action), L); } catch { }
        HotkeyAction? conflict = null;
        HotkeyDef? failed = null;
        if (candidate != null)
        {
            foreach (var other in AllHotkeys)
            {
                if (other != action && GetHotkey(other).SameAs(candidate))
                {
                    conflict = other;
                    break;
                }
            }
            if (conflict == null)
            {
                var old = HotkeyUtil.Copy(GetHotkey(action));
                SetHotkey(action, candidate);
                ApplyAllHotkeys();
                if (IsHotkeyProblem(action))
                {
                    SetHotkey(action, old);
                    ApplyAllHotkeys();
                    failed = candidate;
                }
                else
                {
                    QueueSave();
                }
            }
            else ApplyAllHotkeys();
        }
        else ApplyAllHotkeys();
        RefreshHotkeySummary();
        if (conflict != null)
        {
            Dialogs.Alert(this, L("Горячая клавиша", "Hotkey"),
                string.Format(L("Комбинация {0} уже назначена на действие «{1}». Выберите другую.",
                    "The combination {0} is already assigned to “{1}”. Choose another."),
                    HotkeyUtil.Format(candidate!), ActionName(conflict.Value)), L("ОК", "OK"));
        }
        else if (failed != null)
        {
            Dialogs.Alert(this, L("Горячая клавиша", "Hotkey"),
                string.Format(L("Не удалось зарегистрировать {0}: комбинация занята другим приложением или недопустима. Назначьте другую.",
                    "Could not register {0}: the combination is used by another app or invalid. Assign another."),
                    HotkeyUtil.Format(failed)), L("ОК", "OK"));
        }
    }

    private void ResetHotkey(HotkeyAction action)
    {
        SetHotkey(action, new HotkeyDef());
        ApplyAllHotkeys();
        RefreshHotkeySummary();
        QueueSave();
    }

    private void OnOverlaySwitchChanged()
    {
        if (_buildingUi || _overlaySwitch == null) return;
        bool on = _overlaySwitch.IsChecked == true;
        if (on == _settings.OverlayEnabled) return;
        _settings.OverlayEnabled = on;
        ApplyOverlayVisibility();
        QueueSave();
    }

    private void SetOverlayEnabled(bool enabled)
    {
        if (enabled == _settings.OverlayEnabled) return;
        _settings.OverlayEnabled = enabled;
        ApplyOverlayVisibility();
        if (_overlaySwitch != null)
        {
            _buildingUi = true;
            try { _overlaySwitch.IsChecked = enabled; }
            finally { _buildingUi = false; }
        }
        QueueSave();
    }

    private void ApplyOverlayVisibility()
    {
        if (_overlay == null) return;
        if (_settings.OverlayEnabled)
        {
            if (!_overlay.IsVisible) _overlay.Show();
            _overlay.Topmost = true;
            _overlay.Surface.Profile = _active;
            _overlay.Surface.InvalidateVisual();
            _overlay.ApplyBounds();
        }
        else if (_overlay.IsVisible)
        {
            _overlay.Hide();
        }
    }

    private void UpdateCrosshairViews()
    {
        _preview.Profile = _active;
        _preview.InvalidateVisual();
        if (_overlay != null)
        {
            _overlay.Surface.Profile = _active;
            _overlay.Surface.InvalidateVisual();
        }
    }

    private void RefreshLayout()
    {
        if (_overlay == null) return;
        var mon = ResolveMonitor();
        var (w, h) = EffectiveResolution(mon, out _);
        _overlay.SetLayout(mon, w / 2.0, h / 2.0);
        _overlay.Surface.Profile = _active;
        _overlay.Surface.InvalidateVisual();
        _preview.Profile = _active;
        _preview.InvalidateVisual();
    }

    private void OnDisplayChanged()
    {
        if (_exiting) return;
        _monitors = MonitorService.Enumerate();
        if (!string.IsNullOrEmpty(_settings.MonitorDevice) && !_monitors.Any(m => m.DeviceName == _settings.MonitorDevice))
            _settings.MonitorDevice = "";
        RefreshDisplayControls(true);
        RefreshLayout();
        QueueSave();
    }

    private void HandleHotkey(HotkeyAction action)
    {
        switch (action)
        {
            case HotkeyAction.ToggleOverlay:
                SetOverlayEnabled(!_settings.OverlayEnabled);
                break;
            case HotkeyAction.ToggleSettings:
                _monitorDrop?.ClosePopup();
                _resolutionDrop?.ClosePopup();
                if (WindowState == WindowState.Minimized) RestoreSettingsWindow();
                else if (IsVisible) WindowState = WindowState.Minimized;
                else RestoreSettingsWindow();
                break;
            case HotkeyAction.Exit:
                if (_exitArmedAt != DateTime.MinValue &&
                    (DateTime.UtcNow - _exitArmedAt).TotalSeconds <= 1.5)
                {
                    _exitArmedAt = DateTime.MinValue;
                    _exitTimer.Stop();
                    CloseToast();
                    RequestExit(false);
                }
                else
                {
                    _exitArmedAt = DateTime.UtcNow;
                    _exitTimer.Stop();
                    _exitTimer.Start();
                    CloseToast();
                    _toast = new ToastWindow(L(
                        "Нажмите горячую клавишу выхода ещё раз в течение 1,5 с, чтобы закрыть приложение.",
                        "Press the exit hotkey again within 1.5 s to close the app."));
                    _toast.ShowAtBottom();
                }
                break;
        }
    }

    internal void RestoreSettingsWindow()
    {
        if (_exiting) return;
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Topmost = true;
        Activate();
        Focus();
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (_hwnd == IntPtr.Zero || !IsVisible) return;
            NativeMethods.BringWindowToTop(_hwnd);
            NativeMethods.SetForegroundWindow(_hwnd);
        }), DispatcherPriority.Input);
    }

    private void CloseToast()
    {
        if (_toast == null) return;
        try { _toast.Close(); } catch { }
        _toast = null;
    }

    private void QueueSave()
    {
        if (_exiting) return;
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private void SaveQuietly()
    {
        string? error = _store.Save(_settings, _profiles);
        if (error != null)
            ShowBanner(L("Ошибка сохранения: ", "Save error: ") + error + " — " + _store.DataDir);
    }

    private bool TrySaveState(out string? error)
    {
        _saveTimer.Stop();
        error = _store.Save(_settings, _profiles);
        if (error != null)
            ShowBanner(L("Ошибка сохранения: ", "Save error: ") + error + " — " + _store.DataDir);
        return error == null;
    }

    private void ShowSaveErrorDialog(string error)
    {
        Dialogs.Alert(this, L("Ошибка сохранения", "Save error"),
            L("Не удалось сохранить настройки.\n\n", "Could not save settings.\n\n") + error + "\n\n" + _store.DataDir,
            L("ОК", "OK"));
    }

    private void RequestExit(bool askConfirm)
    {
        if (_exiting || _exitPromptOpen) return;
        _exitPromptOpen = true;
        try
        {
            _exitTimer.Stop();
            _exitArmedAt = DateTime.MinValue;
            CloseToast();
            if (askConfirm)
            {
                bool confirmed = Dialogs.Confirm(this, L("Выход", "Exit"),
                    L("Выйти из Crosshair Overlay? Текущий профиль и настройки будут сохранены.",
                      "Exit Crosshair Overlay? The current profile and settings will be saved."),
                    L("Выйти", "Exit"), L("Отмена", "Cancel"), true);
                if (!confirmed) return;
            }
            if (!TrySaveState(out string? error))
            {
                bool leave = Dialogs.Confirm(this, L("Ошибка сохранения", "Save error"),
                    L("Не удалось сохранить настройки. Выйти без сохранения?\n\n",
                      "Could not save settings. Exit without saving?\n\n") + error + "\n\n" + _store.DataDir,
                    L("Выйти без сохранения", "Exit without saving"), L("Отмена", "Cancel"), true);
                if (!leave) return;
            }
            BeginExit();
        }
        finally { _exitPromptOpen = false; }
    }

    private void BeginExit()
    {
        if (_exiting) return;
        _exiting = true;
        _saveTimer.Stop();
        _exitTimer.Stop();
        _statusTimer.Stop();
        CloseToast();
        _hotkeys?.UnregisterAll();
        if (_overlay != null)
        {
            _overlay.DisplayChanged -= OnDisplayChanged;
            try { _overlay.Close(); } catch { }
        }
        if (_source != null)
        {
            _source.RemoveHook(MainWndProc);
            _source = null;
        }
        try { Close(); } catch { }
        Application.Current.Shutdown();
    }

    protected override void OnClosed(EventArgs e)
    {
        _hotkeys?.UnregisterAll();
        base.OnClosed(e);
    }
}
