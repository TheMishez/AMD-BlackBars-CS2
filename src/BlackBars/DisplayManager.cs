using System.ComponentModel;
using System.Runtime.InteropServices;
using static BlackBars.NativeMethods;

namespace BlackBars;

/// <summary>How the GPU fits a smaller desktop resolution onto the monitor's native panel.</summary>
public enum ScalingMode : uint
{
    /// <summary>1:1 pixels, small image in the middle of the screen.</summary>
    Centered = 2,
    /// <summary>Fill the whole screen (stretched).</summary>
    Stretched = 3,
    /// <summary>Scale up as far as possible while keeping aspect ratio: black bars on the sides.</summary>
    BlackBars = 4,
}

public sealed record DisplayInfo(
    string MonitorPath,
    string GdiName,
    string FriendlyName,
    int DesktopWidth,
    int DesktopHeight,
    int OutputWidth,
    int OutputHeight,
    int NativeWidth,
    int NativeHeight,
    double RefreshHz,
    uint Scaling,
    bool IsPrimary)
{
    public override string ToString()
    {
        var name = string.IsNullOrWhiteSpace(FriendlyName) ? "Display" : FriendlyName;
        return $"{name} ({GdiName.Replace(@"\\.\", "")}){(IsPrimary ? " - primary" : "")}  {NativeWidth}x{NativeHeight} @ {RefreshHz:0.#} Hz";
    }
}

public readonly record struct Resolution(int Width, int Height)
{
    public string AspectLabel
    {
        get
        {
            double r = (double)Width / Height;
            if (Math.Abs(r - 4.0 / 3.0) < 0.01) return "4:3";
            if (Math.Abs(r - 5.0 / 4.0) < 0.01) return "5:4";
            if (Math.Abs(r - 16.0 / 10.0) < 0.01) return "16:10";
            if (Math.Abs(r - 16.0 / 9.0) < 0.02) return "16:9";
            if (Math.Abs(r - 21.0 / 9.0) < 0.05) return "21:9";
            return r.ToString("0.00") + ":1";
        }
    }

    public override string ToString() => $"{Width} x {Height}   ({AspectLabel})";
}

/// <summary>
/// Changes the Windows desktop resolution of one monitor while keeping the monitor's
/// output signal at its native resolution and refresh rate, so the GPU does the scaling.
/// This is the same thing Windows / AMD Software do when you change resolution with
/// "GPU Scaling" enabled. It never reads or writes the game's memory or files.
/// </summary>
public static class DisplayManager
{
    private static (DISPLAYCONFIG_PATH_INFO[] paths, DISPLAYCONFIG_MODE_INFO[] modes) Query()
    {
        for (int attempt = 0; attempt < 5; attempt++)
        {
            int err = GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, out uint pathCount, out uint modeCount);
            if (err != ERROR_SUCCESS) throw new Win32Exception(err, "GetDisplayConfigBufferSizes failed");

            var paths = new DISPLAYCONFIG_PATH_INFO[pathCount];
            var modes = new DISPLAYCONFIG_MODE_INFO[modeCount];
            err = QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero);
            if (err == ERROR_INSUFFICIENT_BUFFER) continue; // topology changed between calls, retry
            if (err != ERROR_SUCCESS) throw new Win32Exception(err, "QueryDisplayConfig failed");

