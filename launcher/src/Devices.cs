// Monitors, graphics cards, controllers and starting a program: everything that talks to Windows or SDL directly.
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
namespace Gow;

record Monitor(string Name, int B, int H, int Hz, bool Primary);
record Card(string Name, long MemoryMB, uint Vendor, string Driver);

static unsafe partial class Devices
{
    // ---- Monitors ------------------------------------------------------------------------------------------------
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct MonitorInfo { public int Size; public int L, O, R, U, wl, wo, wr, wu; public int Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DevMode
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; public ushort Spec, Driver, Size, Extra; public uint Fields;
        public int X, Y; public uint Rotation, FixedOutput; public short Color, Duplex, YRes, TT, Sort; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Form;
        public ushort LogPixels; public uint Bits, Width, Height, Flags, Hz; public uint r1, r2, r3, r4, r5, r6, r7, r8;
    }
    delegate bool MonitorCallback(nint m, nint dc, nint r, nint a);
    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(nint dc, nint r, MonitorCallback f, nint a);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfoW(nint m, ref MonitorInfo i);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string n, int mode, ref DevMode d);

    static List<Monitor>? monitors;
    public static List<Monitor> Monitors => monitors ??= ReadMonitors();
    public static void RefreshMonitors() => monitors = null;
    static List<Monitor> ReadMonitors()
    {
        var l = new List<Monitor>();
        EnumDisplayMonitors(0, 0, (m, _, _, _) =>
        {
            var i = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfoW(m, ref i)) return true;
            var d = new DevMode { Size = (ushort)Marshal.SizeOf<DevMode>() };
            var ok = EnumDisplaySettingsW(i.Name, -1, ref d);
            l.Add(new(i.Name, ok ? (int)d.Width : i.R - i.L, ok ? (int)d.Height : i.U - i.O, ok ? (int)d.Hz : 60, (i.Flags & 1) != 0));
            return true;
        }, 0);
        return [.. l.OrderByDescending(m => m.Primary).ThenBy(m => m.Name)];
    }

    // ---- Graphics cards (DXGI) -----------------------------------------------------------------------------------
    [StructLayout(LayoutKind.Sequential)]
    struct AdapterDesc { public fixed char Name[128]; public uint Vendor, Device, Sub, Rev; public nuint Video, System, Shared; public long Luid; public uint Flags; }
    [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(in Guid id, out nint f);

    static List<Card>? cards;
    public static List<Card> Cards => cards ??= ReadCards();
    /// <summary>The card the game will use: the chosen one, otherwise the one with the most memory.</summary>
    public static Card? Card => Cards.FirstOrDefault(k => k.Name == Core.Values.GetValueOrDefault("card")) ?? Cards.MaxBy(k => k.MemoryMB);
    static List<Card> ReadCards()
    {
        var l = new List<Card>();
        if (CreateDXGIFactory1(new Guid("770aae78-f26f-4dba-a829-253c83d1b387"), out var f) < 0) return l;
        var vt = *(nint**)f;
        for (uint i = 0; ; i++)
        {
            nint a;
            if (((delegate* unmanaged<nint, uint, nint*, int>)vt[12])(f, i, &a) < 0) break;   // EnumAdapters1
            var at = *(nint**)a;
            AdapterDesc d;
            if (((delegate* unmanaged<nint, AdapterDesc*, int>)at[10])(a, &d) >= 0 && (d.Flags & 2) == 0)   // GetDesc1; 2 = software
            {
                long umd = 0; var dev = new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
                var has = ((delegate* unmanaged<nint, Guid*, long*, int>)at[9])(a, &dev, &umd) >= 0;   // CheckInterfaceSupport
                var name = new string(d.Name);
                if (!l.Any(k => k.Name == name)) l.Add(new(name, (long)(d.Video >> 20), d.Vendor, has ? $"{umd >> 48 & 0xFFFF}.{umd >> 32 & 0xFFFF}.{umd >> 16 & 0xFFFF}.{umd & 0xFFFF}" : "?"));
            }
            ((delegate* unmanaged<nint, uint>)at[2])(a);
        }
        ((delegate* unmanaged<nint, uint>)vt[2])(f);
        return l;
    }

    // ---- Starting a program --------------------------------------------------------------------------------------
    // Output straight into files instead of through the launcher: the game keeps running when the launcher closes.
    [StructLayout(LayoutKind.Sequential)]
    struct StartInfo { public int cb; public nint r, desk, title; public int x, y, bx, by, zx, zy, fill, flags; public short show, cbR; public nint stdin, stdout, stderr; }
    [StructLayout(LayoutKind.Sequential)] struct ProcessInformation { public nint ProcessHandle, ThreadHandle; public int Pid, Tid; }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CreateProcessW(string app, StringBuilder line, nint pa, nint ta, bool inherit, uint flags, char[] env, string folder, ref StartInfo s, out ProcessInformation p);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint h);

    public static Process StartGame(string exe, string argument, string folder, Dictionary<string, string> environment, string stdout, string stderr)
    {
        var all = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (System.Collections.DictionaryEntry e in Environment.GetEnvironmentVariables()) all[(string)e.Key] = (string?)e.Value ?? "";
        foreach (var (k, v) in environment) all[k] = v;
        var block = (string.Concat(all.Select(e => $"{e.Key}={e.Value}\0")) + "\0").ToCharArray();
        using var o = new FileStream(stdout, FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete | FileShare.Inheritable);
        using var f = new FileStream(stderr, FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete | FileShare.Inheritable);
        var s = new StartInfo { cb = Marshal.SizeOf<StartInfo>(), flags = 0x100, stdout = o.SafeFileHandle.DangerousGetHandle(), stderr = f.SafeFileHandle.DangerousGetHandle() };
        if (!CreateProcessW(exe, new StringBuilder($"\"{exe}\" \"{argument}\""), 0, 0, true, 0x08000400 /* no console window, Unicode environment */, block, folder, ref s, out var p))
            throw new System.ComponentModel.Win32Exception();
        try { var pr = Process.GetProcessById(p.Pid); _ = pr.SafeHandle; return pr; }
        finally { CloseHandle(p.ProcessHandle); CloseHandle(p.ThreadHandle); }
    }

    // ---- Key names (as cellPad.c reads them) ---------------------------------------------------------------------
    static readonly Dictionary<int, string> VkNames = new()
    {
        [0x20] = "Space", [0x0D] = "Enter", [0x09] = "Tab", [0x08] = "Backspace", [0x26] = "Up", [0x28] = "Down", [0x25] = "Left", [0x27] = "Right", [0xA0] = "LShift", [0xA1] = "RShift", [0xA2] = "LCtrl", [0xA3] = "RCtrl",
        [0xA4] = "LAlt", [0xA5] = "RAlt", [0xBC] = "Comma", [0xBE] = "Period", [0xBF] = "Slash", [0xBA] = "Semicolon", [0xDE] = "Quote", [0xDB] = "LBracket", [0xDD] = "RBracket", [0xBD] = "Minus", [0xBB] = "Equals", [0xC0] = "Grave",
        [0xDC] = "Backslash", [0x2D] = "Insert", [0x2E] = "Delete", [0x24] = "Home", [0x23] = "End", [0x21] = "PageUp", [0x22] = "PageDown", [0x14] = "CapsLock",
    };
    /// <summary>A key's name for the runtime; null if it cannot be assigned (F11 and F12 have fixed jobs).</summary>
    public static string? KeyName(int vk) => vk is >= 'A' and <= 'Z' or >= '0' and <= '9' ? ((char)vk).ToString() : vk is >= 0x60 and <= 0x69 ? $"Num{vk - 0x60}"
        : vk is >= 0x70 and <= 0x79 ? $"F{vk - 0x6F}" : VkNames.GetValueOrDefault(vk);
    [DllImport("user32.dll")] static extern uint MapVirtualKeyW(uint c, uint t);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetKeyNameTextW(int l, StringBuilder s, int n);
    /// <summary>What the key is called on the user's own keyboard (on a German one, "Semicolon" shows Ü).</summary>
    public static string KeyText(string name)
    {
        if (name.StartsWith("Mouse")) return name[5..] switch { "1" => Core.T("Left mouse", "Maus links"), "2" => Core.T("Right mouse", "Maus rechts"), "3" => Core.T("Mouse wheel", "Mausrad"), var n => Core.T("Mouse ", "Maus ") + n };
        switch (name)
        {
            case "Space": return Core.T("Space", "Leertaste"); case "LShift": return Core.T("Left Shift", "Umschalt links"); case "RShift": return Core.T("Right Shift", "Umschalt rechts");
            case "LCtrl": return Core.T("Left Ctrl", "Strg links"); case "RCtrl": return Core.T("Right Ctrl", "Strg rechts"); case "LAlt": return "Alt"; case "RAlt": return "Alt Gr";
            case "Up": return "↑"; case "Down": return "↓"; case "Left": return "←"; case "Right": return "→";
        }
        var vk = VkNames.FirstOrDefault(v => v.Value == name).Key;
        if (vk == 0) return name;
        var scan = MapVirtualKeyW((uint)vk, 4);
        var s = new StringBuilder(64);
        return scan != 0 && GetKeyNameTextW((int)((scan & 0xFF) << 16 | (vk is >= 0x21 and <= 0x2E || scan > 0xFF ? 1u << 24 : 0)), s, 64) > 0 ? System.Globalization.CultureInfo.CurrentCulture.TextInfo.ToTitleCase(s.ToString().ToLower()) : name;
    }
}

