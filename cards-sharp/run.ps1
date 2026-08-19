# Builds and runs the game without a .NET SDK.
#
# There is no dotnet SDK here, but Unity ships a full C# compiler and the
# machine has .NET runtimes. We borrow both. Unity itself is never started.
#
#   run.cmd               window with buttons  (default)
#   run.cmd --console     text version
#   run.cmd --selftest    rules self-test
#   run.cmd --server      table with no player, waits for guests
#   run.cmd --build       compile only, do not start

param([Parameter(ValueFromRemainingArguments = $true)] $GameArgs)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$q = [char]34

$mode = 'gui'
$buildOnly = $false
foreach ($arg in $GameArgs) {
    if ($arg -eq '--console') { $mode = 'console' }
    if ($arg -eq '--selftest') { $mode = 'selftest' }
    if ($arg -eq '--server') { $mode = 'server' }    # table with no player
    if ($arg -eq '--build') { $buildOnly = $true }   # compile, do not run
}

# --- compiler from Unity ---
$hub = 'C:\Program Files\Unity\Hub\Editor'
if (-not (Test-Path $hub)) { Write-Host "Unity not found at $hub" -ForegroundColor Red; exit 1 }
$editor = Get-ChildItem $hub -Directory | Sort-Object Name -Descending | Select-Object -First 1
$data = Join-Path $editor.FullName 'Editor\Data'
$csc = Join-Path $data 'DotNetSdkRoslyn\csc.dll'
$cscHost = Join-Path $data 'NetCoreRuntime\dotnet.exe'
foreach ($tool in @($csc, $cscHost)) {
    if (-not (Test-Path $tool)) { Write-Host "missing: $tool" -ForegroundColor Red; exit 1 }
}

# --- runtime to run on ---
$runner = 'C:\Program Files\dotnet\dotnet.exe'
$core = 'C:\Program Files\dotnet\shared\Microsoft.NETCore.App'
$desktop = 'C:\Program Files\dotnet\shared\Microsoft.WindowsDesktop.App'

function Newest($path) {
    if (-not (Test-Path $path)) { return $null }
    (Get-ChildItem $path -Directory | Sort-Object Name -Descending | Select-Object -First 1)
}

$coreVer = Newest $core
if (-not $coreVer) { Write-Host 'no .NET runtime found' -ForegroundColor Red; exit 1 }

if ($mode -eq 'gui') {
    $desktopVer = Newest $desktop
    if (-not $desktopVer) {
        Write-Host 'Windows Desktop runtime is missing - falling back to the text version.' -ForegroundColor Yellow
        $mode = 'console'
    }
}

# --- sources ---
# Each mode has its own entry point, so the other shells stay out of the build.
$all = Get-ChildItem $root -Recurse -Filter *.cs
$sources = $all | Where-Object {
    if ($mode -eq 'gui') { $_.FullName -notmatch '\\Console\\' -and $_.FullName -notmatch '\\Server\\' }
    elseif ($mode -eq 'server') { $_.FullName -notmatch '\\Gui\\' -and $_.FullName -notmatch '\\Console\\' }
    else { $_.FullName -notmatch '\\Gui\\' -and $_.FullName -notmatch '\\Server\\' }
} | ForEach-Object { $_.FullName }

# --- references: only managed assemblies, the folders also hold native dlls ---
$pattern = '^(System\.|netstandard\.dll$|mscorlib\.dll$|Microsoft\.Win32\.|Microsoft\.CSharp\.dll$|Microsoft\.VisualBasic\.dll$|WindowsBase\.dll$|Accessibility\.dll$)'
$refs = Get-ChildItem $coreVer.FullName -Filter *.dll |
        Where-Object { $_.Name -match $pattern -and $_.Name -notlike '*.Native.dll' } |
        ForEach-Object { $_.FullName }

if ($mode -eq 'gui') {
    $refs += Get-ChildItem $desktopVer.FullName -Filter *.dll |
             Where-Object { $_.Name -match $pattern -and $_.Name -notlike '*.Native.dll' } |
             ForEach-Object { $_.FullName }
}

$outDir = Join-Path $root 'build'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$name = if ($mode -eq 'gui') { 'CardsGui' } elseif ($mode -eq 'server') { 'CardsServer' } else { 'Cards' }
$out = Join-Path $outDir "$name.dll"

$lines = @(($(if ($mode -eq 'gui') { '-target:winexe' } else { '-target:exe' })),
           '-nostdlib+', '-noconfig', '-langversion:latest',
           ('-out:' + $q + $out + $q), '-nowarn:0169,0649,0414,0067,8632')
foreach ($r in $refs) { $lines += ('-r:' + $q + $r + $q) }
foreach ($s in $sources) { $lines += ($q + $s + $q) }

$rsp = Join-Path $outDir "$name.rsp"
Set-Content -Path $rsp -Value $lines -Encoding UTF8

Write-Host "compiling $($sources.Count) files ($mode) with $($editor.Name) ..." -ForegroundColor DarkGray
& $cscHost $csc ('@' + $rsp)
if ($LASTEXITCODE -ne 0) { Write-Host 'compile failed' -ForegroundColor Red; exit 1 }

# --- runtimeconfig so the app knows which runtime to ask for ---
$coreShort = ($coreVer.Name -split '\.')[0] + '.0.0'
if ($mode -eq 'gui') {
    $desktopShort = ($desktopVer.Name -split '\.')[0] + '.0.0'
    $config = '{"runtimeOptions":{"tfm":"net' + ($coreVer.Name -split '\.')[0] +
              '.0","frameworks":[{"name":"Microsoft.NETCore.App","version":"' + $coreShort +
              '"},{"name":"Microsoft.WindowsDesktop.App","version":"' + $desktopShort + '"}]}}'
} else {
    $config = '{"runtimeOptions":{"tfm":"net' + ($coreVer.Name -split '\.')[0] +
              '.0","framework":{"name":"Microsoft.NETCore.App","version":"' + $coreShort + '"}}}'
}
Set-Content -Path (Join-Path $outDir "$name.runtimeconfig.json") -Value $config -Encoding UTF8

if ($buildOnly) { Write-Host 'build ok' -ForegroundColor Green; exit 0 }

$passOn = @($GameArgs | Where-Object { $_ -ne '--console' })
& $runner $out $passOn
exit $LASTEXITCODE
