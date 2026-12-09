param(
    [switch]$Test
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$srcDir = Join-Path $root 'src'
$distDir = Join-Path $root 'dist'
$testDir = Join-Path $root 'tests'

$fxDir = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fxDir 'csc.exe'

if (-not (Test-Path $csc)) {
    throw "Could not find C# compiler at $csc"
}

if (-not (Test-Path $distDir)) {
    New-Item -ItemType Directory -Path $distDir | Out-Null
}

$outExe = Join-Path $distDir 'MagnetPC.exe'
$manifest = Join-Path $srcDir 'app.manifest'
$iconPath = Join-Path (Join-Path $root 'assets') 'MagnetPC.ico'

$sourceFiles = @(
    (Join-Path $srcDir 'NativeMethods.cs'),
    (Join-Path $srcDir 'Models.cs'),
    (Join-Path $srcDir 'LayoutCalculator.cs'),
    (Join-Path $srcDir 'KeyboardHookManager.cs'),
    (Join-Path $srcDir 'WindowManager.cs'),
    (Join-Path $srcDir 'StartupManager.cs'),
    (Join-Path $srcDir 'IconFactory.cs'),
    (Join-Path $srcDir 'EditShortcutDialog.cs'),
    (Join-Path $srcDir 'SettingsForm.cs'),
    (Join-Path $srcDir 'TrayApplicationContext.cs'),
    (Join-Path $srcDir 'Program.cs')
)

Write-Host 'Building MagnetPC.exe...'
$compileArgs = @(
    '/nologo',
    '/target:winexe',
    '/optimize+',
    '/platform:anycpu',
    "/win32manifest:$manifest",
    "/out:$outExe",
    '/reference:System.dll',
    '/reference:System.Core.dll',
    '/reference:System.Drawing.dll',
    '/reference:System.Windows.Forms.dll',
    '/reference:System.Runtime.Serialization.dll',
    '/reference:System.Xml.dll'
)
if (Test-Path $iconPath) {
    $compileArgs += "/win32icon:$iconPath"
    $compileArgs += "/resource:$iconPath,MagnetPC.AppIcon.ico"
}
$compileArgs += $sourceFiles

& $csc @compileArgs
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

Write-Host "Built: $outExe"

if ($Test) {
    $testExe = Join-Path $distDir 'MagnetPCTests.exe'
    $testSources = @(
        (Join-Path $srcDir 'NativeMethods.cs'),
        (Join-Path $srcDir 'Models.cs'),
        (Join-Path $srcDir 'LayoutCalculator.cs'),
        (Join-Path $srcDir 'KeyboardHookManager.cs'),
        (Join-Path $testDir 'LayoutCalculatorTests.cs')
    )

    Write-Host 'Building and running unit tests...'
    $testArgs = @(
        '/nologo',
        '/target:exe',
        '/platform:anycpu',
        "/out:$testExe",
        '/reference:System.dll',
        '/reference:System.Core.dll',
        '/reference:System.Runtime.Serialization.dll',
        '/reference:System.Xml.dll'
    ) + $testSources

    & $csc @testArgs
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }

    & $testExe
    $testExit = $LASTEXITCODE
    Remove-Item $testExe -ErrorAction SilentlyContinue
    if ($testExit -ne 0) {
        exit $testExit
    }
}