/// <summary>The connected controller through SDL2 (the same library as in the game).</summary>
sealed unsafe partial class Pad : IDisposable
{
    const string L = "SDL2";
    [DllImport(L)] static extern int SDL_SetHint(string n, string w);
    [DllImport(L)] static extern int SDL_InitSubSystem(uint f);
    [DllImport(L)] static extern void SDL_QuitSubSystem(uint f);
    [DllImport(L)] static extern int SDL_NumJoysticks();
    [DllImport(L)] static extern int SDL_IsGameController(int i);
    [DllImport(L)] static extern nint SDL_GameControllerOpen(int i);
    [DllImport(L)] static extern void SDL_GameControllerClose(nint g);
    [DllImport(L)] static extern int SDL_GameControllerGetAttached(nint g);
    [DllImport(L)] static extern nint SDL_GameControllerName(nint g);
    [DllImport(L)] static extern int SDL_GameControllerGetType(nint g);
    [DllImport(L)] static extern byte SDL_GameControllerGetButton(nint g, int b);
    [DllImport(L)] static extern short SDL_GameControllerGetAxis(nint g, int a);
    [DllImport(L)] static extern int SDL_GameControllerRumble(nint g, ushort t, ushort h, uint ms);
    [DllImport(L)] static extern void SDL_PumpEvents();
    [DllImport(L)] static extern void SDL_GameControllerUpdate();

