param(
    [switch]$SkipRestore,
    [switch]$RegenerateIcon
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
Push-Location $root

$dotnetExe = "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe"
if (-not (Test-Path $dotnetExe)) {
    $dotnetExe = (Get-Command dotnet).Source
}

$stdoutFile = $null
$stderrFile = $null

try {
    # Single source of truth for version from SpotlightCursor.csproj
    [xml]$csproj = Get-Content (Join-Path $root "src\SpotlightCursor\SpotlightCursor.csproj")
    $version = ($csproj.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1).Trim()
    if ([string]::IsNullOrWhiteSpace($version)) {
        throw "Could not read <Version> from src\SpotlightCursor\SpotlightCursor.csproj"
    }
    Write-Host "=== Versión detectada: $version ===" -ForegroundColor Cyan

    $iconPath = Join-Path $root "src\SpotlightCursor\Assets\app.ico"
    if ($RegenerateIcon -or -not (Test-Path $iconPath)) {
        Write-Host "=== 1. Generando icono multi-resolución ===" -ForegroundColor Cyan
        & "$PSScriptRoot\generate-icon.ps1"
    }
    else {
        Write-Host "=== 1. Usando icono existente ($iconPath) ===" -ForegroundColor Cyan
    }

    Write-Host "=== 2. Ejecutando pruebas unitarias (Release) ===" -ForegroundColor Cyan
    $testArgs = @('test', 'SpotlightCursor.sln', '-c', 'Release')
    if ($SkipRestore) { $testArgs += '--no-restore' }
    & $dotnetExe @testArgs
    if ($LASTEXITCODE -ne 0) { throw "dotnet test failed with exit code $LASTEXITCODE" }

    Write-Host "=== 3. Publicando aplicación self-contained (win-x64) ===" -ForegroundColor Cyan
    $publishDir = Join-Path $root "publish\win-x64"
    if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
    $pubArgs = @(
        'publish', 'src\SpotlightCursor\SpotlightCursor.csproj',
        '-c', 'Release',
        '-r', 'win-x64',
        '--self-contained', 'true',
        '-o', $publishDir
    )
    if ($SkipRestore) { $pubArgs += '--no-restore' }
    & $dotnetExe @pubArgs
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

    Write-Host "=== 4. Ejecutando --self-test sobre el binario publicado ===" -ForegroundColor Cyan
    $exePath = Join-Path $publishDir "SpotlightCursor.exe"
    $runId = [Guid]::NewGuid().ToString("N")
    $stdoutFile = Join-Path $env:TEMP "sc_selftest_stdout_$runId.txt"
    $stderrFile = Join-Path $env:TEMP "sc_selftest_stderr_$runId.txt"
    $proc = Start-Process -FilePath $exePath -ArgumentList "--self-test" -Wait -PassThru -RedirectStandardOutput $stdoutFile -RedirectStandardError $stderrFile
    if (Test-Path $stdoutFile) { Get-Content $stdoutFile | Write-Host }
    if (Test-Path $stderrFile) {
        $err = Get-Content $stderrFile -Raw
        if (-not [string]::IsNullOrWhiteSpace($err)) { Write-Host $err -ForegroundColor Red }
    }
    if ($proc.ExitCode -ne 0) { throw "SpotlightCursor.exe --self-test failed with exit code $($proc.ExitCode)" }

    Write-Host "=== 5. Creando paquete portable ZIP ===" -ForegroundColor Cyan
    $distDir = Join-Path $root "dist"
    if (-not (Test-Path $distDir)) { New-Item -ItemType Directory -Path $distDir -Force | Out-Null }
    $zipPath = Join-Path $distDir "SpotlightCursor_${version}_Portable_win-x64.zip"
    if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
    Compress-Archive -Path "$publishDir\*" -DestinationPath $zipPath -CompressionLevel Optimal

    Write-Host "=== 6. Compilando instalador Inno Setup ===" -ForegroundColor Cyan
    $isccCandidates = @(
        (Get-Command iscc -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source -ErrorAction SilentlyContinue),
        "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
        "C:\Program Files\Inno Setup 6\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
    ) | Where-Object { $_ -and (Test-Path $_) }

    $iscc = $isccCandidates | Select-Object -First 1
    if (-not $iscc) {
        throw "No se encontró ISCC.exe (Inno Setup 6)."
    }

    & $iscc "/DMyAppVersion=$version" "installer\SpotlightCursor.iss"
    if ($LASTEXITCODE -ne 0) { throw "ISCC.exe failed with exit code $LASTEXITCODE" }

    Write-Host "=== 7. Generando SHA256SUMS.txt ===" -ForegroundColor Cyan
    $setupPath = Join-Path $distDir "SpotlightCursor_Setup_${version}.exe"
    $hashTargets = @($zipPath, $setupPath) | Where-Object { Test-Path $_ }
    $hashLines = foreach ($file in $hashTargets) {
        $h = (Get-FileHash -Path $file -Algorithm SHA256).Hash.ToLowerInvariant()
        "$h  $(Split-Path -Leaf $file)"
    }
    $hashLines | Set-Content -Path (Join-Path $distDir "SHA256SUMS.txt") -Encoding UTF8

    Write-Host "=== BUILD COMPLETADO ===" -ForegroundColor Green
    Get-ChildItem $distDir | Format-Table Name, Length, LastWriteTime -AutoSize
}
finally {
    if ($stdoutFile -and (Test-Path $stdoutFile)) { Remove-Item $stdoutFile -Force -ErrorAction SilentlyContinue }
    if ($stderrFile -and (Test-Path $stderrFile)) { Remove-Item $stderrFile -Force -ErrorAction SilentlyContinue }
    Pop-Location
}
