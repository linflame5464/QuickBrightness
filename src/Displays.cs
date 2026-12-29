// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

// Tray presets are deliberately limited to external DDC/CI displays. Never
// retain a monitor handle between calls: hotplug invalidates them.
internal static class Displays {
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Physical {
        public IntPtr Handle;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
    }
    delegate bool Visit(IntPtr monitor, IntPtr dc, IntPtr bounds, IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, Visit visit, IntPtr data);
    [DllImport("dxva2.dll")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr monitor, out uint count);
    [DllImport("dxva2.dll")] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr monitor, uint count, [Out] Physical[] physical);
    [DllImport("dxva2.dll")] static extern bool DestroyPhysicalMonitors(uint count, [In] Physical[] physical);
    [DllImport("dxva2.dll")] static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr handle, byte code, IntPtr type, out uint value, out uint max);
    [DllImport("dxva2.dll")] static extern bool SetVCPFeature(IntPtr handle, byte code, uint value);

    public static uint Raw(int percent, uint max) {
        return (uint)Math.Round(max * (Math.Min(100, Math.Max(0, percent)) / 100.0), MidpointRounding.AwayFromZero);
    }
    public static string Apply(int? percent, bool relative) {
        var values = new List<string>();
        int skipped = 0;
        Visit visit = delegate(IntPtr monitor, IntPtr dc, IntPtr bounds, IntPtr data) {
            uint count;
            if (!GetNumberOfPhysicalMonitorsFromHMONITOR(monitor, out count) || count == 0 || count > 128) { skipped++; return true; }
            var physical = new Physical[count];
            if (!GetPhysicalMonitorsFromHMONITOR(monitor, count, physical)) { skipped++; return true; }
            try {
                foreach (var p in physical) {
                    uint current, max;
                    if (!GetVCPFeatureAndVCPFeatureReply(p.Handle, 0x10, IntPtr.Zero, out current, out max) ||
                        max == 0 || max > 65535 || current > max) { skipped++; continue; }
                    if (percent.HasValue) {
                        int target = percent.Value + (relative ? (int)Math.Round(current * 100.0 / max) : 0);
                        uint raw = Raw(target, max);
                        if (raw != current && !SetVCPFeature(p.Handle, 0x10, raw)) { skipped++; continue; }
                        current = raw;
                    }
                    values.Add(Math.Round(current * 100.0 / max) + "%");
                }
            } finally { DestroyPhysicalMonitors(count, physical); }
            return true;
        };
        if (!EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, visit, IntPtr.Zero)) throw new Exception("无法枚举显示器");
        if (values.Count == 0) return "未检测到可控外屏，请检查 DDC/CI";
        return "外屏亮度  " + String.Join("  /  ", values) + (skipped == 0 ? "" : "  ·  跳过 " + skipped + " 台");
    }
}
