param([string]$OutputPath)

$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    throw "Compiler not found: $compiler"
}

$iconPath = Join-Path $PSScriptRoot 'app.ico'
if (-not (Test-Path -LiteralPath $iconPath)) {
    & (Join-Path $PSScriptRoot 'generate_icon.ps1') -OutputPath $iconPath
}

if (-not $OutputPath) {
    $projectRoot = Split-Path -Parent $PSScriptRoot
    $OutputPath = Join-Path $projectRoot '海豚自动暂停.exe'
}

$sources = @(
    'Logger.cs',
    'Config.cs',
    'AutoStartManager.cs',
    'ShortcutLinker.cs',
    'DolphinStateMonitor.cs',
    'GameScanner.cs',
    'DolphinStopper.cs',
    'AutoPauseEngine.cs',
    'UiControls.cs',
    'ProcessPickerDialog.cs',
    'MainForm.cs',
    'TrayApp.cs',
    'SelfTest.cs',
    'Program.cs'
)

Push-Location -LiteralPath $PSScriptRoot
try {
    $argsList = @(
        '/nologo',
        '/target:winexe',
        '/platform:x64',
        '/optimize+',
        '/warn:4',
        '/codepage:65001',
        ("/out:" + $OutputPath),
        '/win32manifest:app.manifest',
        '/win32icon:app.ico',
        '/r:System.dll',
        '/r:System.Core.dll',
        '/r:System.Drawing.dll',
        '/r:System.Windows.Forms.dll',
        '/r:System.Web.Extensions.dll'
    ) + $sources

    & $compiler $argsList
    if ($LASTEXITCODE -ne 0) {
        throw "Build failed with exit code $LASTEXITCODE"
    }
    Write-Host "Build succeeded: $OutputPath"
}
finally {
    Pop-Location
}
