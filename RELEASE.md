## Quick Brightness 1.0 · Windows 11 x64

首个公开版本。下载下方的 **QuickBrightness.exe**，双击启动，按 **Win + A** 即可调节外接显示器的硬件亮度。

- 单屏隐藏标题，多屏显示名称和百分比，分别调节每台显示器。
- 太阳图标跟随亮度变化，悬停查看数值，右键选择预设。图标与滑轨根据系统缩放动态对齐。
- 托盘菜单支持统一调节外屏、登录启动、重新加载和退出。

需要支持 DDC/CI 的外接显示器，以及由 ShellHost 承载快速设置的 Windows 11 x64。内置 Windhawk 便携引擎，仅为 ShellHost 加载定制模块。请不要与另一份 Windhawk 同时运行。首次启动可能需要联网下载系统符号。退出不重置硬件亮度。

程序未签名。可运行 `Get-FileHash .\QuickBrightness.exe -Algorithm SHA256`，与 `SHA256SUMS.txt` 中的值核对。

[使用及构建说明](https://github.com/linflame5464/QuickBrightness/blob/v1.0/README.md) · [Windhawk 1.7.3 对应源码](https://github.com/ramensoftware/windhawk/archive/refs/tags/v1.7.3.zip) · [上游亮度模块](https://github.com/ramensoftware/windhawk-mods/blob/cbc35e8691aacc9d6809f1cc2318587e284b6c3c/mods/per-monitor-brightness.wh.cpp)
