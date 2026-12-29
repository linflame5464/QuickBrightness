#requires -Version 7.3
param([Parameter(Mandatory)][string]$Windhawk)
$ErrorActionPreference = 'Stop'
$Windhawk = (Resolve-Path -LiteralPath $Windhawk).Path
$flags = @('-std=c++23','-O2','-shared','-s','-DUNICODE','-D_UNICODE',
  "-ffile-prefix-map=$($Windhawk.Replace('\','/'))=Windhawk", "-ffile-prefix-map=$Windhawk=Windhawk",
  "-ffile-prefix-map=$($PSScriptRoot.Replace('\','/'))=src", "-ffile-prefix-map=$PSScriptRoot=src",
  '-DWINVER=0x0A00','-D_WIN32_WINNT=0x0A00','-D_WIN32_IE=0x0A00','-DNTDDI_VERSION=0x0A000008',
  '-D__USE_MINGW_ANSI_STDIO=0','-DWH_MOD','-DWH_MOD_ID=L"local@quick-brightness"','-DWH_MOD_VERSION=L"1.0.0"',
  "$Windhawk\Engine\1.7.3\64\windhawk.lib",'-x','c++',"$PSScriptRoot\quick-brightness.wh.cpp",
  '-include','windhawk_api.h','-target','x86_64-w64-mingw32','-Wl,--export-all-symbols,--no-insert-timestamp',
  '-o',"$PSScriptRoot\local@quick-brightness_1.0.0_100001.dll",'-ldxva2','-lole32','-loleaut32','-lwbemuuid','-luuid','-lruntimeobject')
& "$Windhawk\Compiler\bin\clang++.exe" @flags
if ($LASTEXITCODE) {throw 'Module build failed'}
