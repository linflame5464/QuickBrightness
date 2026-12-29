#requires -Version 7.3
param([Parameter(Mandatory)][string]$Windhawk)
$ErrorActionPreference='Stop'
$root = $PSScriptRoot
$Windhawk = (Resolve-Path -LiteralPath $Windhawk).Path
$dll = 'local@quick-brightness_1.0.0_100001.dll'
if((Get-FileHash "$Windhawk\windhawk.exe").Hash -ne '52DB87DEE0160A13CF51E31BEE6320DA09767582F1F359F8CF9A787D1228BF44'){throw 'Expected official Windhawk 1.7.3'}
& "$root\Build-Module.ps1" -Windhawk $Windhawk
Add-Type -AssemblyName System.IO.Compression
$archive = Join-Path $root 'Runtime.zip'
$dest = Join-Path $root 'QuickBrightness.exe'
if(Test-Path $archive){throw 'Unexpected preexisting archive'}
function Put-File([string]$entry,[string]$file){
    $stream=$zip.CreateEntry($entry.Replace('\','/'),[IO.Compression.CompressionLevel]::Optimal).Open()
    try { $bytes=[IO.File]::ReadAllBytes($file); $stream.Write($bytes,0,$bytes.Length) } finally { $stream.Dispose() }
}
function Put-Ini([string]$entry,[string]$text){
    $stream=$zip.CreateEntry($entry.Replace('\','/')).Open()
    $writer=[IO.StreamWriter]::new($stream,[Text.Encoding]::Unicode)
    try { $writer.WriteLine(($text.Trim() -replace '\r?\n',"`r`n")) } finally {$writer.Dispose()}
}
try {
    $zip=[IO.Compression.ZipFile]::Open($archive,[IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach($name in 'windhawk.exe','windhawk-x64-helper.exe') {Put-File $name "$Windhawk\$name"}
        Put-Ini 'windhawk.ini' @'
[Storage]
Portable=1
CompilerPath=Compiler
EnginePath=Engine\1.7.3
UIPath=UI
AppDataPath=AppData
'@
        Put-Ini 'Engine\1.7.3\engine.ini' @'
[Storage]
Portable=1
AppDataPath=..\..\AppData\Engine
'@
        foreach($arch in '32','64') {
            foreach($name in 'windhawk.dll','msdia140_windhawk.dll','symsrv_windhawk.dll','symsrv.yes'){
                $path="Engine\1.7.3\$arch\$name"; Put-File $path "$Windhawk\$path"
            }
        }
        # Build from a clean portable distribution, never from a user's AppData.
        $libs="$Windhawk\Compiler\x86_64-w64-mingw32\bin"
        Put-File 'AppData\Engine\Mods\64\libc++.whl' "$libs\libc++.dll"
        Put-File 'AppData\Engine\Mods\64\libunwind.whl' "$libs\libunwind.dll"
        Put-File 'AppData\Engine\Mods\64\windhawk-mod-shim.dll' "$libs\windhawk-mod-shim.dll"
        Put-File "AppData\Engine\Mods\64\$dll" "$root\$dll"
        Put-Ini 'AppData\settings.ini' @'
[Settings]
Language=zh-CN
HideTrayIcon=1
LoggingVerbosity=0
DontAutoShowToolkit=1
DisableToolkitHotkey=1
SafeMode=0
DisableUpdateCheck=1
'@
        Put-Ini 'AppData\Engine\settings.ini' @'
[Settings]
LoggingVerbosity=0
Include=ShellHost.exe
Exclude=*
InjectIntoCriticalProcesses=0
InjectIntoIncompatiblePrograms=0
InjectIntoGames=0
'@
        Put-Ini 'AppData\Engine\Mods\local@quick-brightness.ini' @"
[Mod]
LibraryFileName=$dll
Version=1.0.0
SettingsChangeTime=1
Architecture=x86-64
Include=ShellHost.exe
Disabled=0
LoggingEnabled=0
DebugLoggingEnabled=0

[Settings]
hideStockBrightness=1
panelPosition=aboveSliders
hideUnsupported=0
followInternalBrightness=off
layoutStyle=dropdown
showPerMonitor=1
showMasterBrightness=0
showContrast=0
showMasterContrast=0
showPowerButton=0
showVolume=0
showInputSwitcher=0
scrollStep=5
iconClicks=0
"@
        Put-File 'Source\GPL-3.0.txt' "$Windhawk\UI\resources\app\extensions\windhawk\LICENSE.txt"
        Put-File 'Source\LLVM-LICENSE.txt' "$Windhawk\Compiler\LICENSE.TXT"
        foreach($name in 'quick-brightness.wh.cpp','Tray.cs','Runtime.cs','Displays.cs','Build.ps1','Build-Module.ps1','Icon.py','QuickBrightness.ico','说明.txt'){
            Put-File "Source\$name" "$root\$name"
        }
    } finally {$zip.Dispose()}
    $flags = @('/nologo','/target:winexe','/platform:x64','/optimize+','/codepage:65001',"/win32icon:$root\QuickBrightness.ico",
        '/r:System.IO.Compression.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:Microsoft.CSharp.dll',
        "/resource:$archive,Runtime.zip", "/out:$dest", "$root\Displays.cs", "$root\Runtime.cs", "$root\Tray.cs")
    & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" @flags
    if($LASTEXITCODE){throw 'EXE build failed'}
    Get-Item $dest | Format-List FullName,Length
} finally {
    if((Test-Path -LiteralPath $archive) -and (Resolve-Path -LiteralPath $archive).Path -ceq (Join-Path $PSScriptRoot 'Runtime.zip')){Remove-Item -LiteralPath $archive}
}
