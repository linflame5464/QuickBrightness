param([Parameter(Mandatory)][string]$Windhawk, [string]$SourcePath = "$PSScriptRoot\..\src\quick-brightness.wh.cpp")
$ErrorActionPreference = 'Stop'
$compiler = "$Windhawk\Compiler\bin\clang++.exe"
$src = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $SourcePath).Path)
function Slice([string]$start,[string]$end) {
    $a = $src.IndexOf($start)
    if ($a -lt 0) { throw "Missing $start" }
    $b = $src.IndexOf($end,$a)
    if ($b -le $a) { throw "Missing $end" }
    $src.Substring($a,$b-$a)
}
# Run the real factory and marker path in an isolated console process. No
# XAML window, compositor, ShellHost modification or monitor writes here.
$program = @'
#include <windows.h>
#include <activation.h>
#include <roapi.h>
#include <winrt/Windows.Foundation.h>
#include <winrt/Windows.Foundation.Collections.h>
#include <algorithm>
#include <cmath>
#include <cstdio>
namespace wf = winrt::Windows::Foundation;
'@
$program += "`n" + (Slice 'constexpr GUID kIID_AnimatedVisualSource2' 'struct IAnimatedIconAbi')
$program += (Slice 'struct IAnimatedVisualSource2Abi' '// XAML controls are composable')
$program += (Slice 'struct SunRange {' 'SunRange g_sunRange;')
$program += (Slice 'winrt::com_ptr<::IInspectable> CreateSystemSun()' 'winrt::com_ptr<::IInspectable> BorrowSystemSun')
$program += @'
int main() {
    winrt::init_apartment(winrt::apartment_type::single_threaded);
    if (!LoadLibraryExW(L"ControlCenter.dll", nullptr, LOAD_LIBRARY_SEARCH_SYSTEM32)) return 2;
    auto sun = CreateSystemSun();
    if (!sun) return 3;
    auto range = ReadSunRange(sun.get());
    winrt::com_ptr<IAnimatedVisualSource2Abi> iface;
    if (FAILED(sun->QueryInterface(kIID_AnimatedVisualSource2, iface.put_void()))) return 4;
    wf::Collections::IMapView<winrt::hstring, double> markers{nullptr};
    if (FAILED(iface->get_Markers(winrt::put_abi(markers))) || !markers) return 5;
    if (markers.Lookup(L"Brightness_at_0") != range.dark || markers.Lookup(L"Brightness_at_100") != range.bright) return 6;
    std::printf("System QA_Brightness markers: %g ... %g\n", range.dark, range.bright);
    for (int level = 0; level <= 100; ++level) {
        double actual = SunProgress(level, range);
        double expected = ((100-level)*range.dark + level*range.bright) / 100.;
        if (std::abs(actual-expected) > 1e-8) return 7;
    }
    if (SunProgress(-5, range) != range.dark || std::abs(SunProgress(105, range) - range.bright) > 1e-8 ||
        std::abs(SunProgress(25, {0.9,0.1}) - 0.7) > 1e-8 || ReadSunRange(nullptr).bright != 1) return 8;
    std::puts("Native source, both markers, 101 levels, clamp, reversed and missing markers: OK");
}
'@
$out = Join-Path $PSScriptRoot 'sun-probe.exe'
if(Test-Path $out){throw 'Unexpected test executable'}
try {
    $program | & $compiler -std=c++23 -static -DUNICODE -D_UNICODE -target x86_64-w64-mingw32 -x c++ - -lruntimeobject -lole32 -loleaut32 -o $out
    if($LASTEXITCODE){throw 'Native probe build failed'}
    & $out
    if($LASTEXITCODE){throw "Native animation test failed: $LASTEXITCODE"}
} finally {
    if ((Test-Path $out) -and (Resolve-Path -LiteralPath $out).Path -ceq (Join-Path $PSScriptRoot 'sun-probe.exe')) {Remove-Item -LiteralPath $out}
}
