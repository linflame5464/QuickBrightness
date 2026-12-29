// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Quick Brightness")]
[assembly: AssemblyProduct("Quick Brightness")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
internal static class Program {
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [STAThread] static int Main(string[] args) {
        bool check = args.Length == 1 && args[0] == "--verify";
        try {
            SetProcessDpiAwarenessContext(new IntPtr(-4));
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (check) {
                Runtime.Prepare();
                if (Displays.Raw(50, 50) != 25 || Displays.Raw(-5, 255) != 0 || Displays.Raw(120, 255) != 255) return 3;
                using (var probe = new Tray(false)) if (!probe.CheckMenu()) return 4;
                return 0;
            }
            bool first;
            using (var single = new Mutex(true, @"Local\QuickBrightness-15D921F4", out first)) {
                if (!first) {
                    MessageBox.Show("已在运行。右键任务栏托盘的太阳图标，或按 Win+A 调节亮度。", "Quick Brightness");
                    return 0;
                }
                Runtime.Prepare();
                using (var app = new Tray(true)) Application.Run(app);
            }
            return 0;
        } catch (Exception e) {
            if (!check) MessageBox.Show(e.Message, "Quick Brightness", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return 1;
        }
    }
}

internal sealed class Tray : ApplicationContext {
    readonly Runtime runtime = new Runtime();
    readonly NotifyIcon tray = new NotifyIcon();
    readonly ContextMenuStrip menu = new ContextMenuStrip();
    readonly System.Windows.Forms.Timer status = new System.Windows.Forms.Timer { Interval = 1600 };
    readonly Icon icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
    readonly ToolStripMenuItem light, panel, startup, reload;
    readonly ToolStripMenuItem[] presets = new ToolStripMenuItem[5];
    readonly Font font = new Font("Microsoft YaHei UI", 9.5f);
    readonly Font heading = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold);
    bool working, stopping;
    int checks;
    static readonly int[] Levels = { 20, 40, 60, 80, 100 };
    static readonly string[] Names = { "夜间", "阅读", "日常", "明亮", "最高" };
    public Tray(bool run) {
        menu.Font = font;
        menu.ShowImageMargin = false;
        menu.ShowCheckMargin = true;
        menu.Padding = new Padding(3, 5, 3, 5);
        var title = Add("Quick Brightness", delegate { About(); });
        title.Font = heading; title.ShortcutKeyDisplayString = "1.0";
        panel = Add("Win+A  ·  正在连接", delegate { ShowStatus(); });
        menu.Items.Add(new ToolStripSeparator());
        light = Add("读取外屏亮度", delegate { Adjust(null, false); });
        light.ShortcutKeyDisplayString = "刷新";
        for (int i = 0; i < Levels.Length; i++) {
            int level = Levels[i];
            presets[i] = Add(Names[i], delegate { Adjust(level, false); });
            presets[i].ShortcutKeyDisplayString = level + "%";
        }
        Add("调暗全部外屏", delegate { Adjust(-5, true); }).ShortcutKeyDisplayString = "−5%";
        Add("调亮全部外屏", delegate { Adjust(5, true); }).ShortcutKeyDisplayString = "+5%";
        menu.Items.Add(new ToolStripSeparator());
        startup = Add("登录时启动", delegate {
            Runtime.SetAutoStart(!Runtime.AutoStart);
            startup.Checked = Runtime.AutoStart;
        });
        reload = Add("重新加载 Win+A", delegate { Restart(); });
        Add("使用说明与开源许可", delegate { About(); });
        menu.Items.Add(new ToolStripSeparator());
        Add("退出 Quick Brightness", delegate { Quit(); });
        menu.Opening += delegate {
            try { startup.Checked = Runtime.AutoStart; } catch { startup.Enabled = false; }
            Theme(); UpdatePanel();
            if (!working && !stopping) Adjust(null, false);
        };
        tray.Icon = icon; tray.Text = "Quick Brightness · Win+A / 右键调节全部外屏";
        tray.ContextMenuStrip = menu;
        tray.MouseClick += delegate(object sender, MouseEventArgs e) {
            if (e.Button == MouseButtons.Left && !menu.Visible) menu.Show(Cursor.Position);
        };
        status.Tick += delegate {
            UpdatePanel();
            if (!runtime.Running || runtime.Loaded || ++checks >= 120) status.Stop();
        };
        if (!run) return;
        tray.Visible = true;
        try { StartPanel(); } catch (Exception e) { Warn(e.Message); }
    }
    void Theme() {
        bool dark = (int)Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 1) == 0;
        Color fg = dark ? Color.WhiteSmoke : Color.FromArgb(31, 34, 44);
        Color accent = dark ? Color.FromArgb(226, 177, 242) : Color.FromArgb(104, 47, 148);
        menu.BackColor = dark ? Color.FromArgb(36, 35, 45) : Color.FromArgb(250, 249, 252);
        menu.Renderer = new MenuRenderer(dark);
        foreach (ToolStripItem item in menu.Items) item.ForeColor = item == light || item == menu.Items[0] ? accent : fg;
    }
    sealed class MenuRenderer : ToolStripProfessionalRenderer {
        readonly Color hover, line;
        internal MenuRenderer(bool dark) {
            RoundedEdges = false;
            hover = dark ? Color.FromArgb(64, 59, 78) : Color.FromArgb(237, 230, 247);
            line = dark ? Color.FromArgb(70, 68, 80) : Color.FromArgb(219, 216, 225);
        }
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(e.ToolStrip.BackColor); }
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) {
            if (e.Item.Selected) using (var b = new SolidBrush(hover)) e.Graphics.FillRectangle(b, 1, 1, e.Item.Width - 2, e.Item.Height - 2);
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e) {
            using (var p = new Pen(line)) e.Graphics.DrawLine(p, 10, e.Item.Height / 2, e.Item.Width-10, e.Item.Height/2);
        }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) {
            TextRenderer.DrawText(e.Graphics, "✓", SystemFonts.MenuFont, e.ImageRectangle, e.Item.ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) {
            using (var p = new Pen(line)) e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }
    }
    ToolStripMenuItem Add(string text, Action action) {
        var item = new ToolStripMenuItem(text) { Padding = new Padding(4, 4, 10, 4) };
        item.Click += delegate { try { action(); } catch (Exception ex) { Warn(ex.Message); } };
        menu.Items.Add(item);
        return item;
    }
    public bool CheckMenu() { Theme(); return menu.Items.Count == 17 && presets[4].ShortcutKeyDisplayString == "100%" && icon != null; }
    void Warn(string text) { tray.ShowBalloonTip(4500, "Quick Brightness", text, ToolTipIcon.Warning); }
    void About() {
        MessageBox.Show("Win+A：拖动亮度条，悬停太阳查看百分比，右键调当前屏幕。\n托盘菜单：预设和微调作用于所有支持 DDC/CI 的外接屏幕。\n\n首次使用时可能需联网获取微软系统符号。退出会关闭本程序启动的 Win+A 组件，不会重置亮度。\n\nQuick Brightness 1.0 · GPLv3\n基于 Windhawk 1.7.3 和 bardelyne 的 Per-monitor brightness。\n\n打开说明、源代码与许可证所在的目录？", "Quick Brightness", MessageBoxButtons.YesNo, MessageBoxIcon.Information).OpenFolder();
    }
    void UpdatePanel() {
        panel.Text = runtime.Loaded ? "Win+A  ·  亮度条已就绪" : runtime.Running ? "Win+A  ·  等待系统面板" : "Win+A  ·  未运行";
    }
    void ShowStatus() {
        UpdatePanel();
        tray.ShowBalloonTip(3500, panel.Text, runtime.Loaded ? "按 Win+A，右键太阳可单独调节每台显示器。" : "首次加载可能需要几分钟。若其他 Windhawk 正在运行，请先退出它，再重新加载。", ToolTipIcon.Info);
    }
    async void Adjust(int? amount, bool relative) {
        if (stopping || (working && !amount.HasValue)) return;
        int request = ++generation;
        working = true;
        try {
            string result = await Task.Run(delegate {
                lock (bus) { return Displays.Apply(amount, relative); }
            });
            if (stopping || request != generation) return;
            light.Text = result;
            tray.Text = ("Quick Brightness · " + result).Substring(0, Math.Min(63, ("Quick Brightness · " + result).Length));
            for(int i = 0; i < Levels.Length; i++) presets[i].Checked = result == "外屏亮度  " + Levels[i] + "%";
            if (amount.HasValue && (result.StartsWith("未") || result.Contains("跳过"))) Warn(result);
        } catch (Exception e) { if (!stopping) Warn(e.Message); }
        finally { if (request == generation) working = false; }
    }
    readonly object bus = new object();
    int generation;
    void StartPanel() { runtime.Start(); checks = 0; status.Start(); UpdatePanel(); }
    async void Restart() {
        if (stopping || !reload.Enabled) return;
        status.Stop(); reload.Enabled = false;
        try { await Task.Run((Action)runtime.Stop); if(!stopping) StartPanel(); }
        catch (Exception e) { if (!stopping) Warn(e.Message); }
        finally { reload.Enabled = true; }
    }
    void Quit() {
        if (stopping || !reload.Enabled) return;
        stopping = true; status.Stop(); tray.Visible = false; ExitThread();
    }
    protected override void Dispose(bool disposing) {
        if (disposing) {
            stopping = true; status.Dispose(); tray.Visible = false; tray.Dispose(); menu.Dispose();
            icon.Dispose(); font.Dispose(); heading.Dispose(); runtime.Dispose();
        }
        base.Dispose(disposing);
    }
}
internal static class DialogExtensions {
    public static void OpenFolder(this DialogResult result) {
        if (result == DialogResult.Yes) Process.Start(new ProcessStartInfo(Path.Combine(Runtime.Root, "Source")) { UseShellExecute = true });
    }
}
