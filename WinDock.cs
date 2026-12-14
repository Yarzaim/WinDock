using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Forms;
using Microsoft.Win32;

namespace WinDock
{
    static class Program
    {
        // Bump this before each release; auto-update compares it with the
        // GitHub release tag (for example "v1.0.1").
        public const string AppVersion = "1.1.0";

        [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            try { SetProcessDpiAwarenessContext(new IntPtr(-4)); }
            catch { try { SetProcessDPIAware(); } catch { } }
            try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; } catch { }   // TLS 1.2 for GitHub/Open-Meteo

            bool preview = false;
            string demo = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--preview") preview = true;
                if (args[i] == "--demo" && i + 1 < args.Length) demo = args[i + 1];
            }

            string mutexName = preview ? "WinDock.Preview" : "WinDock";
            bool created;
            using (var mutex = new Mutex(true, mutexName, out created))
            {
                if (!created) return;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                var cfg = Config.Load(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.ini"));
                // Supervisor loop: if the form ever closes unexpectedly, bring the bar back.
                // Only an explicit "Exit Bar" choice (UserExit) stops it for good.
                int restarts = 0;
                while (true)
                {
                    var form = new BarForm(cfg, preview, demo);
                    try { Application.Run(form); }
                    catch (Exception ex) { MediaWatcher.Log("run: " + ex.Message); }
                    if (form.UserExit) break;
                    restarts++;
                    if (restarts > 20) break;
                    MediaWatcher.Log("bar closed unexpectedly, restarting (" + restarts + ")");
                    Thread.Sleep(1000);
                }
            }
        }
    }

    class Config
    {
        public int Height = 24;
        public string Theme = "auto";              // auto | dark | light
        public Color DarkBack = Color.FromArgb(32, 32, 36);
        public Color LightBack = Color.FromArgb(242, 242, 244);
        public bool ShowWhenPaused = true;
        public int PollMs = 1000;
        public string Format = "{artist} \u2014 {title}";
        public string FontName = "Segoe UI";
        public string LogoPath = "logo.png";
        public bool ShowNetwork = true;
        public bool ShowBluetoothWhenConnected = true;
        public bool ShowAlbumArt = true;
        public bool ShowWeather = true;
        public string WeatherLocation = "";
        public string WeatherUnit = "c";
        public bool ShowClipboard = true;
        public bool FrostedGlass = true;
        public bool ShowAppIcon = true;
        public bool ShowCpuRam = true;
        public bool ShowScreenshot = false;
        public bool ShowEyes = true;
        public bool ShowPrivacy = true;
        public bool ShowLocks = true;
        public string IconFontPath = "materialicons.ttf";   // Google Material Icons font (optional; hand-drawn glyphs are the fallback)
        public bool AutoUpdate = true;
        public string UpdateRepo = "";              // OWNER/REPO on GitHub (blank = updates disabled)
        public int UpdateCheckHours = 6;

        static Color ParseColor(string v, Color fallback)
        {
            try { return ColorTranslator.FromHtml(v); } catch { return fallback; }
        }

        static bool ParseBool(string v, bool fallback)
        {
            bool b;
            if (bool.TryParse(v, out b)) return b;
            if (v == "1") return true;
            if (v == "0") return false;
            return fallback;
        }

        public static Config Load(string path)
        {
            var c = new Config();
            if (!File.Exists(path)) return c;
            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#' || line[0] == ';' || line[0] == '[') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                var k = line.Substring(0, eq).Trim().ToLowerInvariant();
                var v = line.Substring(eq + 1).Trim();
                bool b;
                switch (k)
                {
                    case "height": int.TryParse(v, out c.Height); break;
                    case "theme": c.Theme = v.ToLowerInvariant(); break;
                    case "darkback": c.DarkBack = ParseColor(v, c.DarkBack); break;
                    case "lightback": c.LightBack = ParseColor(v, c.LightBack); break;
                    case "showwhenpaused":
                        if (bool.TryParse(v, out b)) c.ShowWhenPaused = b;
                        else if (v == "1") c.ShowWhenPaused = true;
                        else if (v == "0") c.ShowWhenPaused = false;
                        break;
                    case "pollms": int.TryParse(v, out c.PollMs); break;
                    case "format": c.Format = v; break;
                    case "fontname": c.FontName = v; break;
                    case "font": c.FontName = v; break;
                    case "logopath": c.LogoPath = v; break;
                    case "shownetwork":
                        if (bool.TryParse(v, out b)) c.ShowNetwork = b;
                        else if (v == "1") c.ShowNetwork = true;
                        else if (v == "0") c.ShowNetwork = false;
                        break;
                    case "showbluetoothwhenconnected":
                        if (bool.TryParse(v, out b)) c.ShowBluetoothWhenConnected = b;
                        else if (v == "1") c.ShowBluetoothWhenConnected = true;
                        else if (v == "0") c.ShowBluetoothWhenConnected = false;
                        break;
                    case "iconfontpath": c.IconFontPath = v; break;
                    case "showalbumart": c.ShowAlbumArt = ParseBool(v, c.ShowAlbumArt); break;
                    case "showweather": c.ShowWeather = ParseBool(v, c.ShowWeather); break;
                    case "weatherlocation": c.WeatherLocation = v; break;
                    case "weatherunit": c.WeatherUnit = v.ToLowerInvariant(); break;
                    case "showclipboard": c.ShowClipboard = ParseBool(v, c.ShowClipboard); break;
                    case "frostedglass": c.FrostedGlass = ParseBool(v, c.FrostedGlass); break;
                    case "showappicon": c.ShowAppIcon = ParseBool(v, c.ShowAppIcon); break;
                    case "showcpuram": c.ShowCpuRam = ParseBool(v, c.ShowCpuRam); break;
                    case "showscreenshot": c.ShowScreenshot = ParseBool(v, c.ShowScreenshot); break;
                    case "showeyes": c.ShowEyes = ParseBool(v, c.ShowEyes); break;
                    case "showprivacy": c.ShowPrivacy = ParseBool(v, c.ShowPrivacy); break;
                    case "showlocks": c.ShowLocks = ParseBool(v, c.ShowLocks); break;
                    case "autoupdate": c.AutoUpdate = ParseBool(v, c.AutoUpdate); break;
                    case "updaterepo": c.UpdateRepo = v; break;
                    case "updatecheckhours": int.TryParse(v, out c.UpdateCheckHours); break;
                }
            }
            if (c.Height < 18) c.Height = 18;
            if (c.Height > 48) c.Height = 48;
            if (c.PollMs < 250) c.PollMs = 250;
            if (string.IsNullOrEmpty(c.Format)) c.Format = "{artist} \u2014 {title}";
            if (string.IsNullOrEmpty(c.LogoPath)) c.LogoPath = "logo.png";
            if (string.IsNullOrEmpty(c.IconFontPath)) c.IconFontPath = "materialicons.ttf";
            return c;
        }
    }

    class Track
    {
        public string Artist, Title, App;
        public int Status;
        public bool HasActive;
        public object Session;
        public byte[] Art;
        public bool Playing { get { return Status == 4; } }
        public string Key { get { return (App ?? "") + "|" + (Title ?? "") + "|" + (Artist ?? ""); } }
    }

    class MediaWatcher
    {
        readonly Type mgrType, propsType, streamRefType, streamType;
        object manager;

        // album art is cached per track, so switching sessions never refetches
        readonly Dictionary<string, byte[]> artCache = new Dictionary<string, byte[]>();
        public bool FetchArt = true;

        public MediaWatcher()
        {
            mgrType = Type.GetType("Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager, Windows.Media.Control, ContentType=WindowsRuntime");
            propsType = Type.GetType("Windows.Media.Control.GlobalSystemMediaTransportControlsSessionMediaProperties, Windows.Media.Control, ContentType=WindowsRuntime");
            streamRefType = Type.GetType("Windows.Storage.Streams.IRandomAccessStreamReference, Windows.Storage, ContentType=WindowsRuntime");
            streamType = Type.GetType("Windows.Storage.Streams.IRandomAccessStreamWithContentType, Windows.Storage, ContentType=WindowsRuntime");
        }

        static object AwaitOp(object op, Type resultType)
        {
            if (op == null) return null;
            var asTask = typeof(System.WindowsRuntimeSystemExtensions)
                .GetMethods()
                .First(m => m.Name == "AsTask" && m.GetParameters().Length == 1 &&
                            m.GetParameters()[0].ParameterType.Name == "IAsyncOperation`1");
            var task = (Task)asTask.MakeGenericMethod(resultType).Invoke(null, new object[] { op });
            if (!task.Wait(3000)) throw new TimeoutException("WinRT call timed out");
            var prop = task.GetType().GetProperty("Result");
            return prop != null ? prop.GetValue(task) : null;
        }

        // used for WinRT calls whose result type is awkward to name (radios)
        public static object AwaitAny(object op)
        {
            if (op == null) return null;

            Type arg = null;
            foreach (var i in op.GetType().GetInterfaces())
            {
                if (i.IsGenericType && i.GetGenericTypeDefinition().FullName == "Windows.Foundation.IAsyncOperation`1")
                {
                    arg = i.GetGenericArguments()[0];
                    break;
                }
            }
            if (arg == null) return null;

            var asTask = typeof(System.WindowsRuntimeSystemExtensions)
                .GetMethods()
                .First(m => m.Name == "AsTask" && m.GetParameters().Length == 1 &&
                            m.GetParameters()[0].ParameterType.Name == "IAsyncOperation`1");
            var task = (Task)asTask.MakeGenericMethod(arg).Invoke(null, new object[] { op });
            if (!task.Wait(3000)) throw new TimeoutException("WinRT call timed out");
            var prop = task.GetType().GetProperty("Result");
            return prop != null ? prop.GetValue(task) : null;
        }

        object Manager()
        {
            if (manager != null) return manager;
            if (mgrType == null) return null;
            var req = mgrType.GetMethod("RequestAsync", Type.EmptyTypes);
            if (req == null) return null;
            manager = AwaitOp(req.Invoke(null, null), mgrType);
            return manager;
        }

        public Track Current()
        {
            try
            {
                var mgr = Manager();
                if (mgr == null) return null;

                var raw = mgrType.GetMethod("GetSessions").Invoke(mgr, null) as IEnumerable;
                if (raw == null) return null;

                var sessions = raw.Cast<object>().ToList();
                if (sessions.Count == 0) return null;

                Track best = null;
                bool hasActive = false;
                foreach (var s in sessions)
                {
                    var st = s.GetType();

                    int status = -1;
                    var pi = st.GetMethod("GetPlaybackInfo");
                    if (pi != null)
                    {
                        var pb = pi.Invoke(s, null);
                        if (pb != null)
                        {
                            var sp = pb.GetType().GetProperty("PlaybackStatus");
                            if (sp != null) status = Convert.ToInt32(sp.GetValue(pb));
                        }
                    }

                    if (status == 4 || status == 5) hasActive = true;

                    var tm = st.GetMethod("TryGetMediaPropertiesAsync");
                    if (tm == null) continue;

                    var props = AwaitOp(tm.Invoke(s, null), propsType);

                    string title = "", artist = "";
                    if (props != null)
                    {
                        var pt = props.GetType();
                        var tp = pt.GetProperty("Title");
                        var ap = pt.GetProperty("Artist");
                        title = (tp != null ? (tp.GetValue(props) as string) : null) ?? "";
                        artist = (ap != null ? (ap.GetValue(props) as string) : null) ?? "";
                    }

                    var model = new Track
                    {
                        Title = title.Trim(),
                        Artist = artist.Trim(),
                        Status = status,
                        HasActive = (status == 4 || status == 5),
                        Session = s,
                        App = Convert.ToString(st.GetProperty("SourceAppUserModelId").GetValue(s))
                    };

                    if (FetchArt && props != null)
                    {
                        try { model.Art = ArtFor(model.Key, props); } catch { }
                    }

                    if (status == 4) { model.HasActive = true; return model; }  // a playing session wins
                    if (best == null || best.Title.Length == 0) best = model;
                }
                if (best != null) best.HasActive = hasActive;
                return best;
            }
            catch
            {
                manager = null;
                return null;
            }
        }

        byte[] ArtFor(string key, object props)
        {
            byte[] bytes;
            if (artCache.TryGetValue(key, out bytes)) return bytes;

            bytes = FetchThumbnail(props) ?? new byte[0];
            if (artCache.Count > 6) artCache.Clear();
            artCache[key] = bytes;
            return bytes;
        }

        static Stream ToStream(object randomAccessStream)
        {
            var m = typeof(System.IO.WindowsRuntimeStreamExtensions)
                .GetMethods()
                .FirstOrDefault(x => x.Name == "AsStreamForRead" && x.GetParameters().Length == 1);
            if (m == null || randomAccessStream == null) return null;
            return (Stream)m.Invoke(null, new object[] { randomAccessStream });
        }

        byte[] FetchThumbnail(object props)
        {
            try
            {
                if (props == null || streamRefType == null) return null;

                var tp = props.GetType().GetProperty("Thumbnail");
                if (tp == null) return null;

                var thumbRef = tp.GetValue(props);
                if (thumbRef == null) return null;

                var open = thumbRef.GetType().GetMethod("OpenReadAsync");
                if (open == null) return null;

                var ras = AwaitOp(open.Invoke(thumbRef, null), streamType);
                if (ras == null) return null;

                using (var s = ToStream(ras))
                {
                    if (s == null) return null;
                    using (var ms = new MemoryStream())
                    {
                        s.CopyTo(ms);
                        ms.Position = 0;

                        using (var img = Image.FromStream(ms))
                        {
                            const int side = 96;
                            using (var bmp = new Bitmap(side, side, PixelFormat.Format32bppArgb))
                            using (var g = Graphics.FromImage(bmp))
                            {
                                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                                g.Clear(Color.Transparent);

                                // cover the square, preserving aspect ratio
                                float scale = Math.Max(side / (float)img.Width, side / (float)img.Height);
                                int dw = (int)Math.Ceiling(img.Width * scale);
                                int dh = (int)Math.Ceiling(img.Height * scale);
                                g.DrawImage(img, (side - dw) / 2, (side - dh) / 2, dw, dh);

                                using (var outMs = new MemoryStream())
                                {
                                    bmp.Save(outMs, ImageFormat.Png);
                                    return outMs.ToArray();
                                }
                            }
                        }
                    }
                }
            }
            catch { return null; }
        }

        public bool Toggle(Track t)
        {
            return Invoke(t, "TryTogglePlayPauseAsync", "toggle");
        }

        public bool Skip(Track t, bool next)
        {
            return Invoke(t, next ? "TrySkipNextAsync" : "TrySkipPreviousAsync", next ? "next" : "prev");
        }

        bool Invoke(Track t, string method, string what)
        {
            try
            {
                if (t == null || t.Session == null) return false;
                var m = t.Session.GetType().GetMethod(method);
                if (m == null) return false;
                var op = m.Invoke(t.Session, null);
                if (op == null) return false;
                AwaitOp(op, typeof(bool));
                return true;
            }
            catch (Exception ex)
            {
                Log(what + " failed: " + ex.Message);
                return false;
            }
        }

        public static void Log(string msg)
        {
            try
            {
                var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "WinDock.log");
                File.AppendAllText(path, DateTime.Now.ToString("HH:mm:ss") + "  " + msg + Environment.NewLine);
            }
            catch { }
        }
    }

    class BluetoothWatcher
    {
        readonly Type btType, diType, statusType, resultArgType;
        readonly MethodInfo selMethod, findMethod;

        public BluetoothWatcher()
        {
            btType = Type.GetType("Windows.Devices.Bluetooth.BluetoothDevice, Windows.Devices.Bluetooth, ContentType=WindowsRuntime");
            diType = Type.GetType("Windows.Devices.Enumeration.DeviceInformation, Windows.Devices.Enumeration, ContentType=WindowsRuntime");
            statusType = Type.GetType("Windows.Devices.Bluetooth.BluetoothConnectionStatus, Windows.Devices.Bluetooth, ContentType=WindowsRuntime");
            if (btType != null) selMethod = btType.GetMethod("GetDeviceSelectorFromConnectionStatus");
            if (diType != null)
            {
                findMethod = diType.GetMethod("FindAllAsync", new Type[] { typeof(string) });
                if (findMethod != null)
                {
                    var args = findMethod.ReturnType.GetGenericArguments();
                    if (args.Length > 0) resultArgType = args[0];
                }
            }
        }

        static object AwaitOp(object op, Type resultType)
        {
            if (op == null || resultType == null) return null;
            var asTask = typeof(System.WindowsRuntimeSystemExtensions)
                .GetMethods()
                .First(m => m.Name == "AsTask" && m.GetParameters().Length == 1 &&
                            m.GetParameters()[0].ParameterType.Name == "IAsyncOperation`1");
            var task = (Task)asTask.MakeGenericMethod(resultType).Invoke(null, new object[] { op });
            if (!task.Wait(8000)) throw new TimeoutException("WinRT call timed out");
            var prop = task.GetType().GetProperty("Result");
            return prop != null ? prop.GetValue(task) : null;
        }

        public bool AnyConnected()
        {
            try
            {
                if (btType == null || diType == null || statusType == null || selMethod == null || findMethod == null) return false;
                var connectedVal = Enum.ToObject(statusType, 1);   // BluetoothConnectionStatus.Connected
                var selector = selMethod.Invoke(null, new object[] { connectedVal }) as string;
                if (string.IsNullOrEmpty(selector)) return false;
                var op = findMethod.Invoke(null, new object[] { selector });
                var res = AwaitOp(op, resultArgType);
                var en = res as IEnumerable;
                if (en == null) return false;
                foreach (var d in en) { if (d != null) return true; }
                return false;
            }
            catch { return false; }
        }
    }

    class BarForm : Form
    {
        const int GWL_EXSTYLE = -20;
        const int WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000, WS_EX_LAYERED = 0x80000;
        const int ULW_ALPHA = 2;
        const byte AC_SRC_OVER = 0, AC_SRC_ALPHA = 1;
        const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOACTIVATE = 0x10;
        const uint ABM_NEW = 0x00000000, ABM_REMOVE = 0x00000001, ABM_SETPOS = 0x00000003;
        const int ABE_TOP = 1;

        [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int CX, CY; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
        [StructLayout(LayoutKind.Sequential)]
        struct BITMAPINFOHEADER
        {
            public uint biSize;
            public int biWidth, biHeight;
            public ushort biPlanes, biBitCount;
            public uint biCompression, biSizeImage;
            public int biXPelsPerMeter, biYPelsPerMeter;
            public uint biClrUsed, biClrImportant;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct APPBARDATA
        {
            public uint cbSize; public IntPtr hWnd; public uint uCallbackMessage;
            public uint uEdge; public RECT rc; public IntPtr lParam;
        }

        delegate bool EnumProc(IntPtr h, IntPtr l);

        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr h);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool GetCursorPos(out Point lpPoint);
        [DllImport("user32.dll")] static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT ptDst, ref SIZE size,
            IntPtr hdcSrc, ref POINT ptSrc, int crKey, ref BLENDFUNCTION blend, int flags);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER bmi,
            uint usage, out IntPtr bits, IntPtr hSection, uint offset);
        [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory", SetLastError = false)]
        static extern void CopyMemory(IntPtr dest, IntPtr src, uint count);
        [DllImport("shell32.dll")] static extern UIntPtr SHAppBarMessage(uint dwMessage, ref APPBARDATA pData);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr ShellExecute(IntPtr hwnd, string verb, string file, string parms, string dir, int show);

        [StructLayout(LayoutKind.Sequential)]
        struct MEMORYSTATUSEX
        {
            public uint dwLength, dwMemoryLoad;
            public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
        }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);
        [DllImport("user32.dll")] static extern short GetKeyState(int vKey);

        // global mouse hook: close an open popup menu on any outside click,
        // anywhere on screen (the click itself is never swallowed)
        delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);
        [StructLayout(LayoutKind.Sequential)]
        struct MSLLHOOKSTRUCT { public POINT pt; public uint mouseData; public uint flags; public uint time; public IntPtr dwExtraInfo; }
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);
        [DllImport("user32.dll", SetLastError = true)] static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr GetModuleHandle(string lpModuleName);
        IntPtr mouseHook;
        LowLevelMouseProc mouseHookProc;
        ContextMenuStrip openMenu;

        // Core Audio (WASAPI) capture-session check for the mic privacy dot.
        // GUIDs verified against the Windows SDK headers.
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        class MMDeviceEnumeratorObj { }
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator
        {
            int EnumAudioEndpoints(int flow, int mask, out IMMDeviceCollection devs);
            int GetDefaultAudioDevice(int flow, int role, out IMMDevice dev);
            int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice dev);
            int RegisterEndpointNotificationCallback(IntPtr client);
            int UnregisterEndpointNotificationCallback(IntPtr client);
        }
        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceCollection { int GetCount(out uint c); int Item(uint i, out IMMDevice d); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice
        {
            int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
            int OpenPropertyStore(int access, out IntPtr props);
            int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
            int GetState(out int state);
        }
        [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioSessionManager2
        {
            int GetAudioSessionControl(uint flags, Guid ctx, out IntPtr c);
            int GetSimpleAudioVolume(uint flags, Guid ctx, out IntPtr v);
            int GetSessionEnumerator(out IAudioSessionEnumerator e);
            int RegisterSessionNotification(IntPtr c);
            int UnregisterSessionNotification(IntPtr c);
            int RegisterDuckNotification([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr c);
            int UnregisterDuckNotification(IntPtr c);
        }
        [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioSessionEnumerator { int GetCount(out int c); int GetSession(int i, out IAudioSessionControl s); }
        [ComImport, Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioSessionControl { int GetState(out int state); }

        static bool MicSessionActive()
        {
            object enumerator = null, collection = null, device = null, manager = null;
            try
            {
                enumerator = new MMDeviceEnumeratorObj();
                var en = (IMMDeviceEnumerator)enumerator;
                IMMDeviceCollection coll;
                if (en.EnumAudioEndpoints(1, 1, out coll) != 0) return false;   // eCapture, DEVICE_STATE_ACTIVE
                collection = coll;
                uint count;
                if (coll.GetCount(out count) != 0) return false;
                var mgrGuid = new Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F");
                for (uint i = 0; i < count; i++)
                {
                    IMMDevice dev;
                    if (coll.Item(i, out dev) != 0) continue;
                    device = dev;
                    object mgrObj;
                    if (dev.Activate(ref mgrGuid, 23, IntPtr.Zero, out mgrObj) != 0 || mgrObj == null) continue;
                    manager = mgrObj;
                    var mgr = (IAudioSessionManager2)mgrObj;
                    IAudioSessionEnumerator se;
                    if (mgr.GetSessionEnumerator(out se) == 0 && se != null)
                    {
                        int sc;
                        if (se.GetCount(out sc) == 0)
                        {
                            for (int j = 0; j < sc; j++)
                            {
                                IAudioSessionControl ctl;
                                if (se.GetSession(j, out ctl) != 0 || ctl == null) continue;
                                int state;
                                bool active = ctl.GetState(out state) == 0 && state == 1;   // AudioSessionStateActive
                                try { Marshal.ReleaseComObject(ctl); } catch { }
                                if (active) return true;
                            }
                        }
                        try { Marshal.ReleaseComObject(se); } catch { }
                    }
                }
                return false;
            }
            catch { return false; }
            finally
            {
                try { if (manager != null) Marshal.ReleaseComObject(manager); } catch { }
                try { if (device != null) Marshal.ReleaseComObject(device); } catch { }
                try { if (collection != null) Marshal.ReleaseComObject(collection); } catch { }
                try { if (enumerator != null) Marshal.ReleaseComObject(enumerator); } catch { }
            }
        }

        // Windows acrylic blur-behind for the frosted-glass background
        const int WCA_ACCENT_POLICY = 19;
        [StructLayout(LayoutKind.Sequential)]
        struct AccentPolicy
        {
            public int AccentState, AccentFlags;
            public uint GradientColor;
            public int AnimationId;
        }
        [DllImport("user32.dll")]
        static extern int SetWindowCompositionAttribute(IntPtr hwnd, int attr, ref AccentPolicy policy);

        void ApplyGlass()
        {
            try
            {
                var policy = new AccentPolicy();
                policy.AccentState = 4;       // ACCENT_ENABLE_ACRYLIC_BLURBEHIND
                policy.AccentFlags = 2;
                // ARGB tint: ~70% alpha dark (matches DarkBack), follows theme
                uint tint = dark ? 0xB3202024u : 0xB3F2F2F4u;
                policy.GradientColor = tint;
                policy.AnimationId = 0;
                SetWindowCompositionAttribute(Handle, WCA_ACCENT_POLICY, ref policy);
            }
            catch { }
        }

        class WinInfo
        {
            public IntPtr Hwnd;
            public int Pid;
            public string Title = "";
            public string ClassName = "";
            public string ProcessName = "";
            public string ProcessPath = "";
            public Rectangle Rect;
            public bool Iconic;
            public bool Visible;
        }

        readonly Config cfg;
        readonly bool preview;
        readonly string demo;
        readonly MediaWatcher watcher = new MediaWatcher();
        readonly BluetoothWatcher btWatcher = new BluetoothWatcher();
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        readonly object mediaLock = new object();
        readonly Dictionary<int, string> appNameCache = new Dictionary<int, string>();

        Font appFont, textFont, smallFont;
        Font iconFont, iconFontSmall;             // Google Material Icons (from materialicons.ttf), null if unavailable
        PrivateFontCollection iconFontCollection; // kept alive for the app's lifetime
        Image logoImg;
        Bitmap frame;   // last rendered frame, drawn by OnPaint (normal window painting so screenshot tools can capture the bar)
        System.Windows.Forms.Timer uiTimer;
        Thread pollThread;
        volatile bool stop;
        volatile Track latest;
        Track shown;
        volatile bool btConnected;
        volatile string netUpText = "0.0KB/s";
        volatile string netDownText = "0.0KB/s";
        volatile string weatherText = "";
        volatile string cpuText = "";
        volatile string ramText = "";
        string weatherIconChar = "";
        volatile bool weatherIsNight;
        string weatherDesc = "";
        DateTime nextWeatherFetch = DateTime.MinValue;
        volatile bool micActive;
        volatile bool capsLockOn, numLockOn;


        long artGlanceUntilTicks;
        bool artGlancing;
        float artGlanceOx, artGlanceOy;
        string lastGlanceKey = "";
        float nightPupilScale = 1f;
        bool nightPupilMoving;
        long noticeGlanceUntilTicks;
        bool noticeGlancing;
        float noticeOx, noticeOy;
        DateTime nextNoticeGlance = DateTime.MinValue;
        bool prevMicActive, prevBtConnected;
        string precipKind = "";
        bool precipActive;
        readonly object procLock = new object();
        List<ProcSample> procNow, procPrev;
        DateTime procNowTime, procPrevTime;

        class ProcSample { public int Pid; public string Name; public long CpuTicks; public long Mem; }
        readonly List<string> forecastLines = new List<string>();
        DateTime nextForecastFetch = DateTime.MinValue;
        DateTime nextUpdateCheck = DateTime.MinValue;
        volatile bool updateBusy;
        string forecastPlace = "";
        long widenUntilTicks;
        readonly HashSet<IntPtr> toastHwnds = new HashSet<IntPtr>();
        readonly int ownPid = Process.GetCurrentProcess().Id;
        volatile bool clickBlinkPending;
        long lastZSlot = -1;
        bool zFrameChanged;
        int eyeZPhase;
        bool eyesWidened;
        Bitmap cachedArt;
        string cachedArtKey = "";
        string appName = "";
        bool dark = true;
        int tickCount;
        string lastSig;
        string hoverKey = "";
        float hoverFade;
        string hoverShownKey = "";
        bool hoverFading;
        bool appBarRegistered;
        public bool UserExit;

        Rectangle logoRect, textRect, prevRect, playRect, nextRect, netRect, btRect, artRect, weatherRect, clipRect, appRect, appIconRect, cpuRamRect, screenshotRect, eyesRect, privacyRect, lockRect;
        bool hasTextRect, hasMediaRects, hasNetRect, hasBtRect, hasArtRect, hasWeatherRect, hasClipRect, hasAppRect, hasAppIcon, hasCpuRamRect, hasScreenshotRect, hasEyesRect, hasPrivacyRect, hasLockRect;
        float pupilOx1, pupilOy1, pupilOx2, pupilOy2;   // smoothed googly-eye pupil offsets
        bool pupilsMoving;                              // true while pupils are still settling toward the cursor
        // fun eye animation state: blinks, sleepy droop after idle, idle glances
        readonly Random eyeRnd = new Random();
        DateTime nextBlink = DateTime.MinValue;
        DateTime blinkStart;
        bool blinking;
        double blinkDurMs = 380;
        double blinkScale = 1;
        double droopScale = 1;
        bool droopMoving;
        bool sleepyNow;
        DateTime lastCursorMove = DateTime.Now;
        string lastCursorSigEye = "";
        bool cursorSeen;
        DateTime nextGlance = DateTime.MinValue;
        float glanceOx, glanceOy;
        bool glancing;
        bool glanceChanged;
        string eyeEmotion = "normal";   // happy / wink / excited / stressed / sleepy / normal
        bool cpuStressed;

        int fgPid;
        IntPtr fgHwnd;
        string fgProcPath = "";
        Bitmap fgIconBmp;
        readonly Dictionary<string, Bitmap> appIconCache = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);

        class ClipItem
        {
            public string Text;
            public DateTime Time;
        }
        readonly List<ClipItem> clipHistory = new List<ClipItem>();
        string lastClipSig = null;

        public BarForm(Config c, bool previewMode, string demoText)
        {
            cfg = c; preview = previewMode; demo = demoText;
            watcher.FetchArt = cfg.ShowAlbumArt;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Size = new Size(1, 1);
            Location = new Point(-5000, -5000);
            BackColor = Color.Black;
            DoubleBuffered = true;
            try { appFont = new Font(cfg.FontName, 13, FontStyle.Bold, GraphicsUnit.Pixel); } catch { appFont = new Font("Segoe UI", 13, FontStyle.Bold, GraphicsUnit.Pixel); }
            try { textFont = new Font(cfg.FontName, 12, FontStyle.Regular, GraphicsUnit.Pixel); } catch { textFont = new Font("Segoe UI", 12, FontStyle.Regular, GraphicsUnit.Pixel); }
            try { smallFont = new Font(cfg.FontName, 11, FontStyle.Bold, GraphicsUnit.Pixel); } catch { smallFont = new Font("Segoe UI", 11, FontStyle.Bold, GraphicsUnit.Pixel); }
            try
            {
                string ip = cfg.IconFontPath;
                if (!Path.IsPathRooted(ip)) ip = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ip);
                if (File.Exists(ip))
                {
                    iconFontCollection = new PrivateFontCollection();
                    iconFontCollection.AddFontFile(ip);
                    var fam = iconFontCollection.Families[0];
                    iconFont = new Font(fam, 18, FontStyle.Regular, GraphicsUnit.Pixel);
                    iconFontSmall = new Font(fam, 12, FontStyle.Regular, GraphicsUnit.Pixel);
                }
            }
            catch { iconFont = null; iconFontSmall = null; }
            Load += OnLoaded;
            FormClosing += OnClosing;
            try { InstallMouseHook(); } catch { }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                if (cfg != null && cfg.FrostedGlass && !preview) cp.ExStyle |= WS_EX_LAYERED;
                return cp;
            }
        }

        void OnLoaded(object sender, EventArgs e)
        {
            try
            {
                string lp = cfg.LogoPath;
                if (!Path.IsPathRooted(lp)) lp = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, lp);
                if (File.Exists(lp)) logoImg = Image.FromFile(lp);
            }
            catch { }
            if (!preview) RegisterAppBar();
            // NOTE: no window-accent call here; with UpdateLayeredWindow it breaks
            // composed content. Frosted mode uses a translucent layered tint instead.
            pollThread = new Thread(PollLoop);
            pollThread.IsBackground = true;
            pollThread.SetApartmentState(ApartmentState.MTA);
            pollThread.Start();
            uiTimer = new System.Windows.Forms.Timer();
            uiTimer.Interval = 100;   // eyes repaint on cursor movement only (see Tick), no extra tick cost
            uiTimer.Tick += delegate { Tick(); };
            uiTimer.Start();
            Tick();
        }

        void OnClosing(object sender, FormClosingEventArgs e)
        {
            stop = true;
            wake.Set();
            RemoveMouseHook();
            if (uiTimer != null) uiTimer.Stop();
            if (appBarRegistered) UnregisterAppBar();
            if (frame != null) { frame.Dispose(); frame = null; }
            if (cachedArt != null) { cachedArt.Dispose(); cachedArt = null; }
            lock (appIconCache)
            {
                foreach (var kv in appIconCache) { try { if (kv.Value != null) kv.Value.Dispose(); } catch { } }
                appIconCache.Clear();
            }
        }

        Rectangle BarBounds()
        {
            var scr = Screen.PrimaryScreen.Bounds;
            int y = preview ? scr.Top + cfg.Height : scr.Top;
            return new Rectangle(scr.Left, y, scr.Width, cfg.Height);
        }

        void RegisterAppBar()
        {
            try
            {
                var scr = Screen.PrimaryScreen.Bounds;
                var data = new APPBARDATA();
                data.cbSize = (uint)Marshal.SizeOf(typeof(APPBARDATA));
                data.hWnd = Handle;
                data.uEdge = ABE_TOP;
                data.rc = new RECT { Left = scr.Left, Top = scr.Top, Right = scr.Right, Bottom = scr.Top + cfg.Height };
                SHAppBarMessage(ABM_NEW, ref data);
                SHAppBarMessage(ABM_SETPOS, ref data);
                appBarRegistered = true;
            }
            catch { }
        }

        void UnregisterAppBar()
        {
            try
            {
                var scr = Screen.PrimaryScreen.Bounds;
                var data = new APPBARDATA();
                data.cbSize = (uint)Marshal.SizeOf(typeof(APPBARDATA));
                data.hWnd = Handle;
                data.uEdge = ABE_TOP;
                data.rc = new RECT { Left = scr.Left, Top = scr.Top, Right = scr.Right, Bottom = scr.Top + cfg.Height };
                SHAppBarMessage(ABM_REMOVE, ref data);
                appBarRegistered = false;
            }
            catch { }
        }

        Track DemoTrack()
        {
            return new Track { Title = demo, Artist = "", Status = 4, App = "demo", HasActive = true };
        }

        static string FmtRate(double kbPerSec)
        {
            if (kbPerSec < 0) kbPerSec = 0;
            if (kbPerSec < 1024) return kbPerSec.ToString("0.0") + "KB/s";
            return (kbPerSec / 1024.0).ToString("0.0") + "MB/s";
        }

        void PollLoop()
        {
            long lastRx = -1, lastTx = -1;
            DateTime lastT = DateTime.MinValue;
            int iter = 0;
            PerformanceCounter cpuCounter = null;
            try
            {
                cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total");
                cpuCounter.NextValue();   // prime it; the real value comes on the next call
            }
            catch { cpuCounter = null; }
            while (!stop)
            {
                try
                {
                    Track t = null;
                    if (demo != null) t = DemoTrack();
                    else { lock (mediaLock) t = watcher.Current(); }
                    latest = t;

                    if (iter % 4 == 0)
                    {
                        try { btConnected = btWatcher.AnyConnected(); } catch { }
                    }
                    if (iter % 2 == 0)
                    {
                        if (cfg.ShowPrivacy) { try { micActive = MicSessionActive(); } catch { } }
                        if (cfg.ShowEyes) { try { ScanToasts(); } catch { } }
                        if (cfg.ShowLocks)
                        {
                            try { capsLockOn = (GetKeyState(0x14) & 1) != 0; numLockOn = (GetKeyState(0x90) & 1) != 0; }
                            catch { }
                        }
                        try
                        {
                            var list = new List<ProcSample>();
                            foreach (var pr in Process.GetProcesses())
                            {
                                try { list.Add(new ProcSample { Pid = pr.Id, Name = pr.ProcessName, CpuTicks = pr.TotalProcessorTime.Ticks, Mem = pr.WorkingSet64 }); }
                                catch { }
                                finally { try { pr.Dispose(); } catch { } }
                            }
                            lock (procLock) { procPrev = procNow; procPrevTime = procNowTime; procNow = list; procNowTime = DateTime.Now; }
                        }
                        catch { }
                    }

                    if (cfg.ShowWeather && DateTime.Now >= nextWeatherFetch)
                    {
                        bool ok = false;
                        try { ok = FetchWeather(); } catch { }
                        nextWeatherFetch = DateTime.Now.AddMinutes(ok ? 10 : 0.5);
                        if (ok && DateTime.Now >= nextForecastFetch)
                        {
                            bool fok = false;
                            try { fok = FetchWeatherForecast(); } catch { }
                            nextForecastFetch = DateTime.Now.AddMinutes(fok ? 30 : 5);
                        }
                    }

                    if (cfg.ShowCpuRam)
                    {
                        try
                        {
                            if (cpuCounter != null)
                            {
                                float v = cpuCounter.NextValue();
                                if (v < 0) v = 0;
                                if (v > 100) v = 100;
                                cpuText = Math.Round(v) + "%";
                            }
                        }
                        catch { }
                        try
                        {
                            var ms = new MEMORYSTATUSEX();
                            ms.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
                            if (GlobalMemoryStatusEx(ref ms) && ms.ullTotalPhys > 0)
                            {
                                double used = 100.0 * (1.0 - (double)ms.ullAvailPhys / (double)ms.ullTotalPhys);
                                ramText = Math.Round(used) + "%";
                            }
                        }
                        catch { }
                    }

                    try
                    {
                        long rx = 0, tx = 0;
                        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                        {
                            if (ni.OperationalStatus != OperationalStatus.Up) continue;
                            if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                            if (ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                            var st = ni.GetIPv4Statistics();
                            rx += st.BytesReceived;
                            tx += st.BytesSent;
                        }
                        var now = DateTime.Now;
                        if (lastRx >= 0 && lastTx >= 0)
                        {
                            double secs = (now - lastT).TotalSeconds;
                            if (secs >= 0.5)
                            {
                                double downKb = (rx - lastRx) / 1024.0 / secs;
                                double upKb = (tx - lastTx) / 1024.0 / secs;
                                if (downKb < 0) downKb = 0;
                                if (upKb < 0) upKb = 0;
                                netDownText = FmtRate(downKb);
                                netUpText = FmtRate(upKb);
                            }
                        }
                        lastRx = rx; lastTx = tx; lastT = now;
                    }
                    catch { }
                }
                catch { }
                iter++;
                wake.WaitOne(Math.Max(250, cfg.PollMs));
            }
        }

        static string JsonMatch(string json, string pattern)
        {
            try
            {
                var m = Regex.Match(json, pattern);
                return m.Success ? m.Groups[1].Value : "";
            }
            catch { return ""; }
        }

        static string WeatherIconChar(string desc, bool night)
        {
            string d = (desc ?? "").ToLowerInvariant();
            if (d.Contains("sunny") || d.Contains("clear")) return night ? "\uEF44" : "\uE430";   // moon at night, wb_sunny by day
            if (d.Contains("partly")) return night ? "\uEF44" : "\uE42D";                          // moon at night, wb_cloudy by day
            return "\uE2BD";                                                                      // cloud (rain/thunder/snow/fog/overcast)
        }

        string WeatherUrl()
        {
            string loc = (cfg.WeatherLocation ?? "").Trim();
            return "https://wttr.in/" + Uri.EscapeDataString(loc) + "?format=j1";
        }

        string DownloadText(string url)
        {
            try
            {
                using (var wc = new WebClient())
                {
                    wc.Encoding = Encoding.UTF8;
                    wc.Headers[HttpRequestHeader.UserAgent] = "WinDock/1.0";
                    return wc.DownloadString(url);
                }
            }
            catch { return null; }
        }

        bool GeocodeCity(string name, out double lat, out double lon)
        {
            lat = 0; lon = 0;
            string url = "https://geocoding-api.open-meteo.com/v1/search?name=" +
                Uri.EscapeDataString(name) + "&count=1&language=en&format=json";
            string json = DownloadText(url);
            if (string.IsNullOrEmpty(json)) return false;
            string la = JsonMatch(json, "\"latitude\"\\s*:\\s*(-?\\d+(?:\\.\\d+)?)");
            string lo = JsonMatch(json, "\"longitude\"\\s*:\\s*(-?\\d+(?:\\.\\d+)?)");
            if (string.IsNullOrEmpty(la) || string.IsNullOrEmpty(lo)) return false;
            try
            {
                lat = double.Parse(la, System.Globalization.CultureInfo.InvariantCulture);
                lon = double.Parse(lo, System.Globalization.CultureInfo.InvariantCulture);
                return true;
            }
            catch { return false; }
        }

        void ScanToasts()
        {
            var seen = new HashSet<IntPtr>();
            int sw = Screen.PrimaryScreen.Bounds.Width;
            EnumWindows((h, l) =>
            {
                try
                {
                    if (!IsWindowVisible(h)) return true;
                    var cls = new StringBuilder(256);
                    GetClassNameW(h, cls, 256);
                    string cn = cls.ToString();
                    if (cn.IndexOf("Toast", StringComparison.OrdinalIgnoreCase) < 0 &&
                        cn.IndexOf("CoreWindow", StringComparison.OrdinalIgnoreCase) < 0) return true;
                    RECT r;
                    if (!GetWindowRect(h, out r)) return true;
                    int w = r.Right - r.Left, hh = r.Bottom - r.Top;
                    if (w < 280 || w > 560 || hh < 60 || hh > 180) return true;
                    if (r.Left < sw * 55 / 100) return true;
                    seen.Add(h);
                    if (!toastHwnds.Contains(h))
                        widenUntilTicks = DateTime.Now.AddSeconds(2.5).Ticks;   // eyes widen at the new notification
                }
                catch { }
                return true;
            }, IntPtr.Zero);
            toastHwnds.Clear();
            foreach (var h in seen) toastHwnds.Add(h);
        }

        bool FetchWeather()
        {
            try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; } catch { }   // TLS 1.2 (numeric: not in the 4.0 ref enum)
            string loc = (cfg.WeatherLocation ?? "").Trim();

            if (!string.IsNullOrEmpty(loc))
            {
                // Open-Meteo (no API key): geocode the city, then read current temperature.
                double lat, lon;
                if (!GeocodeCity(loc, out lat, out lon)) return false;
                string url = "https://api.open-meteo.com/v1/forecast?latitude=" +
                    lat.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                    "&longitude=" + lon.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                    "&current=temperature_2m,weather_code,is_day&timezone=GMT";
                string json = DownloadText(url);
                if (string.IsNullOrEmpty(json)) return false;
                string tempStr = JsonMatch(json, "\"temperature_2m\"\\s*:\\s*(-?\\d+(?:\\.\\d+)?)");
                string codeStr = JsonMatch(json, "\"weather_code\"\\s*:\\s*(\\d+)");
                string isDayStr = JsonMatch(json, "\"is_day\"\\s*:\\s*(\\d+)");
                if (string.IsNullOrEmpty(tempStr)) return false;
                double t;
                if (!double.TryParse(tempStr, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out t)) return false;
                int tempVal = cfg.WeatherUnit == "f"
                    ? (int)Math.Round(t * 9.0 / 5.0 + 32.0)
                    : (int)Math.Round(t);
                int code;
                int.TryParse(codeStr, out code);
                weatherText = tempVal + "\u00B0";
                weatherDesc = "OpenMeteo " + code;
                bool night = isDayStr == "0";
                weatherIsNight = night;
                weatherIconChar = night
                    ? (code <= 2 ? "\uEF44" : "\uE2BD")                                            // moon (clear/partly) at night
                    : (code == 0 ? "\uE430" : (code <= 2 ? "\uE42D" : "\uE2BD"));
                return true;
            }

            // No city set: fall back to wttr.in auto-by-IP.
            string wjson = DownloadText(WeatherUrl());
            if (string.IsNullOrEmpty(wjson)) return false;
            string tempC = JsonMatch(wjson, "\"temp_C\"\\s*:\\s*\"(-?\\d+)\"");
            string tempF = JsonMatch(wjson, "\"temp_F\"\\s*:\\s*\"(-?\\d+)\"");
            string desc = JsonMatch(wjson, "\"weatherDesc\"\\s*:\\s*\\[\\s*\\{\\s*\"value\"\\s*:\\s*\"([^\"]+)\"");
            string temp = cfg.WeatherUnit == "f" ? tempF : tempC;
            if (string.IsNullOrEmpty(temp)) return false;
            weatherText = temp + "\u00B0";
            weatherDesc = desc ?? "";
            string dayTime = JsonMatch(wjson, "\"isDayTime\"\\s*:\\s*\"([^\"]+)\"");
            weatherIsNight = dayTime == "no";
            weatherIconChar = WeatherIconChar(weatherDesc, dayTime == "no");
            return true;
        }

        static string[] JsonArrayStrings(string json, string pattern)
        {
            try
            {
                var m = Regex.Match(json, pattern);
                if (!m.Success) return new string[0];
                var parts = m.Groups[1].Value.Split(',');
                for (int i = 0; i < parts.Length; i++) parts[i] = parts[i].Trim().Trim('"');
                return parts;
            }
            catch { return new string[0]; }
        }

        static string WxWord(int code)
        {
            if (code == 0 || code == 1) return "Clear";
            if (code == 2) return "Partly cloudy";
            if (code == 45 || code == 46) return "Fog";
            if (code >= 51 && code <= 57) return "Drizzle";
            if (code >= 61 && code <= 67) return "Rain";
            if (code >= 71 && code <= 77) return "Snow";
            if (code >= 80 && code <= 82) return "Showers";
            if (code >= 85 && code <= 86) return "Snow showers";
            if (code >= 95) return "Thunderstorm";
            return "Cloudy";
        }

        bool FetchWeatherForecast()
        {
            try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; } catch { }
            string loc = (cfg.WeatherLocation ?? "").Trim();
            if (string.IsNullOrEmpty(loc))
            {
                forecastLines.Clear();
                forecastLines.Add("Forecast needs a city:");
                forecastLines.Add("set weatherlocation in settings.ini");
                return false;
            }
            double lat, lon;
            if (!GeocodeCity(loc, out lat, out lon)) return false;
            string url = "https://api.open-meteo.com/v1/forecast?latitude=" +
                lat.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                "&longitude=" + lon.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                "&hourly=temperature_2m,weather_code,is_day&daily=temperature_2m_max,temperature_2m_min&forecast_days=2&timezone=auto";
            string json = DownloadText(url);
            if (string.IsNullOrEmpty(json)) return false;
            string[] times = JsonArrayStrings(json, "\"time\"\\s*:\\s*\\[([^\\]]+)\\]");
            string[] temps = JsonArrayStrings(json, "\"temperature_2m\"\\s*:\\s*\\[([^\\]]+)\\]");
            string[] codes = JsonArrayStrings(json, "\"weather_code\"\\s*:\\s*\\[([^\\]]+)\\]");
            string[] dmax = JsonArrayStrings(json, "\"temperature_2m_max\"\\s*:\\s*\\[([^\\]]+)\\]");
            string[] dmin = JsonArrayStrings(json, "\"temperature_2m_min\"\\s*:\\s*\\[([^\\]]+)\\]");
            if (times.Length == 0 || temps.Length == 0) return false;

            Func<double, int> conv = delegate(double v)
            {
                return cfg.WeatherUnit == "f" ? (int)Math.Round(v * 9.0 / 5.0 + 32.0) : (int)Math.Round(v);
            };
            var inv = System.Globalization.CultureInfo.InvariantCulture;

            forecastLines.Clear();
            forecastPlace = loc;
            forecastLines.Add(loc + "  now " + (string.IsNullOrEmpty(weatherText) ? "--" : weatherText));
            if (dmax.Length > 0 && dmin.Length > 0)
            {
                double mx, mn;
                if (double.TryParse(dmax[0], System.Globalization.NumberStyles.Float, inv, out mx) &&
                    double.TryParse(dmin[0], System.Globalization.NumberStyles.Float, inv, out mn))
                    forecastLines.Add("Today  high " + conv(mx) + "\u00B0  low " + conv(mn) + "\u00B0");
            }
            string nowKey = DateTime.Now.ToString("yyyy-MM-ddTHH:00");
            int start = 0;
            for (int i = 0; i < times.Length; i++)
                if (string.Compare(times[i], nowKey) >= 0) { start = i; break; }
            int added = 0;
            for (int i = start; i < times.Length && added < 8; i++)
            {
                double tv;
                if (!double.TryParse(temps[i], System.Globalization.NumberStyles.Float, inv, out tv)) continue;
                int code = -1;
                if (i < codes.Length) int.TryParse(codes[i], out code);
                DateTime dt;
                string label = times[i];
                if (DateTime.TryParse(times[i], out dt)) label = dt.ToString("ddd h tt", inv);
                forecastLines.Add(label + "   " + conv(tv) + "\u00B0  " + WxWord(code));
                added++;
            }
            return forecastLines.Count > 1;
        }

        bool ReadDarkTheme()
        {
            if (cfg.Theme == "dark") return true;
            if (cfg.Theme == "light") return false;
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (key != null)
                    {
                        object v = key.GetValue("AppsUseLightTheme");
                        if (v != null) return Convert.ToInt32(v) == 0;
                    }
                }
            }
            catch { }
            return true;
        }

        string DisplayNameForProcess(int pid, string procName)
        {
            lock (appNameCache)
            {
                string cached;
                if (appNameCache.TryGetValue(pid, out cached)) return cached;
            }
            string display = null;
            string pn = (procName ?? "").ToLowerInvariant();
            if (pn == "explorer") display = "Explorer";
            else if (pn == "chrome") display = "Google Chrome";
            else if (pn == "msedge") display = "Microsoft Edge";
            else if (pn == "wmplayer") display = "Windows Media Player";
            else if (pn == "spotify") display = "Spotify";
            else if (pn == "code" || pn == "codium" || pn == "vscodium") display = "Visual Studio Code";
            else if (pn == "notepad") display = "Notepad";
            else if (pn == "opentext" || pn.Contains("opencode")) display = "OpenCode";
            else
            {
                try
                {
                    using (var p = Process.GetProcessById(pid))
                    {
                        var fi = p.MainModule != null ? p.MainModule.FileVersionInfo : null;
                        if (fi != null && !string.IsNullOrEmpty(fi.FileDescription)) display = fi.FileDescription.Trim();
                    }
                }
                catch { }
            }
            if (string.IsNullOrEmpty(display)) display = procName ?? "";
            lock (appNameCache) appNameCache[pid] = display;
            return display;
        }

        Bitmap LoadAppIcon(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            lock (appIconCache)
            {
                Bitmap bmp;
                if (appIconCache.TryGetValue(path, out bmp)) return bmp;
                bmp = null;
                try
                {
                    using (var ico = Icon.ExtractAssociatedIcon(path))
                        if (ico != null) bmp = ico.ToBitmap();
                }
                catch { }
                appIconCache[path] = bmp;
                return bmp;
            }
        }

        void UpdateForegroundApp()
        {
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero || fg == Handle) return;
                uint pid;
                GetWindowThreadProcessId(fg, out pid);
                if (pid == 0) return;
                if ((int)pid == Process.GetCurrentProcess().Id) return;
                string pn = "";
                string path = "";
                try
                {
                    using (var p = Process.GetProcessById((int)pid))
                    {
                        pn = p.ProcessName ?? "";
                        try { if (p.MainModule != null) path = p.MainModule.FileName ?? ""; } catch { }
                    }
                }
                catch { return; }
                if (pn == "ApplicationFrameHost") return;
                string dn = DisplayNameForProcess((int)pid, pn);
                if (!string.IsNullOrEmpty(dn)) appName = dn;
                fgHwnd = fg;
                if ((int)pid != fgPid)
                {
                    fgPid = (int)pid;
                    fgProcPath = path;
                    fgIconBmp = LoadAppIcon(path);
                }
            }
            catch { }
        }

        void RaiseTopMost()
        {
            try { SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE); }
            catch { }
        }

        void Tick()
        {
            try
            {
                tickCount++;
                if (tickCount % 10 == 1) dark = ReadDarkTheme();
                UpdateForegroundApp();
                if (Visible) RaiseTopMost();
                if (cfg.ShowClipboard && tickCount % 10 == 0) PollClipboard();
                if (cfg.ShowEyes) UpdateEyeAnimations();

                // auto-update: check GitHub Releases every few hours (and once at start)
                if (cfg.AutoUpdate && !preview && !updateBusy && DateTime.Now >= nextUpdateCheck)
                {
                    nextUpdateCheck = DateTime.Now.AddHours(Math.Max(1, cfg.UpdateCheckHours));
                    BeginUpdateCheck(false);
                }

                // hover highlight fade (in/out over a few ticks)
                if (hoverKey.Length > 0) hoverShownKey = hoverKey;
                {
                    float hTarget = hoverKey.Length > 0 ? 1f : 0f;
                    float hDiff = hTarget - hoverFade;
                    hoverFading = Math.Abs(hDiff) > 0.04f;
                    if (hoverFading) hoverFade += hDiff * 0.4f; else hoverFade = hTarget;
                    if (hoverFade <= 0.04f && hoverKey.Length == 0) { hoverFade = 0f; hoverShownKey = ""; }
                }

                precipKind = PrecipKindOf(weatherDesc);
                precipActive = precipKind != "";

                var t = latest;
                bool showText = demo != null || (t != null && !string.IsNullOrEmpty(t.Title) &&
                                (t.Playing || (cfg.ShowWhenPaused && (t.Status == 5 || t.Status == -1))));
                bool showMedia = demo != null || (t != null &&
                                (t.Playing || (cfg.ShowWhenPaused && (t.HasActive || t.Status == 5 || t.Status == -1))));
                string sig = appName + "|" + (t != null ? t.Key + "|" + t.Status : "-") + "|" + showText + "|" + showMedia +
                             "|" + btConnected +
                             "|" + netUpText + "|" + netDownText + "|" + weatherText + "|" + cpuText + "|" + ramText + "|" + fgPid + "|" + (t != null && t.Art != null ? t.Art.Length : 0) +
                             "|" + dark + "|" + hoverKey +
                             "|" + cfg.Height + "|" + preview +
                             "|" + (cfg.ShowEyes ? CursorSig() : "") + "|" + eyeEmotion + "|" + micActive + "|" + eyeZPhase + "|" + eyesWidened + "|" + artGlancing + "|" + precipKind + "|" + capsLockOn + "|" + numLockOn + "|" + weatherIsNight + "|" + noticeGlancing + "|" + hoverShownKey;
                // With eyes on: repaint on cursor movement (sig change), while pupils
                // settle, and for a few frames during blinks/glances/droop; otherwise idle.
                if (sig != lastSig || !Visible || pupilsMoving || blinking || droopMoving || glanceChanged || zFrameChanged || precipActive || nightPupilMoving || hoverFading)
                {
                    lastSig = sig;
                    shown = showMedia ? t : null;
                    Render();
                }
            }
            catch (Exception ex) { MediaWatcher.Log("bar: " + ex.Message); }
        }

        string FormatText(Track t)
        {
            string s = cfg.Format;
            if (string.IsNullOrEmpty(s)) s = "{artist} \u2014 {title}";
            s = s.Replace("{title}", t.Title ?? "");
            s = s.Replace("{artist}", t.Artist ?? "");
            s = s.Replace("{app}", t.App ?? "");
            while (s.Contains("  ")) s = s.Replace("  ", " ");
            s = s.Trim();
            s = s.TrimStart(' ', '\u2014', '-', '\u00b7');
            s = s.TrimEnd(' ', '\u2014', '-', '\u00b7');
            return s.Trim();
        }

        void DrawIconGlyph(Graphics g, Brush brush, Font font, string s, Rectangle r)
        {
            using (var fmt = new StringFormat(StringFormat.GenericTypographic))
            {
                fmt.FormatFlags = StringFormatFlags.NoWrap;
                fmt.Trimming = StringTrimming.None;
                fmt.Alignment = StringAlignment.Center;
                fmt.LineAlignment = StringAlignment.Center;
                g.DrawString(s, font, brush, new RectangleF(r.X, r.Y, r.Width, r.Height), fmt);
            }
        }

        void DrawTriangle(Graphics g, Brush brush, PointF[] pts)
        {
            using (var path = new GraphicsPath())
            {
                path.AddPolygon(pts);
                g.FillPath(brush, path);
            }
        }

        void Render()
        {
            var bounds = BarBounds();
            int W = Math.Max(1, bounds.Width);
            int H = Math.Max(1, bounds.Height);
            Color back = dark ? cfg.DarkBack : cfg.LightBack;
            Color fore = dark ? Color.FromArgb(255, 240, 240, 243) : Color.FromArgb(255, 24, 24, 28);

            var t = latest;
            bool showText = demo != null || (t != null && !string.IsNullOrEmpty(t.Title) &&
                            (t.Playing || (cfg.ShowWhenPaused && (t.Status == 5 || t.Status == -1))));
            bool showMedia = demo != null || (t != null &&
                            (t.Playing || (cfg.ShowWhenPaused && (t.HasActive || t.Status == 5 || t.Status == -1))));
            string text = showText && t != null ? FormatText(t) : "";
            if (string.IsNullOrEmpty(text)) showText = false;
            Bitmap artBmp = showText ? GetArtBitmap(t) : null;
            bool glass = cfg.FrostedGlass && !preview;

            // --- layout (right cluster anchored to the right edge) ---
            hasLogoRectFix(W, H);
            int marginR = 10;
            int gap = 12;
            int cursor = W - marginR;

            // mic-in-use privacy dot: far-right edge, only while a capture
            // session is active (placed first so it stays at the very edge)
            hasPrivacyRect = cfg.ShowPrivacy && micActive;
            int privW = hasPrivacyRect ? 18 : 0;
            cursor -= privW;
            privacyRect = new Rectangle(cursor, 0, privW, H);
            if (hasPrivacyRect) cursor -= gap;

            // Caps/Num Lock pill: only while a lock key is engaged
            string lockText = capsLockOn && numLockOn ? "CAPS NUM" : capsLockOn ? "CAPS" : numLockOn ? "NUM" : "";
            hasLockRect = cfg.ShowLocks && lockText.Length > 0;
            int lockW = hasLockRect ? (int)Math.Ceiling(MeasureWidth("CAPS NUM", smallFont)) + 14 : 0;   // fixed widest text: no shifting when CAPS/NUM toggle
            cursor -= lockW;
            lockRect = new Rectangle(cursor, 0, lockW, H);
            if (hasLockRect) cursor -= gap;

            hasCpuRamRect = cfg.ShowCpuRam && (!string.IsNullOrEmpty(cpuText) || !string.IsNullOrEmpty(ramText));
            int cpuRamW = 0;
            if (hasCpuRamRect)
                cpuRamW = (int)Math.Ceiling(Math.Max(MeasureWidth("CPU 100%", smallFont), MeasureWidth("RAM 100%", smallFont))) + 6;
            cursor -= cpuRamW;
            cpuRamRect = new Rectangle(cursor, 0, cpuRamW, H);
            if (hasCpuRamRect) cursor -= gap;

            hasBtRect = cfg.ShowBluetoothWhenConnected && btConnected;
            int btW = hasBtRect ? 20 : 0;
            cursor -= btW;
            btRect = new Rectangle(cursor, 0, btW, H);
            if (hasBtRect) cursor -= gap;

            hasNetRect = cfg.ShowNetwork;
            int netW = 0;
            if (hasNetRect)
            {
                // Fixed width sized to the longest possible speed string
                // ("999.9MB/s"): changing speeds must never shove the rest of
                // the dock (weather, clipboard, media, now-playing) around.
                netW = 15 + (int)Math.Ceiling(MeasureWidth("999.9MB/s", smallFont)) + 4;
            }
            cursor -= netW;
            netRect = new Rectangle(cursor, 0, netW, H);
            if (hasNetRect) cursor -= gap;

            hasClipRect = cfg.ShowClipboard;
            int clipW = hasClipRect ? 22 : 0;
            cursor -= clipW;
            clipRect = new Rectangle(cursor, 0, clipW, H);
            if (hasClipRect) cursor -= gap;

            hasWeatherRect = cfg.ShowWeather && !string.IsNullOrEmpty(weatherText);
            int weatherW = 0;
            if (hasWeatherRect)
            {
                // fixed width (widest realistic temperature): temp digit-count
                // changes must not shift the media/clipboard cluster either
                weatherW = (iconFontSmall != null ? 16 : 0) + (int)Math.Ceiling(Math.Max(MeasureWidth("-99\u00B0", smallFont), MeasureWidth("100\u00B0", smallFont))) + 8;
            }
            cursor -= weatherW;
            weatherRect = new Rectangle(cursor, 0, weatherW, H);
            if (hasWeatherRect) cursor -= gap;

            hasScreenshotRect = cfg.ShowScreenshot;
            int shotW = hasScreenshotRect ? 22 : 0;
            cursor -= shotW;
            screenshotRect = new Rectangle(cursor, 0, shotW, H);
            if (hasScreenshotRect) cursor -= gap;

            int rightClusterLeft = cursor;

            // googly eyes in the exact middle of the bar (pupils drawn in DrawEyes)
            hasEyesRect = cfg.ShowEyes;
            int eyeD = Math.Min(20, H - 4);
            if (eyeD < 10) eyeD = 10;
            int eyesW = eyeD * 2 + 8;
            eyesRect = new Rectangle((W - eyesW) / 2, (H - eyeD) / 2, eyesW, eyeD);

            hasMediaRects = showMedia;
            int mediaW = hasMediaRects ? 84 : 0;
            int mediaLeft = rightClusterLeft - mediaW;
            if (hasMediaRects)
            {
                prevRect = new Rectangle(mediaLeft, 0, 28, H);
                playRect = new Rectangle(mediaLeft + 28, 0, 28, H);
                nextRect = new Rectangle(mediaLeft + 56, 0, 28, H);
            }

            int appTextX = 34;
            hasAppIcon = cfg.ShowAppIcon && fgIconBmp != null && !string.IsNullOrEmpty(appName);
            appIconRect = Rectangle.Empty;
            if (hasAppIcon)
            {
                int isz = Math.Min(18, H - 6);
                appIconRect = new Rectangle(36, (H - isz) / 2, isz, isz);
                appTextX = 36 + isz + 5;
            }
            int appRight = appTextX + (int)Math.Ceiling(MeasureWidth(appName, appFont)) + 8;
            hasAppRect = !string.IsNullOrEmpty(appName);
            appRect = new Rectangle(34, 0, Math.Max(0, appRight - 34), H);
            int textRightBound = hasMediaRects ? mediaLeft - 10 : rightClusterLeft - 10;
            int textLeftBound = Math.Max(appRight + 16, 120);
            // Eyes sit in the middle: now-playing text starts right of the eyes and
            // stays grouped with the album art + media buttons on the right.
            if (hasEyesRect) textLeftBound = Math.Max(textLeftBound, eyesRect.Right + 12);
            int textAvail = Math.Max(0, textRightBound - textLeftBound);
            hasTextRect = showText && textAvail > 40;
            textRect = new Rectangle(textLeftBound, 0, textAvail, H);

            // album art sits between the (right-aligned) text and the media buttons
            hasArtRect = false;
            artRect = Rectangle.Empty;
            if (artBmp != null && hasTextRect)
            {
                int artSize = Math.Max(10, H - 6);
                int artX = textRect.Right - artSize;
                if (artX - 8 > textRect.X + 30)
                {
                    artRect = new Rectangle(artX, (H - artSize) / 2, artSize, artSize);
                    hasArtRect = true;
                    textRect = new Rectangle(textRect.X, 0, Math.Max(0, artRect.X - 8 - textRect.X), H);
                }
            }

            // Cap the now-playing title so a long one doesn't take over the dock:
            // keep it grouped with the art/buttons (right-aligned) and ellipsize
            // the end ourselves (GDI trimming with Far alignment would cut the start).
            string drawText = text;
            const int maxTitleW = 280;
            if (hasTextRect && textRect.Width > maxTitleW)
                textRect = new Rectangle(textRect.Right - maxTitleW, 0, maxTitleW, H);
            if (hasTextRect && MeasureWidth(text, textFont) > textRect.Width)
            {
                string ell = "\u2026";
                double ellW = MeasureWidth(ell, textFont);
                int lo = 1, hi = text.Length;
                while (lo < hi)
                {
                    int mid = (lo + hi + 1) / 2;
                    double w = MeasureWidth(text.Substring(0, mid), textFont) + ellW;
                    if (w <= textRect.Width) lo = mid; else hi = mid - 1;
                }
                drawText = text.Substring(0, lo) + ell;
            }

            if (!Visible) Show();
            if (Bounds != bounds) SetBounds(bounds.X, bounds.Y, bounds.Width, bounds.Height);

            using (var bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                // bar background: subtle vertical sheen (top a touch lighter),
                // same black/white family in both solid and frosted modes
                {
                    int ba = glass ? 205 : 255;
                    var topCol = Color.FromArgb(ba, Math.Min(255, back.R + 7), Math.Min(255, back.G + 7), Math.Min(255, back.B + 7));
                    var botCol = Color.FromArgb(ba, back.R, back.G, back.B);
                    using (var bgBrush = new LinearGradientBrush(new RectangleF(0, 0, W, H), topCol, botCol, LinearGradientMode.Vertical))
                        g.FillRectangle(bgBrush, 0, 0, W, H);
                }

                // subtle bottom hairline
                using (var linePen = new Pen(Color.FromArgb(dark ? 60 : 50, fore.R, fore.G, fore.B)))
                    g.DrawLine(linePen, 0, H - 1, W - 1, H - 1);

                // weather particles drifting over the glass (behind the content)
                if (precipActive) DrawPrecip(g, W, H);

                // hover highlight
                Rectangle? hov = HoverRect();
                if (hov != null && hoverFade > 0.02f)
                {
                    var hr = hov.Value;
                    int ha = (int)Math.Round((dark ? 34 : 24) * hoverFade);
                    var pillRect = new Rectangle(hr.X + 1, 2, Math.Max(4, hr.Width - 2), H - 4);
                    using (var hb = new SolidBrush(Color.FromArgb((byte)Math.Max(0, Math.Min(255, ha)), fore.R, fore.G, fore.B)))
                    using (var hp = RoundedRectPath(pillRect, (H - 4) / 2))
                        g.FillPath(hb, hp);
                }

                using (var foreBrush = new SolidBrush(fore))
                using (var foreDimBrush = new SolidBrush(Color.FromArgb(205, fore.R, fore.G, fore.B)))
                {
                    // logo
                    if (logoImg != null)
                    {
                        int ls = Math.Min(20, H - 4);
                        g.DrawImage(logoImg, new Rectangle(6, (H - ls) / 2, ls, ls));
                    }

                    // foreground app icon
                    if (hasAppIcon && fgIconBmp != null) g.DrawImage(fgIconBmp, appIconRect);

                    // active app name
                    if (!string.IsNullOrEmpty(appName))
                    {
                        using (var fmt = new StringFormat(StringFormat.GenericTypographic))
                        {
                            fmt.FormatFlags = StringFormatFlags.NoWrap;
                            fmt.Trimming = StringTrimming.EllipsisCharacter;
                            fmt.LineAlignment = StringAlignment.Center;
                            int appBound = hasEyesRect ? Math.Min(textLeftBound, eyesRect.Left - 8) : textLeftBound;
                            g.DrawString(appName, appFont, foreBrush, new RectangleF(appTextX, 0, Math.Max(40, appBound - appTextX - 8), H), fmt);
                        }
                    }

                    // now-playing text (right-aligned next to the media buttons)
                    if (hasTextRect)
                    {
                        using (var fmt = new StringFormat(StringFormat.GenericTypographic))
                        {
                            fmt.FormatFlags = StringFormatFlags.NoWrap;
                            fmt.Trimming = StringTrimming.EllipsisCharacter;
                            fmt.Alignment = StringAlignment.Far;
                            fmt.LineAlignment = StringAlignment.Center;
                            g.DrawString(drawText, textFont, foreBrush, new RectangleF(textRect.X, 0, textRect.Width, H), fmt);
                        }
                    }

                    // album art (rounded corners)
                    if (hasArtRect && artBmp != null)
                    {
                        using (var path = RoundedRectPath(artRect, 5))
                        {
                            g.SetClip(path);
                            g.DrawImage(artBmp, artRect);
                            g.ResetClip();
                        }
                    }

                    // media buttons (Google Material icons when the font is present)
                    if (hasMediaRects)
                    {
                        if (iconFont != null)
                        {
                            DrawIconGlyph(g, foreBrush, iconFont, "\uE045", prevRect);   // skip_previous
                            DrawIconGlyph(g, foreBrush, iconFont, (t != null && t.Playing) ? "\uE034" : "\uE037", playRect); // pause / play_arrow
                            DrawIconGlyph(g, foreBrush, iconFont, "\uE044", nextRect);   // skip_next
                        }
                        else
                        {
                            DrawPrevGlyph(g, foreBrush, prevRect);
                            if (t != null && t.Playing) DrawPauseGlyph(g, foreBrush, playRect);
                            else DrawPlayGlyph(g, foreBrush, playRect);
                            DrawNextGlyph(g, foreBrush, nextRect);
                        }
                    }

                    // network speeds
                    if (hasNetRect) DrawNetwork(g, foreDimBrush, netRect);

                    // bluetooth (only when a device is connected)
                    if (hasBtRect)
                    {
                        if (iconFont != null) DrawIconGlyph(g, foreBrush, iconFont, "\uE1A7", btRect);   // bluetooth
                        else DrawBluetooth(g, fore, btRect);
                    }

                    // mic-in-use privacy dot (only while a capture session is active)
                    if (hasPrivacyRect)
                    {
                        float pcx = privacyRect.X + privacyRect.Width / 2f;
                        float pcy = privacyRect.Y + privacyRect.Height / 2f;
                        using (var halo = new SolidBrush(Color.FromArgb(55, 176, 32, 48)))
                            g.FillEllipse(halo, pcx - 5.5f, pcy - 5.5f, 11, 11);
                        using (var pbrush = new SolidBrush(Color.FromArgb(255, 176, 32, 48)))
                            g.FillEllipse(pbrush, pcx - 3.5f, pcy - 3.5f, 7, 7);
                    }

                    // Caps/Num Lock pill (only while engaged; click toggles it)
                    if (hasLockRect)
                    {
                        var pill = new Rectangle(lockRect.X + 1, (H - 16) / 2, Math.Max(8, lockRect.Width - 2), 16);
                        using (var path = RoundedRectPath(pill, 8))
                        using (var pen = new Pen(Color.FromArgb(130, fore.R, fore.G, fore.B), 1f))
                            g.DrawPath(pen, path);
                        using (var fmt = new StringFormat(StringFormat.GenericTypographic))
                        {
                            fmt.FormatFlags = StringFormatFlags.NoWrap;
                            fmt.Alignment = StringAlignment.Center;
                            fmt.LineAlignment = StringAlignment.Center;
                            g.DrawString(lockText, smallFont, foreBrush, new RectangleF(lockRect.X, 0, lockRect.Width, H), fmt);
                        }
                    }

                    // weather (icon + temperature)
                    if (hasWeatherRect) DrawWeather(g, foreBrush, weatherRect);

                    // CPU / RAM usage
                    if (hasCpuRamRect) DrawCpuRam(g, foreDimBrush, cpuRamRect);

                    // screenshot button
                    if (hasScreenshotRect)
                    {
                        if (iconFont != null) DrawIconGlyph(g, foreBrush, iconFont, "\uE3B0", screenshotRect);   // photo_camera
                        else DrawCameraFallback(g, fore, screenshotRect);
                    }

                    // clipboard history icon
                    if (hasClipRect)
                    {
                        if (iconFont != null) DrawIconGlyph(g, foreBrush, iconFont, "\uE14F", clipRect);   // content_paste
                        else DrawClipboardFallback(g, fore, clipRect);
                    }

                    // googly eyes (middle)
                    if (hasEyesRect) DrawEyes(g, fore, glass ? Color.FromArgb(205, back.R, back.G, back.B) : back);
                }
                if (glass)
                {
                    PaintLayered(bmp, bounds.X, bounds.Y);
                }
                else
                {
                    var oldFrame = frame;
                    frame = (Bitmap)bmp.Clone();
                    if (oldFrame != null) oldFrame.Dispose();
                    Invalidate();
                }
            }
        }

        Bitmap GetArtBitmap(Track t)
        {
            if (!cfg.ShowAlbumArt || t == null || t.Art == null || t.Art.Length == 0) return null;
            string k = t.Key + "|" + t.Art.Length;
            if (cachedArt != null && k == cachedArtKey) return cachedArt;
            try
            {
                Bitmap nb;
                using (var ms = new MemoryStream(t.Art))
                using (var src = Image.FromStream(ms))
                    nb = new Bitmap(src);
                if (cachedArt != null) cachedArt.Dispose();
                cachedArt = nb;
                cachedArtKey = k;
                return nb;
            }
            catch { return null; }
        }

        static GraphicsPath RoundedRectPath(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        static string CursorSig()
        {
            Point cp;
            return GetCursorPos(out cp) ? cp.X + "," + cp.Y : "";
        }

        static int ParsePct(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            string digits = "";
            foreach (char c in s)
            {
                if (char.IsDigit(c)) digits += c;
                else if (digits.Length > 0) break;
            }
            int v;
            return int.TryParse(digits, out v) ? v : 0;
        }

        static double ParseMBps(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            string num = "";
            foreach (char c in s)
            {
                if (char.IsDigit(c) || c == '.') num += c;
                else if (num.Length > 0) break;
            }
            double v;
            if (!double.TryParse(num, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out v)) return 0;
            if (s.Contains("GB")) v *= 1024;
            else if (s.Contains("KB")) v /= 1024;
            return v;
        }

        void UpdateEyeAnimations()
        {
            var now = DateTime.Now;
            string cs = CursorSig();
            if (!cursorSeen)
            {
                cursorSeen = true;
                lastCursorSigEye = cs;
                lastCursorMove = now;
                nextBlink = now.AddSeconds(2);
                nextGlance = now.AddSeconds(5);
            }
            else if (cs != lastCursorSigEye)
            {
                lastCursorSigEye = cs;
                lastCursorMove = now;
                glancing = false;   // cursor is back in charge
                artGlanceUntilTicks = 0;
                noticeGlanceUntilTicks = 0;
            }

            // blink when the user clicks anywhere on the bar
            if (clickBlinkPending)
            {
                clickBlinkPending = false;
                if (!blinking) { blinking = true; blinkStart = now; blinkDurMs = 300; }
            }

            // blink cycle (with occasional double-blink)
            if (!blinking && now >= nextBlink)
            {
                blinking = true;
                blinkStart = now;
                blinkDurMs = 320 + eyeRnd.Next(140);
            }
            if (blinking)
            {
                double t = (now - blinkStart).TotalMilliseconds / blinkDurMs;
                if (t >= 1)
                {
                    blinking = false;
                    blinkScale = 1;
                    double delay = 2.2 + eyeRnd.NextDouble() * 2.6;
                    if (eyeRnd.NextDouble() < 0.18) delay = 0.25;   // double-blink
                    nextBlink = now.AddSeconds(delay);
                }
                else blinkScale = 1.0 - Math.Sin(Math.PI * t) * 0.88;
            }
            else blinkScale = 1;

            // sleepy droop after 15s without cursor movement; wakes on move
            sleepyNow = (now - lastCursorMove).TotalSeconds > 15;
            double droopTarget = sleepyNow ? 0.45 : 1.0;
            droopScale += (droopTarget - droopScale) * 0.12;
            if (Math.Abs(droopTarget - droopScale) < 0.01) droopScale = droopTarget;
            droopMoving = Math.Abs(droopTarget - droopScale) > 0.02;

            // occasional glances while idle (4s..15s), then it gets sleepy instead
            if (!sleepyNow && (now - lastCursorMove).TotalSeconds > 4 && now >= nextGlance)
            {
                glancing = true;
                double ang = eyeRnd.NextDouble() * Math.PI * 2;
                double mag = 1.5 + eyeRnd.NextDouble() * 2.5;
                glanceOx = (float)(Math.Cos(ang) * mag);
                glanceOy = (float)(Math.Sin(ang) * mag * 0.7);
                glanceChanged = true;
                nextGlance = now.AddSeconds(2 + eyeRnd.NextDouble() * 2.5);
            }
            if (sleepyNow) glancing = false;

            // glance at new album art on track change
            artGlancing = now.Ticks < artGlanceUntilTicks;
            {
                var ltArt = latest;
                string kk = ltArt != null ? ltArt.Key : "";
                if (!string.IsNullOrEmpty(kk) && kk != lastGlanceKey)
                {
                    if (!string.IsNullOrEmpty(lastGlanceKey))
                    {
                        artGlanceUntilTicks = now.Ticks + 14 * TimeSpan.TicksPerMillisecond * 100;
                        artGlancing = true;
                        float ecx2 = eyesRect.X + eyesRect.Width / 2f;
                        float txp = hasArtRect ? artRect.X + artRect.Width / 2f : eyesRect.Right + 12;
                        float dx2 = txp - ecx2;
                        if (Math.Abs(dx2) > 1f) { artGlanceOx = dx2 / Math.Abs(dx2) * 4.2f; artGlanceOy = 0f; }
                    }
                    lastGlanceKey = kk;
                }
            }

            // night pupils: grow smoothly after dark, shrink back by day
            {
                float nightTarget = weatherIsNight ? 1.3f : 1f;
                nightPupilMoving = Math.Abs(nightTarget - nightPupilScale) > 0.01f;
                if (nightPupilMoving) nightPupilScale += (nightTarget - nightPupilScale) * 0.12f;
                else nightPupilScale = nightTarget;
            }

            // notice glances: eyes flick toward the Bluetooth icon the moment a
            // device connects, and toward the mic privacy dot when it appears
            // (then occasionally while the mic stays on)
            noticeGlancing = now.Ticks < noticeGlanceUntilTicks;
            if (btConnected && !prevBtConnected) TriggerNoticeGlance(btRect, hasBtRect, now);
            prevBtConnected = btConnected;
            if (micActive && !prevMicActive)
            {
                TriggerNoticeGlance(privacyRect, hasPrivacyRect, now);
                nextNoticeGlance = now.AddSeconds(6 + eyeRnd.NextDouble() * 4);
            }
            else if (micActive && now >= nextNoticeGlance)
            {
                TriggerNoticeGlance(privacyRect, hasPrivacyRect, now);
                nextNoticeGlance = now.AddSeconds(6 + eyeRnd.NextDouble() * 4);
            }
            prevMicActive = micActive;

            // Zzz float cycle while sleepy + notification widen window
            {
                long slot = now.Ticks / (TimeSpan.TicksPerMillisecond * 900);
                zFrameChanged = sleepyNow && slot != lastZSlot;
                if (slot != lastZSlot) lastZSlot = slot;
                eyeZPhase = sleepyNow ? (int)(slot % 4) : 0;
            }
            eyesWidened = widenUntilTicks > now.Ticks;

            // emotion = what's happening on the PC right now (CPU uses hysteresis
            // so the stressed face doesn't flicker around the threshold)
            int cpuPct = ParsePct(cpuText);
            if (cpuPct >= 85) cpuStressed = true;
            else if (cpuPct <= 75) cpuStressed = false;
            var lt = latest;
            if (sleepyNow) eyeEmotion = "sleepy";
            else if (lt != null && lt.Playing) eyeEmotion = "happy";
            else if (lt != null && lt.Status == 5) eyeEmotion = "wink";
            else if (cpuStressed) eyeEmotion = "stressed";
            else if (ParseMBps(netDownText) >= 10) eyeEmotion = "excited";
            else eyeEmotion = "normal";
        }

        void TriggerNoticeGlance(Rectangle target, bool hasTarget, DateTime now)
        {
            noticeGlanceUntilTicks = now.Ticks + 12 * TimeSpan.TicksPerMillisecond * 100;
            noticeGlancing = true;
            float oxv = 4.2f;   // both icons sit right of the eyes
            if (hasTarget)
            {
                float ecx = eyesRect.X + eyesRect.Width / 2f;
                float dx = (target.X + target.Width / 2f) - ecx;
                if (Math.Abs(dx) > 1f) oxv = dx / Math.Abs(dx) * 4.2f;
            }
            noticeOx = oxv;
            noticeOy = 0f;
        }

        void DrawEyes(Graphics g, Color fore, Color lidColor)
        {
            int d = eyesRect.Height;
            if (d < 8) return;
            int gap = 8;
            bool happy = eyeEmotion == "happy";
            bool excited = eyeEmotion == "excited";
            bool stressed = eyeEmotion == "stressed";
            bool sunnyDay = weatherIconChar == "\uE430" && eyeEmotion != "sleepy";   // sunny day -> sunglasses
            float pupilD = Math.Max(5f, d * 0.58f);   // big pupils covering over half the eye
            if (excited) pupilD = Math.Min(d * 0.72f, pupilD * 1.2f);
            if (stressed) pupilD *= 0.55f;
            pupilD = Math.Min(d * 0.72f, pupilD * nightPupilScale);   // pupils dilate at night
            if (eyesWidened) pupilD = Math.Min(d * 0.74f, pupilD * 1.15f);   // startled by a toast notification
            float maxOff = Math.Max(0f, d / 2f - pupilD / 2f - 1.5f);

            var eyes = new Rectangle[] {
                new Rectangle(eyesRect.X, eyesRect.Y, d, d),
                new Rectangle(eyesRect.X + d + gap, eyesRect.Y, d, d)
            };
            float[] ox = new float[] { pupilOx1, pupilOx2 };
            float[] oy = new float[] { pupilOy1, pupilOy2 };

            pupilsMoving = false;
            Point cursor;
            bool haveCursor = GetCursorPos(out cursor);
            for (int i = 0; i < 2; i++)
            {
                float tx = 0f, ty = 0f;
                if (artGlancing) { tx = artGlanceOx; ty = artGlanceOy; }
                else if (noticeGlancing) { tx = noticeOx; ty = noticeOy; }
                else if (glancing) { tx = glanceOx; ty = glanceOy; }
                else if (haveCursor)
                {
                    float cx = Bounds.X + eyes[i].X + d / 2f;
                    float cy = Bounds.Y + eyes[i].Y + d / 2f;
                    float vx = cursor.X - cx;
                    float vy = cursor.Y - cy;
                    float dist = (float)Math.Sqrt(vx * vx + vy * vy);
                    if (dist > 1f)
                    {
                        float mag = maxOff * Math.Min(1f, dist / 140f);
                        tx = vx / dist * mag;
                        ty = vy / dist * mag;
                    }
                }
                // gooey smoothing toward the target offset
                float ddx = tx - ox[i], ddy = ty - oy[i];
                if (Math.Abs(ddx) > 0.08f || Math.Abs(ddy) > 0.08f) pupilsMoving = true;
                ox[i] += ddx * 0.35f;
                oy[i] += ddy * 0.35f;
            }
            pupilOx1 = ox[0]; pupilOy1 = oy[0];
            pupilOx2 = ox[1]; pupilOy2 = oy[1];
            glanceChanged = false;

            // blink/droop/wink close via eyelids over the full eye (see cover below)

            // surprised when the cursor gets close to the eyes (brows up, lids wide)
            float surprise = 0f;
            if (haveCursor)
            {
                float ecx3 = Bounds.X + eyesRect.X + eyesRect.Width / 2f;
                float ecy3 = Bounds.Y + eyesRect.Y + eyesRect.Height / 2f;
                float ddx3 = cursor.X - ecx3, ddy3 = cursor.Y - ecy3;
                float dist3 = (float)Math.Sqrt(ddx3 * ddx3 + ddy3 * ddy3);
                if (dist3 < 170f) surprise = 1f - dist3 / 170f;
            }

            using (var white = new SolidBrush(Color.White))
            using (var black = new SolidBrush(Color.FromArgb(20, 20, 24)))
            using (var outline = new Pen(Color.FromArgb(70, 70, 76), 1f))
            using (var arcPen = new Pen(fore, 3f))
            using (var browPen = new Pen(Color.FromArgb(20, 20, 24), 1.6f))
            using (var browPen2 = new Pen(Color.FromArgb(190, 20, 20, 24), 1.4f))
            using (var lidBrush = new SolidBrush(lidColor))
            using (var lidEdgePen = new Pen(Color.FromArgb(150, fore.R, fore.G, fore.B), 1.2f))
            {
                arcPen.StartCap = LineCap.Round;
                arcPen.EndCap = LineCap.Round;
                for (int i = 0; i < 2; i++)
                {
                    var e = eyes[i];
                    float cx = e.X + d / 2f;
                    float cy = e.Y + d / 2f;
                    // eyelid cover (0 = open .. 1 = shut): blink, sleepy droop
                    // and wink close a lid over the full eye instead of squashing it
                    float cover = (float)(1.0 - blinkScale) * 1.1f;
                    float droopCover = (float)(1.0 - droopScale);
                    if (droopCover > cover) cover = droopCover;
                    if (eyeEmotion == "wink" && i == 1) cover = 0.94f;   // bored wink: right lid shut
                    if (stressed) cover = Math.Min(0.97f, cover + 0.15f);
                    if (cover > 0.97f) cover = 0.97f;
                    if (surprise > 0f) cover *= (1f - 0.55f * surprise);

                    if (sunnyDay)
                    {
                        float lx = e.X - 3, ly = cy - d * 0.30f, lw = d + 6, lh2 = d * 0.60f;
                        using (var shade = new SolidBrush(Color.FromArgb(18, 18, 22)))
                        using (var path = new GraphicsPath())
                        {
                            float rr = lh2 * 0.45f;
                            path.AddArc(lx, ly, rr * 2, rr * 2, 180, 90);
                            path.AddArc(lx + lw - rr * 2, ly, rr * 2, rr * 2, 270, 90);
                            path.AddArc(lx + lw - rr * 2, ly + lh2 - rr * 2, rr * 2, rr * 2, 0, 90);
                            path.AddArc(lx, ly + lh2 - rr * 2, rr * 2, rr * 2, 90, 90);
                            path.CloseFigure();
                            g.FillPath(shade, path);
                        }
                        using (var hl = new Pen(Color.FromArgb(200, 205, 215, 160), 1.6f))
                            g.DrawLine(hl, lx + lw * 0.18f, ly + lh2 * 0.72f, lx + lw * 0.45f, ly + lh2 * 0.30f);
                        continue;   // shades don't blink
                    }

                    if (happy)
                    {
                        float inset = 2.5f;
                        g.DrawArc(arcPen, e.X + inset, e.Y + 1, d - inset * 2, Math.Max(3f, d - 2), 180, 180);   // ^ ^
                        continue;
                    }

                    g.FillEllipse(white, e.X, e.Y, d, d);
                    g.DrawEllipse(outline, e.X, e.Y, d, d);
                    if (cover < 0.82f)
                    {
                        float px = cx + ox[i] - pupilD / 2f;
                        float py = cy + oy[i] - pupilD / 2f;
                        g.FillEllipse(black, px, py, pupilD, pupilD);
                        float hd = Math.Max(1.5f, pupilD * 0.36f) * (excited ? 1.4f : 1f);
                        g.FillEllipse(white, px + pupilD * 0.16f, py + pupilD * 0.10f, hd, hd);
                        float hd2 = Math.Max(1f, hd * 0.45f);
                        g.FillEllipse(white, px + pupilD * 0.58f, py + pupilD * 0.62f, hd2, hd2);   // second glint
                    }
                    if (cover > 0.02f)
                    {
                        float lidH = d * cover;
                        var lidRect = new RectangleF(e.X - 2, e.Y + lidH - d, d + 4, d);
                        using (var eyePath = new GraphicsPath())
                        {
                            eyePath.AddEllipse(e.X, e.Y, d, d);
                            g.SetClip(eyePath);
                            g.FillEllipse(lidBrush, lidRect);
                            g.DrawArc(lidEdgePen, lidRect, 0, 180);   // curved lid edge
                            g.ResetClip();
                        }
                    }
                    if (stressed)
                    {
                        // worried brows: inner ends raised
                        if (i == 0) g.DrawLine(browPen, e.X + 3, e.Y + 4, e.X + d - 3, e.Y + 1.5f);
                        else g.DrawLine(browPen, e.X + 3, e.Y + 1.5f, e.X + d - 3, e.Y + 4);
                    }
                    if (!stressed && surprise > 0.05f && eyeEmotion != "sleepy")
                    {
                        float by = e.Y + 4 - surprise * 4;
                        if (i == 0) g.DrawLine(browPen2, e.X + 3, by + 1.2f, e.X + d - 3, by - 0.8f);
                        else g.DrawLine(browPen2, e.X + 3, by - 0.8f, e.X + d - 3, by + 1.2f);
                    }
                }
                if (sunnyDay)
                {
                    float by = eyesRect.Y + d * 0.5f - d * 0.30f + d * 0.18f;
                    using (var bp = new Pen(Color.FromArgb(18, 18, 22), 2.2f))
                        g.DrawLine(bp, eyes[0].X + d + 2, by, eyes[1].X - 2, by);
                    using (var bp = new Pen(Color.FromArgb(18, 18, 22), 2f))
                    {
                        g.DrawLine(bp, eyesRect.X - 3, by, Math.Max(0, eyesRect.X - 8), by - 1);
                        g.DrawLine(bp, eyes[1].X + d + 3, by, eyes[1].X + d + 8, by - 1);
                    }
                }
                if (eyeEmotion == "sleepy")
                {
                    // Zzz drifting right of the eyes (kept inside the bar height)
                    float zx = eyes[1].X + d + 3;
                    float zy = eyesRect.Y + 1;
                    for (int zi = 0; zi < 3; zi++)
                    {
                        int phase = (eyeZPhase + zi) % 4;   // each Z fades in as it drifts
                        float fsize = 6.5f + zi * 2.5f;
                        int alpha = 70 + phase * 55;
                        if (alpha > 235) alpha = 235;
                        using (var zf = new Font(cfg.FontName, fsize, FontStyle.Bold, GraphicsUnit.Point))
                        using (var zb = new SolidBrush(Color.FromArgb(alpha, fore.R, fore.G, fore.B)))
                            g.DrawString("Z", zf, zb, zx + zi * 6f, zy + (2 - zi) * 1.5f - phase * 0.7f);
                    }
                }
            }
        }

        static string PrecipKindOf(string desc)
        {
            if (string.IsNullOrEmpty(desc)) return "";
            if (desc.StartsWith("OpenMeteo"))
            {
                int code = -1;
                int.TryParse(desc.Substring(9).Trim(), out code);
                if ((code >= 51 && code <= 57) || (code >= 61 && code <= 67) || (code >= 80 && code <= 82) || code >= 95) return "rain";
                if ((code >= 71 && code <= 77) || code == 85 || code == 86) return "snow";
                return "";
            }
            string dl = desc.ToLowerInvariant();
            if (dl.Contains("snow") || dl.Contains("blizzard")) return "snow";
            if (dl.Contains("rain") || dl.Contains("drizzle") || dl.Contains("shower")) return "rain";
            return "";
        }

        static double PrecipHash(int i)
        {
            double x = Math.Sin(i * 127.1 + 311.7) * 43758.5453;
            return x - Math.Floor(x);
        }

        void DrawPrecip(Graphics g, int W, int H)
        {
            bool rain = precipKind == "rain";
            double nowSec = DateTime.Now.Ticks / (double)TimeSpan.TicksPerMillisecond / 1000.0;
            using (var pbrush = new SolidBrush(Color.FromArgb(155, 255, 255, 255)))
            using (var ppen = new Pen(Color.FromArgb(85, 165, 200, 235), 1f))
            {
                int n = rain ? 42 : 26;
                for (int i = 0; i < n; i++)
                {
                    double s1 = PrecipHash(i * 3 + 1), s2 = PrecipHash(i * 3 + 2), s3 = PrecipHash(i * 3 + 3);
                    float speed = rain ? (150f + (float)(s2 * 130)) : (22f + (float)(s2 * 30));
                    float span = H + 14;
                    float y = (float)((nowSec * speed + s3 * 300) % span) - 7;
                    float x = (float)(s1 * (W + 20)) - 10;
                    if (rain) g.DrawLine(ppen, x, y, x - 2f, y + 6f);
                    else
                    {
                        float sx = x + (float)Math.Sin(nowSec * 1.4 + i * 1.7) * 5f;
                        float sz = 1.6f + (float)(s2 * 1.6);
                        g.FillEllipse(pbrush, sx, y, sz, sz);
                    }
                }
            }
        }

        void DrawWeather(Graphics g, Brush brush, Rectangle r)
        {
            int x = r.X, w = r.Width;
            bool hasIcon = iconFontSmall != null && !string.IsNullOrEmpty(weatherIconChar);
            if (hasIcon)
            {
                DrawIconGlyph(g, brush, iconFontSmall, weatherIconChar, new Rectangle(x, 0, 16, r.Height));
                x += 16; w -= 16;
            }
            using (var fmt = new StringFormat(StringFormat.GenericTypographic))
            {
                fmt.FormatFlags = StringFormatFlags.NoWrap;
                fmt.Alignment = hasIcon ? StringAlignment.Near : StringAlignment.Center;
                fmt.LineAlignment = StringAlignment.Center;
                g.DrawString(weatherText, smallFont, brush, new RectangleF(x, 0, w, r.Height), fmt);
            }
        }

        void DrawClipboardFallback(Graphics g, Color fore, Rectangle r)
        {
            float cx = r.X + r.Width / 2f;
            float top = r.Y + 5, bottom = r.Y + r.Height - 4;
            using (var pen = new Pen(fore, 1.4f))
            {
                g.DrawRectangle(pen, cx - 5.5f, top + 1, 11, bottom - top - 1);
                g.DrawRectangle(pen, cx - 3.5f, top - 1, 7, 4);
            }
        }

        void DrawCameraFallback(Graphics g, Color fore, Rectangle r)
        {
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
            using (var pen = new Pen(fore, 1.4f))
            {
                g.DrawRectangle(pen, cx - 7, cy - 4, 14, 10);
                g.DrawLine(pen, cx - 3, cy - 4, cx - 2, cy - 7);
                g.DrawLine(pen, cx + 2, cy - 7, cx + 3, cy - 4);
                using (var path = new GraphicsPath())
                {
                    path.AddEllipse(cx - 3, cy - 3, 6, 6);
                    g.DrawPath(pen, path);
                }
            }
        }

        void PaintLayered(Bitmap bmp, int x, int y)
        {
            IntPtr screenDc = GetDC(IntPtr.Zero);
            IntPtr memDc = CreateCompatibleDC(screenDc);
            IntPtr dib = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                var bmi = new BITMAPINFOHEADER
                {
                    biSize = (uint)Marshal.SizeOf(typeof(BITMAPINFOHEADER)),
                    biWidth = bmp.Width, biHeight = -bmp.Height,
                    biPlanes = 1, biBitCount = 32, biCompression = 0
                };
                IntPtr bits;
                dib = CreateDIBSection(screenDc, ref bmi, 0, out bits, IntPtr.Zero, 0);
                if (dib == IntPtr.Zero) return;
                var data = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height),
                    ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                try
                {
                    for (int row = 0; row < bmp.Height; row++)
                    {
                        IntPtr src = IntPtr.Add(data.Scan0, row * data.Stride);
                        IntPtr dst = IntPtr.Add(bits, row * bmp.Width * 4);
                        CopyMemory(dst, src, (uint)(bmp.Width * 4));
                    }
                }
                finally { bmp.UnlockBits(data); }
                old = SelectObject(memDc, dib);
                var ptDst = new POINT { X = x, Y = y };
                var size = new SIZE { CX = bmp.Width, CY = bmp.Height };
                var ptSrc = new POINT { X = 0, Y = 0 };
                var blend = new BLENDFUNCTION { BlendOp = AC_SRC_OVER, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = AC_SRC_ALPHA };
                UpdateLayeredWindow(Handle, screenDc, ref ptDst, ref size, memDc, ref ptSrc, 0, ref blend, ULW_ALPHA);
            }
            finally
            {
                if (old != IntPtr.Zero) SelectObject(memDc, old);
                if (dib != IntPtr.Zero) DeleteObject(dib);
                DeleteDC(memDc);
                ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        void hasLogoRectFix(int W, int H)
        {
            logoRect = new Rectangle(0, 0, 32, H);
        }

        float MeasureWidth(string s, Font f)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            using (var probe = new Bitmap(1, 1))
            using (var g = Graphics.FromImage(probe))
            using (var fmt = (StringFormat)StringFormat.GenericTypographic.Clone())
            {
                fmt.FormatFlags = StringFormatFlags.NoWrap;
                return g.MeasureString(s, f, new PointF(0, 0), fmt).Width;
            }
        }

        Rectangle? HoverRect()
        {
            switch (hoverShownKey)
            {
                case "logo": return logoRect;
                case "prev": return prevRect;
                case "play": return playRect;
                case "next": return nextRect;
                case "network": return netRect;
                case "bluetooth": return btRect;
                case "weather": return weatherRect;
                case "privacy": return privacyRect;
                case "locks": return lockRect;
                case "eyes": return eyesRect;
                case "clipboard": return clipRect;
                case "cpuram": return cpuRamRect;
                case "screenshot": return screenshotRect;
                case "app": return appRect;
                case "text":
                    if (!hasTextRect) return null;
                    int right = hasArtRect ? artRect.Right : textRect.Right;
                    return new Rectangle(textRect.X, 0, Math.Max(0, right - textRect.X), textRect.Height);
                default: return null;
            }
        }

        string KeyAt(Point p)
        {
            if (logoRect.Contains(p)) return "logo";
            if (hasAppRect && appRect.Contains(p)) return "app";
            if (hasMediaRects)
            {
                if (prevRect.Contains(p)) return "prev";
                if (playRect.Contains(p)) return "play";
                if (nextRect.Contains(p)) return "next";
            }
            if (hasArtRect && artRect.Contains(p)) return "text";
            if (hasTextRect && textRect.Contains(p)) return "text";
            if (hasNetRect && netRect.Contains(p)) return "network";
            if (hasBtRect && btRect.Contains(p)) return "bluetooth";
            if (hasWeatherRect && weatherRect.Contains(p)) return "weather";
            if (hasPrivacyRect && privacyRect.Contains(p)) return "privacy";
            if (hasLockRect && lockRect.Contains(p)) return "locks";
            if (hasEyesRect && eyesRect.Contains(p)) return "eyes";
            if (hasClipRect && clipRect.Contains(p)) return "clipboard";
            if (hasCpuRamRect && cpuRamRect.Contains(p)) return "cpuram";
            if (hasScreenshotRect && screenshotRect.Contains(p)) return "screenshot";
            return "";
        }

        void DrawPrevGlyph(Graphics g, Brush brush, Rectangle r)
        {
            float cy = r.Y + r.Height / 2f;
            float x0 = r.X + 5, x1 = r.X + r.Width - 6;
            DrawTriangle(g, brush, new PointF[] { new PointF(x0 + 7, cy - 6), new PointF(x0 + 7, cy + 6), new PointF(x0, cy) });
            DrawTriangle(g, brush, new PointF[] { new PointF((x0 + x1) / 2 + 4, cy - 6), new PointF((x0 + x1) / 2 + 4, cy + 6), new PointF((x0 + x1) / 2 - 3, cy) });
            g.FillRectangle(brush, x1 - 2, cy - 6, 2.5f, 12);
        }

        void DrawNextGlyph(Graphics g, Brush brush, Rectangle r)
        {
            float cy = r.Y + r.Height / 2f;
            float x0 = r.X + 6, x1 = r.X + r.Width - 5;
            DrawTriangle(g, brush, new PointF[] { new PointF(x0, cy - 6), new PointF(x0, cy + 6), new PointF(x0 + 7, cy) });
            DrawTriangle(g, brush, new PointF[] { new PointF((x0 + x1) / 2 - 4, cy - 6), new PointF((x0 + x1) / 2 - 4, cy + 6), new PointF((x0 + x1) / 2 + 3, cy) });
            g.FillRectangle(brush, x0 - 2, cy - 6, 2.5f, 12);
        }

        void DrawPlayGlyph(Graphics g, Brush brush, Rectangle r)
        {
            float cy = r.Y + r.Height / 2f;
            float cx = r.X + r.Width / 2f;
            DrawTriangle(g, brush, new PointF[] { new PointF(cx - 5, cy - 6), new PointF(cx - 5, cy + 6), new PointF(cx + 7, cy) });
        }

        void DrawPauseGlyph(Graphics g, Brush brush, Rectangle r)
        {
            float cy = r.Y + r.Height / 2f;
            float cx = r.X + r.Width / 2f;
            g.FillRectangle(brush, cx - 6, cy - 6, 4, 12);
            g.FillRectangle(brush, cx + 2, cy - 6, 4, 12);
        }

        void DrawNetwork(Graphics g, Brush brush, Rectangle r)
        {
            if (iconFontSmall != null)
            {
                // Google Material arrow_upward / arrow_downward next to the speed lines
                DrawIconGlyph(g, brush, iconFontSmall, "\uE5D8", new Rectangle(r.X, r.Y, 13, r.Height / 2));
                DrawIconGlyph(g, brush, iconFontSmall, "\uE5DB", new Rectangle(r.X, r.Y + r.Height / 2, 13, r.Height - r.Height / 2));
            }
            else
            {
                float tcy = r.Y + r.Height * 0.25f;
                float bcy = r.Y + r.Height * 0.75f;
                float ax = r.X + 4;
                DrawTriangle(g, brush, new PointF[] { new PointF(ax, tcy + 3), new PointF(ax + 7, tcy + 3), new PointF(ax + 3.5f, tcy - 3) });
                DrawTriangle(g, brush, new PointF[] { new PointF(ax, bcy - 3), new PointF(ax + 7, bcy - 3), new PointF(ax + 3.5f, bcy + 3) });
            }
            using (var fmt = new StringFormat(StringFormat.GenericTypographic))
            {
                fmt.FormatFlags = StringFormatFlags.NoWrap;
                fmt.Alignment = StringAlignment.Near;
                fmt.LineAlignment = StringAlignment.Center;
                g.DrawString(netUpText, smallFont, brush, new RectangleF(r.X + 15, r.Y, r.Width - 17, r.Height / 2f), fmt);
                g.DrawString(netDownText, smallFont, brush, new RectangleF(r.X + 15, r.Y + r.Height / 2f, r.Width - 17, r.Height - r.Height / 2f), fmt);
            }
        }

        void DrawCpuRam(Graphics g, Brush brush, Rectangle r)
        {
            using (var fmt = new StringFormat(StringFormat.GenericTypographic))
            {
                fmt.FormatFlags = StringFormatFlags.NoWrap;
                fmt.Alignment = StringAlignment.Near;
                fmt.LineAlignment = StringAlignment.Center;
                g.DrawString("CPU " + cpuText, smallFont, brush, new RectangleF(r.X + 2, r.Y, r.Width - 4, r.Height / 2f), fmt);
                g.DrawString("RAM " + ramText, smallFont, brush, new RectangleF(r.X + 2, r.Y + r.Height / 2f, r.Width - 4, r.Height - r.Height / 2f), fmt);
            }
        }

        void DrawBluetooth(Graphics g, Color fore, Rectangle r)
        {
            float cx = r.X + r.Width / 2f;
            float top = r.Y + 4, bottom = r.Y + r.Height - 4;
            float mid = (top + bottom) / 2f;
            using (var pen = new Pen(fore, 1.7f))
            {
                pen.LineJoin = LineJoin.Round;
                pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                g.DrawLine(pen, cx, top, cx, bottom);
                g.DrawLine(pen, cx - 5, top + 1, cx, mid - 3);
                g.DrawLine(pen, cx, mid - 3, cx - 5, bottom - 1);
                g.DrawLine(pen, cx - 5, top + 1, cx + 5, mid + 3);
                g.DrawLine(pen, cx + 5, mid + 3, cx - 5, bottom - 1);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            string k = KeyAt(e.Location);
            Cursor = string.IsNullOrEmpty(k) ? Cursors.Default : Cursors.Hand;
            if (k != hoverKey) { hoverKey = k; lastSig = null; }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            Cursor = Cursors.Default;
            if (hoverKey != "") { hoverKey = ""; lastSig = null; }
        }

        // ---------- auto-update (GitHub Releases) ----------

        static int[] VerParts(string v)
        {
            string s = (v ?? "").Trim();
            if (s.StartsWith("v") || s.StartsWith("V")) s = s.Substring(1);
            var parts = s.Split('.');
            var r = new int[3];
            for (int i = 0; i < 3; i++)
            {
                int n = 0;
                if (i < parts.Length)
                {
                    string digits = "";
                    foreach (char ch in parts[i]) { if (char.IsDigit(ch)) digits += ch; else break; }
                    int.TryParse(digits, out n);
                }
                r[i] = n;
            }
            return r;
        }

        static int CompareVer(string a, string b)
        {
            var x = VerParts(a);
            var y = VerParts(b);
            for (int i = 0; i < 3; i++)
                if (x[i] != y[i]) return x[i] > y[i] ? 1 : -1;
            return 0;
        }

        static bool CanWriteNextToExe()
        {
            try
            {
                string probe = Application.ExecutablePath + ".probe";
                using (var fs = File.Create(probe)) { fs.WriteByte(0); }
                File.Delete(probe);
                return true;
            }
            catch { return false; }
        }

        void ShowInfo(string msg)
        {
            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    MessageBox.Show(this, msg, "WinDock", MessageBoxButtons.OK, MessageBoxIcon.Information);
                });
            }
            catch { }
        }

        void BeginUpdateCheck(bool manual)
        {
            if (updateBusy) return;
            string repo = (cfg.UpdateRepo ?? "").Trim();
            if (repo.IndexOf('/') < 1)
            {
                if (manual) ShowInfo("Auto-update is not configured.\n\nAdd this line to settings.ini:\n\n    updaterepo=YOURNAME/WinDock");
                return;
            }
            updateBusy = true;
            var th = new Thread((ThreadStart)delegate { UpdateCheckThread(repo, manual); });
            th.IsBackground = true;
            th.SetApartmentState(ApartmentState.MTA);
            th.Start();
        }

        void UpdateCheckThread(string repo, bool manual)
        {
            try
            {
                try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; } catch { }   // TLS 1.2
                string json = DownloadText("https://api.github.com/repos/" + repo + "/releases/latest");
                if (string.IsNullOrEmpty(json))
                {
                    if (manual) ShowInfo("Could not reach GitHub. Check the connection and that updaterepo is correct.");
                    return;
                }
                string tag = JsonMatch(json, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
                if (string.IsNullOrEmpty(tag))
                {
                    if (manual) ShowInfo("No releases found for " + repo + ".");
                    return;
                }
                if (CompareVer(tag, Program.AppVersion) <= 0)
                {
                    if (manual) ShowInfo("WinDock is up to date (v" + Program.AppVersion + ").");
                    return;
                }
                string url = JsonMatch(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]+\\.exe)\"");
                if (string.IsNullOrEmpty(url))
                {
                    if (manual) ShowInfo("Release " + tag + " has no WinDock.exe attached. Attach the exe to the release.");
                    MediaWatcher.Log("update: release " + tag + " has no exe asset");
                    return;
                }
                if (!CanWriteNextToExe())
                {
                    if (manual) ShowInfo("Cannot update: the WinDock folder is not writable.\nMove WinDock to a folder you own (e.g. C:\\WinDock).");
                    MediaWatcher.Log("update: install folder is not writable, skipped");
                    return;
                }

                string tempDir = Path.Combine(Path.GetTempPath(), "WinDockUpdate");
                Directory.CreateDirectory(tempDir);
                string newExe = Path.Combine(tempDir, "WinDock.exe");
                string self = Application.ExecutablePath;
                try
                {
                    if (File.Exists(newExe)) File.Delete(newExe);
                    using (var wc = new WebClient())
                    {
                        wc.Headers[HttpRequestHeader.UserAgent] = "WinDock/" + Program.AppVersion;
                        wc.DownloadFile(url, newExe);
                    }
                }
                catch (Exception ex)
                {
                    MediaWatcher.Log("update download failed: " + ex.Message);
                    if (manual) ShowInfo("Download failed: " + ex.Message);
                    return;
                }
                if (!File.Exists(newExe) || new FileInfo(newExe).Length < 20000)
                {
                    MediaWatcher.Log("update: downloaded file looks invalid");
                    if (manual) ShowInfo("The downloaded update looks invalid. Try again later.");
                    return;
                }

                // A tiny cmd script waits for this process to exit, swaps the exe
                // and relaunches it. The app is portable, so this never needs admin.
                string script = Path.Combine(tempDir, "update.cmd");
                string exeName = Path.GetFileName(self);
                string batch =
                    "@echo off\r\n" +
                    "timeout /t 2 /nobreak >nul\r\n" +
                    "taskkill /f /im " + exeName + " >nul 2>&1\r\n" +
                    "timeout /t 1 /nobreak >nul\r\n" +
                    "for /l %%i in (1,1,20) do (\r\n" +
                    "  copy /y \"" + newExe + "\" \"" + self + "\" >nul 2>&1 && goto done\r\n" +
                    "  timeout /t 1 /nobreak >nul\r\n" +
                    ")\r\n" +
                    ":done\r\n" +
                    "start \"\" \"" + self + "\"\r\n" +
                    "timeout /t 3 /nobreak >nul\r\n" +
                    "del \"" + newExe + "\" >nul 2>&1\r\n" +
                    "(goto) 2>nul & del \"%~f0\"\r\n";
                File.WriteAllText(script, batch, Encoding.Default);

                MediaWatcher.Log("update: installing " + tag + " (from v" + Program.AppVersion + ")");
                var psi = new ProcessStartInfo("cmd.exe", "/c \"" + script + "\"");
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.WorkingDirectory = tempDir;
                Process.Start(psi);

                try { BeginInvoke((MethodInvoker)delegate { UserExit = true; Close(); }); } catch { }
            }
            catch (Exception ex)
            {
                MediaWatcher.Log("update check failed: " + ex.Message);
                if (manual) ShowInfo("Update check failed: " + ex.Message);
            }
            finally { updateBusy = false; }
        }

        static void PressLockKeys()
        {
            try
            {
                if ((GetKeyState(0x14) & 1) != 0) { keybd_event(0x14, 0, 0, UIntPtr.Zero); keybd_event(0x14, 0, 2, UIntPtr.Zero); }
                else if ((GetKeyState(0x90) & 1) != 0) { keybd_event(0x90, 0, 0, UIntPtr.Zero); keybd_event(0x90, 0, 2, UIntPtr.Zero); }
            }
            catch { }
        }

        static void OpenUri(string uri)
        {
            try { Process.Start(uri); } catch { }
        }

        static void RunExe(string file, string args)
        {
            try { Process.Start(file, args); } catch { }
        }

        static ToolStripMenuItem MenuCmd(string text, Action action)
        {
            var mi = new ToolStripMenuItem(text);
            mi.Click += delegate { try { action(); } catch { } };
            return mi;
        }

        class MenuRenderer : ToolStripProfessionalRenderer
        {
            readonly Color back, sel;
            public MenuRenderer(ProfessionalColorTable colors, Color backColor, Color selColor) : base(colors)
            {
                back = backColor; sel = selColor;
            }
            protected override void OnRenderItemBackground(ToolStripItemRenderEventArgs e)
            {
                using (var brush = new SolidBrush(e.Item.Selected ? sel : back))
                    e.Graphics.FillRectangle(brush, e.Item.Bounds);
            }
        }

        class MenuColors : ProfessionalColorTable
        {
            readonly Color back, sel, border, sep;
            public MenuColors(Color backColor, Color selColor, Color borderColor, Color sepColor)
            {
                back = backColor; sel = selColor; border = borderColor; sep = sepColor;
            }
            public override Color MenuStripGradientBegin { get { return back; } }
            public override Color MenuStripGradientEnd { get { return back; } }
            public override Color MenuItemSelected { get { return sel; } }
            public override Color MenuItemSelectedGradientBegin { get { return sel; } }
            public override Color MenuItemSelectedGradientEnd { get { return sel; } }
            public override Color MenuItemBorder { get { return border; } }
            public override Color MenuBorder { get { return border; } }
            public override Color SeparatorDark { get { return sep; } }
            public override Color SeparatorLight { get { return sep; } }
            public override Color ImageMarginGradientBegin { get { return back; } }
            public override Color ImageMarginGradientMiddle { get { return back; } }
            public override Color ImageMarginGradientEnd { get { return back; } }
            public override Color MenuItemPressedGradientBegin { get { return sel; } }
            public override Color MenuItemPressedGradientMiddle { get { return sel; } }
            public override Color MenuItemPressedGradientEnd { get { return sel; } }
        }

        void TrimClipHistory()
        {
            while (clipHistory.Count > 25)
                clipHistory.RemoveAt(clipHistory.Count - 1);
        }

        void PushClipText(string s)
        {
            for (int i = clipHistory.Count - 1; i >= 0; i--)
                if (clipHistory[i].Text == s) clipHistory.RemoveAt(i);
            clipHistory.Insert(0, new ClipItem { Text = s, Time = DateTime.Now });
            TrimClipHistory();
        }

        void PollClipboard()
        {
            // Text only: copied images are intentionally not recorded or shown.
            try
            {
                if (Clipboard.ContainsText())
                {
                    string s = Clipboard.GetText();
                    if (!string.IsNullOrEmpty(s))
                    {
                        string sig = "T:" + s.Length + ":" + s.GetHashCode();
                        if (sig != lastClipSig) { lastClipSig = sig; PushClipText(s); }
                    }
                }
            }
            catch { }
        }

        void CopyClipItem(ClipItem ci)
        {
            try { if (ci.Text != null) Clipboard.SetText(ci.Text); }
            catch { }
        }

        void ClearClipHistory()
        {
            clipHistory.Clear();
            lastClipSig = null;
        }

        static string ClipPreview(ClipItem ci)
        {
            string s = (ci.Text ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
            if (s.Length > 72) s = s.Substring(0, 72) + "...";
            return s;
        }

        void ShowClipboardPanel()
        {
            var cms = new ContextMenuStrip();
            cms.Font = new Font(cfg.FontName, 10, FontStyle.Regular, GraphicsUnit.Point);
            var menuBack = dark ? Color.FromArgb(38, 38, 42) : Color.FromArgb(245, 245, 247);
            var menuSel = dark ? Color.FromArgb(72, 72, 80) : Color.FromArgb(214, 224, 245);
            var menuFore = dark ? Color.FromArgb(240, 240, 243) : Color.FromArgb(24, 24, 28);
            var menuSep = dark ? Color.FromArgb(84, 84, 90) : Color.FromArgb(200, 200, 204);
            var menuBorder = dark ? Color.FromArgb(90, 90, 96) : Color.FromArgb(170, 170, 176);
            cms.BackColor = menuBack;
            cms.ShowImageMargin = false;
            cms.Renderer = new MenuRenderer(new MenuColors(menuBack, menuSel, menuBorder, menuSep), menuBack, menuSel);

            int menuW = 180;
            if (clipHistory.Count == 0)
            {
                var none = new ToolStripMenuItem("(no clipboard history yet)");
                none.Enabled = false;
                none.ForeColor = menuFore;
                cms.Items.Add(none);
                menuW = Math.Max(menuW, TextRenderer.MeasureText(none.Text, cms.Font).Width + 28);
            }
            else
            {
                foreach (var ci in clipHistory)
                {
                    var item = ci;
                    string label = item.Time.ToString("HH:mm") + "  " + ClipPreview(item);
                    menuW = Math.Max(menuW, TextRenderer.MeasureText(label, cms.Font).Width + 28);
                    cms.Items.Add(MenuCmd(label, delegate { CopyClipItem(item); }));
                }
            }
            cms.Items.Add(new ToolStripSeparator());
            cms.Items.Add(MenuCmd("Clear history", delegate { ClearClipHistory(); }));

            foreach (ToolStripItem item in cms.Items) item.ForeColor = menuFore;

            int left = Math.Max(0, Bounds.Width - menuW - 10);
            ShowPopup(cms, new Point(left, clipRect.Bottom));
        }

        void ShowHungryPopup()
        {
            var cms = new ContextMenuStrip();
            cms.Font = new Font(cfg.FontName, 10, FontStyle.Regular, GraphicsUnit.Point);
            var menuBack = dark ? Color.FromArgb(38, 38, 42) : Color.FromArgb(245, 245, 247);
            var menuSel = dark ? Color.FromArgb(72, 72, 80) : Color.FromArgb(214, 224, 245);
            var menuFore = dark ? Color.FromArgb(240, 240, 243) : Color.FromArgb(24, 24, 28);
            var menuSep = dark ? Color.FromArgb(84, 84, 90) : Color.FromArgb(200, 200, 204);
            var menuBorder = dark ? Color.FromArgb(90, 90, 96) : Color.FromArgb(170, 170, 176);
            cms.BackColor = menuBack;
            cms.ShowImageMargin = false;
            cms.Renderer = new MenuRenderer(new MenuColors(menuBack, menuSel, menuBorder, menuSep), menuBack, menuSel);

            List<ProcSample> nowList, prevList;
            DateTime tNow, tPrev;
            lock (procLock) { nowList = procNow; prevList = procPrev; tNow = procNowTime; tPrev = procPrevTime; }

            int menuW = 210;
            Action<string, bool> addLine = delegate(string s, bool bold)
            {
                var li = new ToolStripMenuItem(s);
                li.Enabled = false;
                if (bold) li.Font = new Font(cms.Font, FontStyle.Bold);
                cms.Items.Add(li);
                menuW = Math.Max(menuW, TextRenderer.MeasureText(s, cms.Font).Width + 28);
            };

            if (nowList == null || nowList.Count == 0)
            {
                addLine("Collecting stats - try again in a few seconds", false);
            }
            else
            {
                var prevByPid = new Dictionary<int, ProcSample>();
                if (prevList != null) foreach (var p in prevList) prevByPid[p.Pid] = p;
                double elapsed = (tNow - tPrev).TotalSeconds;
                int cores = Math.Max(1, Environment.ProcessorCount);
                var cpuVal = new Dictionary<int, double>();
                foreach (var pr in nowList)
                {
                    double v = 0;
                    ProcSample pv;
                    if (elapsed > 0.1 && prevByPid.TryGetValue(pr.Pid, out pv))
                        v = (pr.CpuTicks - pv.CpuTicks) / (double)TimeSpan.TicksPerSecond / elapsed * 100.0 / cores;
                    if (v < 0) v = 0;
                    cpuVal[pr.Pid] = v;
                }
                // aggregate by process name (Chrome etc. run many processes)
                var agg = new Dictionary<string, ProcSample>();
                var aggCpu = new Dictionary<string, double>();
                foreach (var pr in nowList)
                {
                    ProcSample a;
                    if (!agg.TryGetValue(pr.Name, out a))
                    {
                        a = new ProcSample { Pid = pr.Pid, Name = pr.Name };
                        agg[pr.Name] = a;
                        aggCpu[pr.Name] = 0;
                    }
                    a.Mem += pr.Mem;
                    aggCpu[pr.Name] += cpuVal[pr.Pid];
                }
                var aggList = new List<ProcSample>(agg.Values);
                var byCpu = new List<ProcSample>(aggList);
                byCpu.Sort(delegate(ProcSample x, ProcSample y) { return aggCpu[y.Name].CompareTo(aggCpu[x.Name]); });
                var byMem = new List<ProcSample>(aggList);
                byMem.Sort(delegate(ProcSample x, ProcSample y) { return y.Mem.CompareTo(x.Mem); });

                addLine("Top CPU", true);
                for (int i = 0; i < Math.Min(5, byCpu.Count); i++)
                {
                    var pr = byCpu[i];
                    double v = aggCpu[pr.Name];
                    string vs = v >= 10 ? ((int)Math.Round(v)).ToString() + "%" : v.ToString("0.0") + "%";
                    addLine(DisplayNameForProcess(pr.Pid, pr.Name) + "   " + vs, false);
                }
                cms.Items.Add(new ToolStripSeparator());
                addLine("Top memory", true);
                for (int i = 0; i < Math.Min(5, byMem.Count); i++)
                {
                    var pr = byMem[i];
                    double mb = pr.Mem / 1048576.0;
                    string ms = mb >= 1024 ? (mb / 1024.0).ToString("0.0") + " GB" : ((int)Math.Round(mb)).ToString() + " MB";
                    addLine(DisplayNameForProcess(pr.Pid, pr.Name) + "   " + ms, false);
                }
            }
            cms.Items.Add(new ToolStripSeparator());
            cms.Items.Add(MenuCmd("Open Task Manager", delegate { RunExe("taskmgr.exe", ""); }));

            foreach (ToolStripItem item in cms.Items) item.ForeColor = menuFore;

            int left = Math.Max(0, Bounds.Width - menuW - 10);
            ShowPopup(cms, new Point(left, cpuRamRect.Bottom));
        }

        void ShowForecastPopup()
        {
            var cms = new ContextMenuStrip();
            cms.Font = new Font(cfg.FontName, 10, FontStyle.Regular, GraphicsUnit.Point);
            var menuBack = dark ? Color.FromArgb(38, 38, 42) : Color.FromArgb(245, 245, 247);
            var menuSel = dark ? Color.FromArgb(72, 72, 80) : Color.FromArgb(214, 224, 245);
            var menuFore = dark ? Color.FromArgb(240, 240, 243) : Color.FromArgb(24, 24, 28);
            var menuSep = dark ? Color.FromArgb(84, 84, 90) : Color.FromArgb(200, 200, 204);
            var menuBorder = dark ? Color.FromArgb(90, 90, 96) : Color.FromArgb(170, 170, 176);
            cms.BackColor = menuBack;
            cms.ShowImageMargin = false;
            cms.Renderer = new MenuRenderer(new MenuColors(menuBack, menuSel, menuBorder, menuSep), menuBack, menuSel);

            int menuW = 200;
            if (forecastLines.Count == 0)
            {
                var li = new ToolStripMenuItem("Loading forecast...");
                li.Enabled = false;
                cms.Items.Add(li);
            }
            else
            {
                for (int i = 0; i < forecastLines.Count; i++)
                {
                    var li = new ToolStripMenuItem(forecastLines[i]);
                    li.Enabled = false;
                    if (i == 0) li.Font = new Font(cms.Font, FontStyle.Bold);
                    cms.Items.Add(li);
                    menuW = Math.Max(menuW, TextRenderer.MeasureText(forecastLines[i], cms.Font).Width + 28);
                }
            }
            cms.Items.Add(new ToolStripSeparator());
            cms.Items.Add(MenuCmd("Refresh", delegate { nextForecastFetch = DateTime.MinValue; nextWeatherFetch = DateTime.MinValue; }));
            cms.Items.Add(MenuCmd("Open in browser", delegate { OpenUri("https://www.google.com/search?q=weather+" + Uri.EscapeDataString((cfg.WeatherLocation ?? "").Trim())); }));

            foreach (ToolStripItem item in cms.Items) item.ForeColor = menuFore;

            int left = Math.Max(0, Bounds.Width - menuW - 10);
            ShowPopup(cms, new Point(left, weatherRect.Bottom));
        }

        void LaunchSnipTool()
        {
            try { Process.Start("ms-screenclip:"); return; } catch { }
            RunExe("snippingtool.exe", "");
        }

        void ShowAppMenu()
        {
            int pid = fgPid;
            string name = appName;
            string path = fgProcPath;
            if (pid == 0 && string.IsNullOrEmpty(name)) return;

            var cms = new ContextMenuStrip();
            cms.Font = new Font(cfg.FontName, 10, FontStyle.Regular, GraphicsUnit.Point);
            var menuBack = dark ? Color.FromArgb(38, 38, 42) : Color.FromArgb(245, 245, 247);
            var menuSel = dark ? Color.FromArgb(72, 72, 80) : Color.FromArgb(214, 224, 245);
            var menuFore = dark ? Color.FromArgb(240, 240, 243) : Color.FromArgb(24, 24, 28);
            var menuSep = dark ? Color.FromArgb(84, 84, 90) : Color.FromArgb(200, 200, 204);
            var menuBorder = dark ? Color.FromArgb(90, 90, 96) : Color.FromArgb(170, 170, 176);
            cms.BackColor = menuBack;
            cms.ShowImageMargin = false;
            cms.Renderer = new MenuRenderer(new MenuColors(menuBack, menuSel, menuBorder, menuSep), menuBack, menuSel);

            var head = new ToolStripMenuItem(string.IsNullOrEmpty(name) ? "App" : name);
            head.Enabled = false;
            head.Font = new Font(cfg.FontName, 10, FontStyle.Bold, GraphicsUnit.Point);
            cms.Items.Add(head);
            cms.Items.Add(new ToolStripSeparator());

            var miAbout = MenuCmd("About", delegate
            {
                if (!string.IsNullOrEmpty(path)) ShellExecute(Handle, "properties", path, null, null, 1);
            });
            miAbout.Enabled = !string.IsNullOrEmpty(path);
            cms.Items.Add(miAbout);

            var miLoc = MenuCmd("Open File Location", delegate
            {
                if (!string.IsNullOrEmpty(path)) RunExe("explorer.exe", "/select,\"" + path + "\"");
            });
            miLoc.Enabled = !string.IsNullOrEmpty(path);
            cms.Items.Add(miLoc);

            cms.Items.Add(new ToolStripSeparator());
            cms.Items.Add(MenuCmd("Quit", delegate
            {
                try { using (var p = Process.GetProcessById(pid)) p.CloseMainWindow(); } catch { }
            }));
            cms.Items.Add(MenuCmd("Force Quit", delegate
            {
                try
                {
                    if (MessageBox.Show("Force quit " + name + "?", "WinDock", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                    {
                        using (var p = Process.GetProcessById(pid)) p.Kill();
                    }
                }
                catch { }
            }));

            foreach (ToolStripItem item in cms.Items) item.ForeColor = menuFore;

            ShowPopup(cms, new Point(appRect.Left, appRect.Bottom));
        }

        void ShowLogoMenu()
        {
            var cms = new ContextMenuStrip();
            cms.Font = new Font(cfg.FontName, 10, FontStyle.Regular, GraphicsUnit.Point);
            // Match the bar's theme. MenuRenderer paints the normal item background
            // because ProfessionalColorTable cannot customize it on .NET Framework.
            var menuBack = dark ? Color.FromArgb(38, 38, 42) : Color.FromArgb(245, 245, 247);
            var menuSel = dark ? Color.FromArgb(72, 72, 80) : Color.FromArgb(214, 224, 245);
            var menuFore = dark ? Color.FromArgb(240, 240, 243) : Color.FromArgb(24, 24, 28);
            var menuSep = dark ? Color.FromArgb(84, 84, 90) : Color.FromArgb(200, 200, 204);
            var menuBorder = dark ? Color.FromArgb(90, 90, 96) : Color.FromArgb(170, 170, 176);
            cms.BackColor = menuBack;
            cms.ShowImageMargin = false;
            cms.Renderer = new MenuRenderer(new MenuColors(menuBack, menuSel, menuBorder, menuSep), menuBack, menuSel);

            // System / power options (mirrors the classic logo menu)
            cms.Items.Add(MenuCmd("About This PC", delegate { OpenUri("ms-settings:about"); }));
            cms.Items.Add(MenuCmd("System Settings", delegate { OpenUri("ms-settings:"); }));
            cms.Items.Add(MenuCmd("App Store", delegate { RunExe("explorer.exe", "ms-windows-store:"); }));

            cms.Items.Add(new ToolStripSeparator());
            cms.Items.Add(MenuCmd("Task Manager", delegate { RunExe("taskmgr.exe", ""); }));

            cms.Items.Add(new ToolStripSeparator());
            cms.Items.Add(MenuCmd("Hibernate", delegate { RunExe("shutdown.exe", "/h"); }));
            cms.Items.Add(MenuCmd("Sleep", delegate { RunExe("rundll32.exe", "powrprof.dll,SetSuspendState 0,1,0"); }));
            cms.Items.Add(MenuCmd("Restart", delegate { RunExe("shutdown.exe", "/r /t 0"); }));
            cms.Items.Add(MenuCmd("Shut Down", delegate { RunExe("shutdown.exe", "/s /t 0"); }));

            cms.Items.Add(new ToolStripSeparator());
            cms.Items.Add(MenuCmd("Lock", delegate { RunExe("rundll32.exe", "user32.dll,LockWorkStation"); }));
            cms.Items.Add(MenuCmd("Log out", delegate { RunExe("shutdown.exe", "/l"); }));

            // This bar's own options
            cms.Items.Add(new ToolStripSeparator());
            cms.Items.Add(MenuCmd("WinDock Settings", delegate
            {
                RunExe("notepad.exe", "\"" + Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.ini") + "\"");
            }));
            cms.Items.Add(MenuCmd("Check for Updates", delegate { BeginUpdateCheck(true); }));
            cms.Items.Add(MenuCmd("Restart Bar", delegate { Close(); }));
            cms.Items.Add(MenuCmd("Exit Bar", delegate { UserExit = true; Close(); }));

            foreach (ToolStripItem item in cms.Items) item.ForeColor = menuFore;

            var pt = new Point(logoRect.Left, logoRect.Bottom);
            ShowPopup(cms, pt);
        }

        void InstallMouseHook()
        {
            if (mouseHook != IntPtr.Zero) return;
            mouseHookProc = MouseHookCallback;
            mouseHook = SetWindowsHookEx(14, mouseHookProc, GetModuleHandle(null), 0);   // WH_MOUSE_LL
        }

        void RemoveMouseHook()
        {
            if (mouseHook != IntPtr.Zero) { UnhookWindowsHookEx(mouseHook); mouseHook = IntPtr.Zero; }
        }

        IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                // button-down (left 0x0201 / right 0x0204) outside the open menu?
                if (nCode >= 0 && openMenu != null && (wParam == (IntPtr)0x0201 || wParam == (IntPtr)0x0204))
                {
                    var s = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(MSLLHOOKSTRUCT));
                    var b = openMenu.Bounds;
                    if (!b.IsEmpty && !b.Contains(s.pt.X, s.pt.Y))
                    {
                        var m = openMenu;   // close only this menu, even if another opens right after
                        BeginInvoke((MethodInvoker)delegate
                        {
                            try { m.Close(); } catch { }
                            if (openMenu == m) openMenu = null;
                        });
                    }
                }
            }
            catch { }
            return CallNextHookEx(mouseHook, nCode, wParam, lParam);
        }

        void ShowPopup(ContextMenuStrip cms, Point clientPt)
        {
            openMenu = cms;
            cms.Closed += delegate { if (openMenu == cms) openMenu = null; };
            cms.Show(this, clientPt);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            clickBlinkPending = true;   // eyes blink on any click on the bar
            string k = KeyAt(e.Location);
            if (k == "logo") { ShowLogoMenu(); return; }
            if (k == "app") { ShowAppMenu(); return; }
            if (k == "cpuram") { ShowHungryPopup(); return; }
            if (k == "eyes") { clickBlinkPending = true; widenUntilTicks = DateTime.Now.AddSeconds(1.2).Ticks; return; }   // poke: blink + brief widen
            if (k == "locks") { PressLockKeys(); return; }
            if (k == "screenshot") { LaunchSnipTool(); return; }
            if (k == "network") { OpenUri("ms-settings:network-status"); return; }
            if (k == "bluetooth") { OpenUri("ms-settings:bluetooth"); return; }
            if (k == "clipboard") { ShowClipboardPanel(); return; }
            if (k == "weather")
            {
                ShowForecastPopup();
                return;
            }
            if (k == "privacy") { OpenUri("ms-settings:sound"); return; }

            var t = shown != null ? shown : latest;
            if (k == "prev" || k == "play" || k == "next")
            {
                if (t == null || demo != null) return;
                var trackCopy = t;
                string what = k;
                var th = new Thread((ThreadStart)delegate
                {
                    try
                    {
                        lock (mediaLock)
                        {
                            if (what == "play") watcher.Toggle(trackCopy);
                            else watcher.Skip(trackCopy, what == "next");
                        }
                    }
                    catch { }
                });
                th.IsBackground = true;
                th.SetApartmentState(ApartmentState.MTA);
                th.Start();
                return;
            }
            if (k == "text")
            {
                if (t == null) return;
                string app = t.App, title = t.Title, artist = t.Artist;
                var th = new Thread((ThreadStart)delegate { ActivateSource(app, title, artist); });
                th.IsBackground = true;
                th.SetApartmentState(ApartmentState.STA);
                th.Start();
            }
        }

        static void ActivateSource(string app, string title, string artist)
        {
            try
            {
                var wins = AllWindows();
                var cand = new List<WinInfo>();
                foreach (var w in wins)
                    if (ProcessMatches(app, w)) cand.Add(w);

                AutomationElement bestTab = null;
                WinInfo bestTabWin = null;
                int bestTabScore = 0;
                foreach (var w in cand)
                {
                    if (!IsBrowser(w)) continue;
                    AutomationElement el;
                    int sc;
                    if (FindBestTab(w.Hwnd, title, artist, out el, out sc) && el != null && sc > bestTabScore)
                    {
                        bestTab = el;
                        bestTabWin = w;
                        bestTabScore = sc;
                    }
                }

                if (bestTab != null && bestTabWin != null && bestTabScore >= 70)
                {
                    SelectTab(bestTab);
                    ForegroundWindow(bestTabWin.Hwnd);
                    return;
                }

                WinInfo bestWin = null;
                int bestScore = -1;
                foreach (var w in cand)
                {
                    int sc = TitleScore(w.Title, title, artist);
                    if (sc > bestScore) { bestScore = sc; bestWin = w; }
                }

                if (bestWin != null && bestScore >= 60)
                {
                    ForegroundWindow(bestWin.Hwnd);
                    return;
                }

                if (cand.Count > 0)
                {
                    WinInfo pick = null;
                    int pickArea = -1;
                    foreach (var w in cand)
                    {
                        if (w.Title.IndexOf("picture in picture", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        int area = w.Rect.Width * w.Rect.Height;
                        if (area > pickArea) { pickArea = area; pick = w; }
                    }
                    if (pick != null && ForegroundWindow(pick.Hwnd)) return;
                }

                // fallback: the reported app id did not identify a process,
                // so look for the exact tab/window title anywhere.
                bestTab = null;
                bestTabWin = null;
                bestTabScore = 0;
                foreach (var w in wins)
                {
                    if (!IsBrowser(w)) continue;
                    AutomationElement el;
                    int sc;
                    if (FindBestTab(w.Hwnd, title, artist, out el, out sc) && el != null && sc > bestTabScore)
                    {
                        bestTab = el;
                        bestTabWin = w;
                        bestTabScore = sc;
                    }
                }

                if (bestTab != null && bestTabWin != null && bestTabScore >= 70)
                {
                    SelectTab(bestTab);
                    ForegroundWindow(bestTabWin.Hwnd);
                    return;
                }

                bestWin = null;
                bestScore = -1;
                foreach (var w in wins)
                {
                    int sc = TitleScore(w.Title, title, artist);
                    if (sc > bestScore) { bestScore = sc; bestWin = w; }
                }

                if (bestWin != null && bestScore >= 80)
                {
                    ForegroundWindow(bestWin.Hwnd);
                    return;
                }

                MediaWatcher.Log("activate failed app=" + (app ?? "") + " title=" + (title ?? ""));
            }
            catch (Exception ex)
            {
                MediaWatcher.Log("activate: " + ex.Message);
            }
        }

        static List<WinInfo> AllWindows()
        {
            var list = new List<WinInfo>();
            var cache = new Dictionary<int, string[]>();
            int self = Process.GetCurrentProcess().Id;

            EnumWindows((h, l) =>
            {
                try
                {
                    uint pid;
                    GetWindowThreadProcessId(h, out pid);
                    if (pid == 0 || pid == (uint)self) return true;

                    var cls = new StringBuilder(256);
                    GetClassNameW(h, cls, 256);
                    string cn = cls.ToString();
                    if (cn == "MyFinderApp") return true;

                    RECT r;
                    if (!GetWindowRect(h, out r)) return true;
                    int w = r.Right - r.Left;
                    int hh = r.Bottom - r.Top;
                    if (w < 250 || hh < 150) return true;

                    bool vis = IsWindowVisible(h);
                    bool ico = IsIconic(h);
                    if (!vis && !ico) return true;

                    string[] pi;
                    if (!cache.TryGetValue((int)pid, out pi))
                    {
                        pi = new string[] { "", "" };
                        try
                        {
                            using (var p = Process.GetProcessById((int)pid))
                            {
                                pi[0] = p.ProcessName ?? "";
                                try { pi[1] = p.MainModule != null ? p.MainModule.FileName : ""; }
                                catch { }
                            }
                        }
                        catch { }
                        cache[(int)pid] = pi;
                    }

                    var tb = new StringBuilder(1024);
                    GetWindowTextW(h, tb, 1024);

                    var wi = new WinInfo();
                    wi.Hwnd = h;
                    wi.Pid = (int)pid;
                    wi.Title = tb.ToString();
                    wi.ClassName = cn;
                    wi.ProcessName = pi[0];
                    wi.ProcessPath = pi[1];
                    wi.Rect = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
                    wi.Visible = vis;
                    wi.Iconic = ico;
                    list.Add(wi);
                }
                catch { }
                return true;
            }, IntPtr.Zero);

            return list;
        }

        static bool ProcessMatches(string app, WinInfo w)
        {
            string a = (app ?? "").ToLowerInvariant();
            string n = (w.ProcessName ?? "").ToLowerInvariant();
            string p = (w.ProcessPath ?? "").ToLowerInvariant();
            if (a.Length == 0 || n.Length == 0) return false;

            if (p.Length > 0 && a == p) return true;

            string pf = Path.GetFileName(p);
            string pfn = Path.GetFileNameWithoutExtension(p);
            if (pf.Length > 0 && a == pf) return true;
            if (pfn.Length > 0 && a.Contains(pfn)) return true;
            if (a.Contains(n)) return true;

            char[] seps = new[] { '.', '_', '!', ' ', '-', '\\', '/', ':', ';', ',' };
            foreach (var token in a.Split(seps))
            {
                if (token.Length < 3) continue;
                if (token == n) return true;
                if (token.Length >= 4 && n.Contains(token)) return true;
                if (token.Contains(n)) return true;
            }

            if ((a.Contains("mediaplayer") || a.Contains("groove")) && n == "applicationframehost") return true;
            if (a.Contains("chrome") && n == "chrome") return true;
            if ((a.Contains("msedge") || a.Contains("microsoftedge")) && n == "msedge") return true;
            if (a.Contains("brave") && n == "brave") return true;
            if (a.Contains("firefox") && n == "firefox") return true;
            if (a.Contains("spotify") && n.Contains("spotify")) return true;
            if (a.Contains("youtube") && (n.Contains("chrome") || n.Contains("youtube"))) return true;

            return false;
        }

        static bool IsBrowser(WinInfo w)
        {
            string n = (w.ProcessName ?? "").ToLowerInvariant();
            string c = w.ClassName ?? "";
            return n == "chrome" || n == "msedge" || n == "brave" || n == "opera" ||
                   n == "vivaldi" || n == "firefox" || n == "zen" ||
                   c.IndexOf("Chrome_WidgetWin", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   c.IndexOf("MozillaWindowClass", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static bool FindBestTab(IntPtr hwnd, string title, string artist, out AutomationElement best, out int bestScore)
        {
            best = null;
            bestScore = 0;

            try
            {
                var root = AutomationElement.FromHandle(hwnd);
                if (root == null) return false;

                var cond = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem);
                var tabs = root.FindAll(TreeScope.Descendants, cond);
                if (tabs == null || tabs.Count == 0) return false;

                foreach (AutomationElement tab in tabs)
                {
                    string name = "";
                    try { name = tab.Current.Name ?? ""; } catch { continue; }
                    int sc = TitleScore(name, title, artist);
                    if (sc > bestScore) { bestScore = sc; best = tab; }
                }

                return best != null;
            }
            catch { return false; }
        }

        static void SelectTab(AutomationElement tab)
        {
            try
            {
                object patObj;
                if (tab.TryGetCurrentPattern(SelectionItemPattern.Pattern, out patObj))
                {
                    var pat = patObj as SelectionItemPattern;
                    if (pat != null && !pat.Current.IsSelected) pat.Select();
                }
            }
            catch (Exception ex) { MediaWatcher.Log("select tab: " + ex.Message); }
        }

        static bool ForegroundWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return false;

            try
            {
                if (IsIconic(hwnd)) ShowWindow(hwnd, 9);       // SW_RESTORE
                else if (!IsWindowVisible(hwnd)) ShowWindow(hwnd, 5);  // SW_SHOW

                IntPtr fg = GetForegroundWindow();
                uint fgTid = 0;
                if (fg != IntPtr.Zero)
                {
                    uint fgPid;
                    fgTid = GetWindowThreadProcessId(fg, out fgPid);
                }
                uint curTid = GetCurrentThreadId();
                bool attached = false;

                try
                {
                    if (fgTid != 0 && fgTid != curTid)
                        attached = AttachThreadInput(curTid, fgTid, true);

                    keybd_event(0x12, 0, 0, UIntPtr.Zero);   // Alt down
                    Thread.Sleep(20);
                    keybd_event(0x12, 0, 2, UIntPtr.Zero);   // Alt up
                    Thread.Sleep(20);

                    BringWindowToTop(hwnd);
                    if (SetForegroundWindow(hwnd)) return true;
                    Thread.Sleep(60);
                    return SetForegroundWindow(hwnd);
                }
                finally
                {
                    if (attached) AttachThreadInput(curTid, fgTid, false);
                }
            }
            catch (Exception ex)
            {
                MediaWatcher.Log("foreground: " + ex.Message);
                return false;
            }
        }

        static string Norm(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder();
            bool lastSpace = true;

            foreach (char ch in s.ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(ch))
                {
                    sb.Append(ch);
                    lastSpace = false;
                }
                else if (!lastSpace)
                {
                    sb.Append(' ');
                    lastSpace = true;
                }
            }
            return sb.ToString().Trim();
        }

        static int TitleScore(string candidate, string title, string artist)
        {
            string c = Norm(candidate);
            string t = Norm(title);
            string a = Norm(artist);
            if (c.Length == 0) return 0;

            int score = 0;
            if (t.Length > 2 && c.Contains(t)) score = 100;
            else if (c.Length > 2 && t.Contains(c)) score = 80;
            else
            {
                var cw = new HashSet<string>(c.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
                var tw = new HashSet<string>(t.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
                int hit = 0;
                foreach (var word in tw)
                    if (cw.Contains(word)) hit++;
                if (tw.Count > 0) score = 70 * hit / tw.Count;
            }

            if (a.Length > 2 && c.Contains(a)) score += 10;
            if (c.Contains("picture in picture")) score -= 40;
            if (c == "spotify" || c == "chrome" || c == "google chrome") score -= 20;
            return score;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (frame != null) e.Graphics.DrawImage(frame, 0, 0);
            else e.Graphics.Clear(BackColor);
        }

    }
}


