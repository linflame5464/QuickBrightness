param([Parameter(Mandatory)][string]$Windhawk, [string]$SourcePath = "$PSScriptRoot\..\src\quick-brightness.wh.cpp")
$ErrorActionPreference = 'Stop'
$compiler = "$Windhawk\Compiler\bin\clang++.exe"
$source = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $SourcePath).Path)
$start = $source.IndexOf('struct TrackEdges {')
if ($start -lt 0) { throw 'Alignment helper not found' }
$end = $source.IndexOf('// Cached template parts', $start)
if ($end -le $start) { throw 'Alignment helper end not found' }
$program = "#include <optional>`n#include <cmath>`n#include <cassert>`n#include <cstdio>`n" + $source.Substring($start, $end - $start) + @'
int main() {
    int cases = 0, icons = 0;
    // Screenshot regression: 20px speaker at x=31, 25px sun, track at x=71.
    // The user's native reference on the other screen has center 63, rail 99.
    const auto check = [](TrackEdges speaker, double sunWidth, double rail, double center) {
        const double slot = CenteredSlotLeft(speaker, sunWidth);
        assert(std::abs(slot + sunWidth / 2 - center) < 1e-6);
        const double gap = rail - slot - sunWidth;
        assert(gap > 0 && std::abs(slot + sunWidth + gap - rail) < 1e-6);
    };
    check({31, 51}, 25, 71, 41);
    check({51, 75}, 30, 99, 63);
    check({16, 66}, 25, 71, 41);
    // Keep the same slider while switching scales to catch cumulative drift.
    double marginL = 0, marginR = 0;
    for (double scale : {1., 1.1, 1.25, 1.375, 1.5, 1.75, 2., 2.25, 3., 1.25, 1.}) {
        // Independent of rail offsets: different icon widths, row heights,
        // and subpixel positions must all converge without moving either rail.
        for (double speakerWidth : {16., 18., 20., 24.}) {
            for (int delta = -4; delta <= 4; ++delta) {
                const double x = 22 + speakerWidth / 2 + delta / scale;
                check({x - speakerWidth / 2, x + speakerWidth / 2}, 20, 56, x);
                const IconCenter sun{32, 160 + 0.5 / scale};
                const auto move = IconOffset({x, 211}, sun, 212, 160, scale, 20);
                assert(std::abs((sun.x + move.x - x) * scale) <= 0.25001);
                assert(std::abs((sun.y + move.y - 159) * scale) <= 0.25001);
                const auto again = IconOffset({x, 211}, sun, 212, 160, scale, 20);
                assert(again.x == move.x && again.y == move.y);
                ++icons;
            }
        }
        for (int l = -4; l <= 4; ++l) for (int r = -4; r <= 4; ++r) {
            const TrackEdges target{std::round(56 * scale)/scale, std::round(300 * scale)/scale};
            auto layout = [&] {
                return TrackEdges{target.left + (l + std::round(marginL * scale))/scale,
                                  target.right + (r - std::round(marginR * scale))/scale};
            };
            const auto d = TrackCorrection(target, layout(), scale);
            assert(d);
            marginL += d->left;
            marginR += d->right;
            for (int i = 0; i < 10; ++i) {
                const auto next = TrackCorrection(target, layout(), scale);
                assert(next && next->left == 0 && next->right == 0);
            }
            ++cases;
        }
    }
    assert(!TrackCorrection({0, 0}, {0, 100}, 1));
    assert(!TrackCorrection({0, 100}, {0, 100}, 0));
    assert(!TrackCorrection({0, 100}, {0, 2}, 1));
    assert(!TrackCorrection({0, 100}, {0, NAN}, 1));
    assert(IconOffset({450, 0}, {32, 0}, 0, 0, 1, 20).x == 0);
    assert(IconOffset({32, 20}, {32, 40}, 20, 40, 1.25, 20).x == 0);
    assert(IconOffset({32, 20}, {32, 40}, 20, 40, 1.25, 20).y == 0);
    std::printf("Passed: %d rail cases, %d icon cases and input guards.\n", cases, icons);
}
'@
$file = Join-Path $PSScriptRoot 'alignment-test.exe'
if (Test-Path -LiteralPath $file) { throw 'Test output already exists' }
try {
    $program | & $compiler -std=c++23 -static -target x86_64-w64-mingw32 -x c++ - -o $file
    if ($LASTEXITCODE) { throw 'Test build failed' }
    & $file
    if ($LASTEXITCODE) { throw 'Alignment tests failed' }
} finally {
    if ((Test-Path -LiteralPath $file) -and (Resolve-Path -LiteralPath $file).Path -ceq (Join-Path $PSScriptRoot 'alignment-test.exe')) {
        Remove-Item -LiteralPath $file
    }
}