            Array.Resize(ref paths, (int)pathCount);
            Array.Resize(ref modes, (int)modeCount);
            return (paths, modes);
        }
        throw new InvalidOperationException("Display configuration kept changing, try again.");
    }

    private static string GetGdiName(in DISPLAYCONFIG_PATH_INFO path)
    {
        var req = new DISPLAYCONFIG_SOURCE_DEVICE_NAME
        {
            header = new DISPLAYCONFIG_DEVICE_INFO_HEADER
            {
                type = DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME,
                size = (uint)Marshal.SizeOf<DISPLAYCONFIG_SOURCE_DEVICE_NAME>(),
                adapterId = path.sourceInfo.adapterId,
                id = path.sourceInfo.id,
            },
        };
        return DisplayConfigGetDeviceInfo(ref req) == ERROR_SUCCESS ? req.viewGdiDeviceName ?? "" : "";
    }

    private static (string friendly, string devicePath) GetTargetName(in DISPLAYCONFIG_PATH_INFO path)
    {
        var req = new DISPLAYCONFIG_TARGET_DEVICE_NAME
        {
            header = new DISPLAYCONFIG_DEVICE_INFO_HEADER
            {
                type = DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME,
                size = (uint)Marshal.SizeOf<DISPLAYCONFIG_TARGET_DEVICE_NAME>(),
                adapterId = path.targetInfo.adapterId,
                id = path.targetInfo.id,
            },
        };
        return DisplayConfigGetDeviceInfo(ref req) == ERROR_SUCCESS
            ? (req.monitorFriendlyDeviceName ?? "", req.monitorDevicePath ?? "")
            : ("", "");
    }

    private static (int w, int h)? GetPreferredMode(in DISPLAYCONFIG_PATH_INFO path)
    {
        var req = new DISPLAYCONFIG_TARGET_PREFERRED_MODE
        {
            header = new DISPLAYCONFIG_DEVICE_INFO_HEADER
            {
                type = DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_PREFERRED_MODE,
                size = (uint)Marshal.SizeOf<DISPLAYCONFIG_TARGET_PREFERRED_MODE>(),
                adapterId = path.targetInfo.adapterId,
                id = path.targetInfo.id,
            },
        };
        if (DisplayConfigGetDeviceInfo(ref req) != ERROR_SUCCESS || req.width == 0 || req.height == 0) return null;
        return ((int)req.width, (int)req.height);
    }

    public static List<DisplayInfo> GetDisplays()
    {
        var (paths, modes) = Query();
        var result = new List<DisplayInfo>();
        var seenSources = new HashSet<string>();

        foreach (var path in paths)
        {
            uint si = path.sourceInfo.modeInfoIdx, ti = path.targetInfo.modeInfoIdx;
            if (si == DISPLAYCONFIG_PATH_MODE_IDX_INVALID || ti == DISPLAYCONFIG_PATH_MODE_IDX_INVALID) continue;
            if (si >= modes.Length || ti >= modes.Length) continue;

            var src = modes[si].sourceMode;
            var tgt = modes[ti].targetMode;
            string gdi = GetGdiName(path);
            if (!seenSources.Add(gdi)) continue; // cloned display, show once

            var (friendly, devPath) = GetTargetName(path);
            var preferred = GetPreferredMode(path);
            double hz = tgt.vSyncFreq.Denominator == 0 ? 0 : (double)tgt.vSyncFreq.Numerator / tgt.vSyncFreq.Denominator;

            result.Add(new DisplayInfo(
                MonitorPath: devPath,
                GdiName: gdi,
                FriendlyName: friendly,
                DesktopWidth: (int)src.width,
                DesktopHeight: (int)src.height,
                OutputWidth: (int)tgt.activeSize.cx,
                OutputHeight: (int)tgt.activeSize.cy,
                NativeWidth: preferred?.w ?? (int)tgt.activeSize.cx,
                NativeHeight: preferred?.h ?? (int)tgt.activeSize.cy,
                RefreshHz: hz,
                Scaling: path.targetInfo.scaling,
                IsPrimary: src.position.x == 0 && src.position.y == 0));
        }
        return result;
    }

    /// <summary>All desktop resolutions the driver offers for a display (no larger than its native size).</summary>
    public static List<Resolution> GetResolutions(DisplayInfo display)
    {
        var set = new HashSet<Resolution>();
        var dm = new DEVMODE { dmSize = (ushort)Marshal.SizeOf<DEVMODE>() };
        for (int i = 0; EnumDisplaySettings(display.GdiName, i, ref dm); i++)
        {
            if (dm.dmBitsPerPel != 0 && dm.dmBitsPerPel < 32) continue;
            int w = (int)dm.dmPelsWidth, h = (int)dm.dmPelsHeight;
            if (w < 640 || h < 480) continue;
            if (w > display.NativeWidth || h > display.NativeHeight) continue;
            set.Add(new Resolution(w, h));
        }
        return set.OrderByDescending(r => r.Width).ThenByDescending(r => r.Height).ToList();
    }

    private static int FindPath(DISPLAYCONFIG_PATH_INFO[] paths, DisplayInfo display)
    {
        // Prefer the stable monitor device path; GDI names (\\.\DISPLAY1) can change between boots.
        if (!string.IsNullOrEmpty(display.MonitorPath))
        {
            for (int i = 0; i < paths.Length; i++)
                if (string.Equals(GetTargetName(paths[i]).devicePath, display.MonitorPath, StringComparison.OrdinalIgnoreCase))
                    return i;
        }
        for (int i = 0; i < paths.Length; i++)
            if (string.Equals(GetGdiName(paths[i]), display.GdiName, StringComparison.OrdinalIgnoreCase))
                return i;
        return -1;
    }

    /// <summary>
    /// Sets the desktop resolution of <paramref name="display"/> to <paramref name="res"/> and asks the GPU
    /// to scale it with <paramref name="scaling"/>, keeping the monitor's current output signal untouched.
    /// </summary>
    public static void Apply(DisplayInfo display, Resolution res, uint scaling, bool persist = false)
    {
        var (paths, modes) = Query();
        int p = FindPath(paths, display);
        if (p < 0) throw new InvalidOperationException("That monitor is no longer connected/active.");

        uint si = paths[p].sourceInfo.modeInfoIdx;
        if (si == DISPLAYCONFIG_PATH_MODE_IDX_INVALID || si >= modes.Length)
            throw new InvalidOperationException("Could not read the current desktop mode.");

        modes[si].sourceMode.width = (uint)res.Width;
        modes[si].sourceMode.height = (uint)res.Height;
        paths[p].targetInfo.scaling = scaling;

        // The target mode (the signal sent to the monitor: native resolution + refresh rate) is left exactly
        // as it is, so the GPU has to scale. The caller verifies afterwards that the driver kept it that way.

        uint flags = SDC_APPLY | SDC_USE_SUPPLIED_DISPLAY_CONFIG | SDC_ALLOW_CHANGES;
        if (persist) flags |= SDC_SAVE_TO_DATABASE;

        int err = SetDisplayConfig((uint)paths.Length, paths, (uint)modes.Length, modes, flags);
        if (err != ERROR_SUCCESS)
            throw new Win32Exception(err, $"Windows / the AMD driver refused {res.Width}x{res.Height} with this scaling mode (error {err}).");
    }

    public static DisplayInfo? Refresh(DisplayInfo display)
    {
        var all = GetDisplays();
        return all.FirstOrDefault(d => !string.IsNullOrEmpty(display.MonitorPath) &&
                                       string.Equals(d.MonitorPath, display.MonitorPath, StringComparison.OrdinalIgnoreCase))
               ?? all.FirstOrDefault(d => string.Equals(d.GdiName, display.GdiName, StringComparison.OrdinalIgnoreCase));
    }
}
