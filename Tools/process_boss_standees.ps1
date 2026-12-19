param(
    [string]$Pattern = "boss_v3_*.png",
    [switch]$Force
)

$ErrorActionPreference = "Stop"
$projectRoot = Split-Path -Parent $PSScriptRoot
$sourceDir = Join-Path $projectRoot "Assets\Resources\Art\Seedream"
$backupDir = Join-Path $projectRoot "Backups\boss-v3-chroma-source"
$scriptPath = Join-Path $PSScriptRoot "cutout_standees.py"

if (-not (Test-Path -LiteralPath $scriptPath)) {
    throw "Missing cutout_standees.py."
}

New-Item -ItemType Directory -Path $backupDir -Force | Out-Null
$files = @(Get-ChildItem -LiteralPath $sourceDir -Filter $Pattern -File)
if ($files.Count -eq 0) {
    throw "No standee images matched $Pattern in $sourceDir."
}

$processed = 0
foreach ($file in $files) {
    $backupPath = Join-Path $backupDir $file.Name
    $inputPath = $file.FullName
    if ($Force -and (Test-Path -LiteralPath $backupPath)) {
        $inputPath = $backupPath
    }
    $args = @(
        $scriptPath,
        "--input", $inputPath,
        "--backup", $backupPath,
        "--output", $file.FullName
    )
    if ($Force) {
        $args += "--force"
    }
    & python @args
    if ($LASTEXITCODE -ne 0) {
        throw "Cutout failed for $($file.Name)."
    }
    $processed += 1
}

Write-Host "PROCESSED $processed standee image(s). Chroma-key sources: $backupDir"
