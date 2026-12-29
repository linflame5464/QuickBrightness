# Quick Brightness

在 **Windows 11 的 `Win + A` 快速设置**中调节外接显示器的硬件亮度。滑块位于系统音量条上方，亮度通过 DDC/CI 写入显示器，不是给画面叠一层暗色滤镜。

**[下载 Windows x64 单文件版](https://github.com/linflame5464/QuickBrightness/releases/latest/download/QuickBrightness.exe)** · [版本说明与校验文件](https://github.com/linflame5464/QuickBrightness/releases/latest) · [开源许可](LICENSE)

## 使用

1. 在显示器的实体菜单中开启 **DDC/CI**。如果已运行其他 Windhawk 实例，请先退出，避免两套引擎同时启动。
2. 把 `QuickBrightness.exe` 放在准备长期使用的位置，双击运行。无需另装 Windhawk 或 Monitorian。首次启动或 Windows 更新后，可能需要联网下载微软调试符号。
3. 按 `Win + A`，拖动亮度滑块。单屏时只显示太阳和滑块，多屏时显示名称和实时百分比。

| 入口 | 操作 | 作用范围 |
| --- | --- | --- |
| 快速设置中的亮度条 | 拖动，或滚轮微调 5 个百分点 | 对应屏幕 |
| 亮度条旁的太阳 | 悬停查看百分比，右键选择预设或微调 | 对应屏幕 |
| 托盘紫色太阳 | 读取亮度、统一调节、管理登录自启、重新加载或退出 | 支持 DDC/CI 的外接屏幕 |

预设：夜间 20%、阅读 40%、日常 60%、明亮 80%、最高 100%。滑轨和图标根据系统面板布局与缩放分别对齐。太阳动画使用本机 Windows 的亮度动画源，系统不兼容时回退到静态图标。

## 兼容性与退出

- 适用于 **Windows 11 x64**，需要由 `ShellHost.exe` 承载快速设置的系统版本，以及 .NET Framework 4.8 或更高版本。不是微软官方扩展。使用内置的 Windhawk 便携引擎将模块加载到 `ShellHost.exe`，不替换系统文件，不安装服务。Windows 更新可能影响面板集成。
- 外屏、连接线及扩展坞都需要传递 DDC/CI。部分显示器在 HDR、节能模式或待机后可能拒绝调光。若只有托盘能调节，先查看托盘中的 `Win+A` 状态，再试“重新加载 Win+A”。
- 托盘统一调节只操作外接 DDC/CI 显示器。部分内屏可以在面板中通过 WMI 调节。通过实体按钮或托盘改动亮度后，重新展开面板可刷新数值。
- 便携版首次启动会释放运行组件至 `%LOCALAPPDATA%\QuickBrightness\Runtime-1.0.0`。登录自启默认关闭，开启后会在当前用户的启动文件夹创建快捷方式。移动程序前请先关闭自启。
- 移除：关闭自启，在托盘退出，然后删除 EXE 和对应版本的运行目录。**退出不会恢复先前的硬件亮度**。本项目发布的 EXE 未做代码签名，可对照发布页的 SHA-256 或自行构建。

## 从源码构建

环境：Windows 11 x64、PowerShell 7.3+、.NET Framework 4.8、[Windhawk 1.7.3 官方完整便携版](https://github.com/ramensoftware/windhawk/releases/tag/v1.7.3)。从官方安装包选择便携解压即可，不必运行 Windhawk，也不需要先安装任何模块。脚本使用其自带的 Clang、头文件和运行库，不读取现有用户配置或符号缓存。

```powershell
# 从仓库根目录执行，替换为实际的完整 Windhawk 便携版目录
$wh = 'D:\Tools\Windhawk'
./src/Build.ps1 -Windhawk $wh
./tests/Test-Alignment.ps1 -Windhawk $wh
./tests/Test-NativeSun.ps1 -Windhawk $wh
$proc = Start-Process ./src/QuickBrightness.exe -ArgumentList '--verify' -PassThru -Wait
if ($proc.ExitCode -ne 0) { throw "自检失败: $($proc.ExitCode)" }
```

产物为 `src/QuickBrightness.exe`。图标已提供，只有重新生成时才需要 Python 和 Pillow。`--verify` 解包并检查运行组件、菜单和亮度换算，不启动 Windhawk 或写入硬件亮度。原生太阳测试需要本机系统提供 `ControlCenter.QA_Brightness`；该测试失败不一定意味着外屏调光不可用。

## 来源和许可证

Quick Brightness 的启动器与定制模块按 [GPL-3.0-only](LICENSE) 提供，无担保。感谢以下上游项目：

- [Windhawk 1.7.3](https://github.com/ramensoftware/windhawk/tree/v1.7.3) — Michael Maltsev / Ramen Software，提供运行引擎及构建工具。[对应源码下载](https://github.com/ramensoftware/windhawk/archive/refs/tags/v1.7.3.zip)
- [Per-monitor brightness and more in Quick Settings 3.0](https://github.com/ramensoftware/windhawk-mods/blob/cbc35e8691aacc9d6809f1cc2318587e284b6c3c/mods/per-monitor-brightness.wh.cpp) — bardelyne。保留上游署名，修改包括单屏精简布局、动态对齐、每屏菜单、原生太阳动画与亮度值提示。

便携包的 `Source` 目录含定制源码、构建脚本、GPL 正文和 LLVM 许可。Windhawk 随附的第三方运行库及微软符号组件适用各自的许可。系统太阳动画在运行时由 Windows 提供，不随本项目分发。
