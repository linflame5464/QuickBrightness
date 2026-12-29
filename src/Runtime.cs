// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

internal sealed class Runtime : IDisposable {
    const string Mod = "local@quick-brightness_1.0.0_100001.dll";
    public static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "QuickBrightness", "Runtime-1.0.0");
    static readonly string Engine = Path.Combine(Root, "windhawk.exe");
    static readonly string Startup = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Quick Brightness.lnk");
    Process owner;
    public static bool AutoStart { get { return File.Exists(Startup) && IsOurs(); } }
    static dynamic Shortcut() {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        return shell.CreateShortcut(Startup);
    }
    static bool IsOurs() {
        dynamic link = Shortcut();
        return String.Equals((string)link.TargetPath, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase);
    }
    public static void SetAutoStart(bool enabled) {
        if (File.Exists(Startup) && !IsOurs()) throw new IOException("启动目录已有同名快捷方式，请先检查 shell:startup。");
        if (!enabled) { if (File.Exists(Startup)) File.Delete(Startup); return; }
        dynamic link = Shortcut();
        link.TargetPath = Application.ExecutablePath;
        link.WorkingDirectory = Path.GetDirectoryName(Application.ExecutablePath);
        link.Description = "Quick Brightness · Win+A 外接显示器亮度";
        link.Save();
        if (!AutoStart) throw new IOException("保存登录自启失败。");
    }
    static void SafeDir(string dir) {
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0) throw new IOException("不能使用重定向的运行目录。 ");
    }
    static bool SameFile(string path, byte[] data) {
        if (!File.Exists(path)) return false;
        var info = new FileInfo(path);
        if ((info.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("运行文件为链接：" + info.Name);
        if (info.Length != data.Length) return false;
        using (var f = File.OpenRead(path)) using (var sha = SHA256.Create())
            return Convert.ToBase64String(sha.ComputeHash(f)) == Convert.ToBase64String(sha.ComputeHash(data));
    }
    // Extract only a fixed, embedded archive. Never load a downloaded module.
    public static void Prepare() {
        SafeDir(Path.GetDirectoryName(Root)); SafeDir(Root);
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Runtime.zip"))
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Read)) {
            foreach (var e in archive.Entries) {
                string name = e.FullName.Replace('/', '\\');
                if (name.Contains(":") || name.Contains("..") || Path.IsPathRooted(name)) throw new InvalidDataException(name);
                string file = Path.GetFullPath(Path.Combine(Root, name));
                if (!file.StartsWith(Root + "\\", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(name);
                string dir = Root;
                foreach (var part in Path.GetDirectoryName(name).Split('\\')) {
                    if (part.Length > 0) { dir = Path.Combine(dir, part); SafeDir(dir); }
                }
                // Windhawk maintains its own update counter here.
                if (File.Exists(file) && name == @"AppData\settings.ini") continue;
                byte[] data;
                using (var input = e.Open()) using (var buffer = new MemoryStream()) { input.CopyTo(buffer); data = buffer.ToArray(); }
                if (SameFile(file, data)) continue;
                if (File.Exists(file)) throw new IOException("便携组件与内置版本不同：" + name + "。请退出后将运行目录移走再启动。\n" + Root);
                string temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try {
                    using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) output.Write(data, 0, data.Length);
                    File.Move(temp, file);
                } finally { if (File.Exists(temp)) File.Delete(temp); }
            }
        }
        SafeDir(Path.Combine(Root, @"AppData\Engine\ModsWritable"));
        SafeDir(Path.Combine(Root, @"AppData\Engine\Symbols"));
        foreach (var path in new[]{"windhawk.exe", "windhawk.ini", @"Engine\1.7.3\64\windhawk.dll", @"AppData\Engine\Mods\64\" + Mod})
            if (!File.Exists(Path.Combine(Root, path))) throw new InvalidDataException(path);
        var mods = Directory.GetFiles(Path.Combine(Root, @"AppData\Engine\Mods"), "*.ini");
        if (mods.Length != 1) throw new InvalidDataException("检测到额外的 Windhawk 模块配置，已停止加载。");
    }
    static Process Run(string args) {
        return Process.Start(new ProcessStartInfo(Engine, args) { UseShellExecute = false, WorkingDirectory = Root });
    }
    public bool Running { get { return owner != null && !owner.HasExited; } }
    public bool Loaded {
        get {
            if (!Running) return false;
            try {
                var folder = Path.Combine(Root, @"AppData\Engine\ModsWritable\mod-status");
                foreach (var file in Directory.GetFiles(folder, owner.Id + "_*_local@quick-brightness")) {
                    using (var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var r = new StreamReader(f, Encoding.Unicode))
                        if (r.ReadToEnd().Trim('\0').Equals("ShellHost.exe|Loaded", StringComparison.OrdinalIgnoreCase)) return true;
                }
            } catch (IOException) {} catch (UnauthorizedAccessException) {}
            return false;
        }
    }
    public void Start() {
        if (Running) return;
        if (owner != null) { owner.Dispose(); owner = null; }
        foreach (Process p in Process.GetProcessesByName("windhawk")) using (p) {
            try {
                if (p.SessionId != Process.GetCurrentProcess().SessionId || p.HasExited) continue;
                if (String.Equals(p.MainModule.FileName, Engine, StringComparison.OrdinalIgnoreCase)) {
                    owner = Process.GetProcessById(p.Id); return;
                }
                throw new InvalidOperationException("另一份 Windhawk 正在运行。请先退出它，再从托盘选择“重新加载 Win+A”。当前仍可通过托盘调节亮度。");
            } catch (System.ComponentModel.Win32Exception) { throw new InvalidOperationException("检测到其他 Windhawk，未接管其运行环境。"); }
        }
        owner = Run("-tray-only");
    }
    public void Stop() {
        if (Running) {
            using (var exit = Run("-exit -wait")) exit.WaitForExit(8000);
            if (!owner.WaitForExit(2000)) throw new IOException("Win+A 组件仍在退出，请稍后重试。");
        }
        if (owner != null) { owner.Dispose(); owner = null; }
    }
    public void Dispose() { try { Stop(); } catch { } }
}