    static Pad() => NativeLibrary.SetDllImportResolver(typeof(Pad).Assembly, (n, _, _) =>
    {
        if (n != L) return 0;
        foreach (var o in Core.Games.Select(s => Path.GetDirectoryName(s.Program)!).Append(AppContext.BaseDirectory))
            if (NativeLibrary.TryLoad(Path.Combine(o, "SDL2.dll"), out var h)) return h;
        return 0;
    });

    static readonly string[] Names = ["a", "b", "x", "y", "back", "guide", "start", "ls", "rs", "lb", "rb", "up", "down", "left", "right"];
    nint g;
    readonly bool on;
    public string Name = "";
    public bool PlayStation, Nintendo;
    public bool Connected => g != 0;
    public HashSet<string> Pressed = [];
    public double[] Axes = new double[6];   // left x y, right x y, L2, R2 (-1 to 1)

    public Pad()
    {
        try
        {
            SDL_SetHint("SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS", "1"); SDL_SetHint("SDL_JOYSTICK_THREAD", "1"); SDL_SetHint("SDL_JOYSTICK_RAWINPUT", "0"); SDL_SetHint("SDL_JOYSTICK_WGI", "0");
            on = SDL_InitSubSystem(0x2000) == 0;
        }
        catch (DllNotFoundException) { }   // games not built yet: no controller picture, everything else works
    }
    public void Read()
    {
        if (!on) return;
        SDL_PumpEvents(); SDL_GameControllerUpdate();
        if (g != 0 && SDL_GameControllerGetAttached(g) == 0) { SDL_GameControllerClose(g); g = 0; Name = ""; }
        for (var i = 0; g == 0 && i < SDL_NumJoysticks(); i++)
            if (SDL_IsGameController(i) != 0 && (g = SDL_GameControllerOpen(i)) != 0)
            {
                Name = Marshal.PtrToStringUTF8(SDL_GameControllerName(g)) ?? "Controller";
                var t = SDL_GameControllerGetType(g);
                PlayStation = t is 3 or 4 or 7; Nintendo = t is 5 or 11 or 12 or 13;
            }
        Pressed.Clear();
        if (g == 0) { Array.Clear(Axes); return; }
        for (var b = 0; b < Names.Length; b++) if (SDL_GameControllerGetButton(g, b) != 0) Pressed.Add(Names[b]);
        for (var a = 0; a < 6; a++) Axes[a] = SDL_GameControllerGetAxis(g, a) / 32767.0;
        if (Axes[4] > .1) Pressed.Add("lt");
        if (Axes[5] > .1) Pressed.Add("rt");
    }
    public void Rumble() { if (g != 0) SDL_GameControllerRumble(g, 0xC000, 0xC000, 500); }
    public void Dispose() { if (g != 0) SDL_GameControllerClose(g); g = 0; if (on) SDL_QuitSubSystem(0x2000); }
}
