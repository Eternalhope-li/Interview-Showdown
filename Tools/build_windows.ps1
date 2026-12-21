param(
    [string]$UnityPath = $env:UNITY_EDITOR
)

$ErrorActionPreference = "Stop"
& (Join-Path $PSScriptRoot "prepare_content_key.ps1")
$projectRoot = [System.IO.Path]::GetFullPath((Split-Path -Parent $PSScriptRoot))
$buildDirectory = [System.IO.Path]::GetFullPath((Join-Path $projectRoot "Builds\Windows"))
$output = Join-Path $buildDirectory "面试对决.exe"
$logDir = Join-Path $projectRoot "Tools\Logs"
New-Item -ItemType Directory -Path $logDir -Force | Out-Null
$logPath = Join-Path $logDir "build_windows.log"

$projectPrefix = $projectRoot.TrimEnd([System.IO.Path]::DirectorySeparatorChar) +
                 [System.IO.Path]::DirectorySeparatorChar
if (-not $buildDirectory.StartsWith($projectPrefix, [System.StringComparison]::OrdinalIgnoreCase) -or
    [System.IO.Path]::GetFileName($buildDirectory) -ne "Windows") {
    throw "Refusing to clean a build directory outside the project: $buildDirectory"
}

$running = @(Get-Process -Name "面试对决" -ErrorAction SilentlyContinue)
if ($running.Count -gt 0) {
    throw "Close the running game before building: $($running[0].Path)"
}

if ([string]::IsNullOrWhiteSpace($UnityPath)) {
    $candidates = @(
        "E:\2022.3.62f3c1\Editor\Unity.exe",
        "C:\Program Files\Unity\Hub\Editor\2022.3.62f3c1\Editor\Unity.exe",
        "E:\Unity\Hub\Editor\2022.3.62f3c1\Editor\Unity.exe"
    )
    $UnityPath = $candidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
}

if ([string]::IsNullOrWhiteSpace($UnityPath) -or -not (Test-Path -LiteralPath $UnityPath)) {
    throw "Unity 2022.3 LTS editor was not found. Pass -UnityPath <path-to-Unity.exe>."
}

Write-Host "Project: $projectRoot"
Write-Host "Unity:   $UnityPath"
Write-Host "Log:     $logPath"
Write-Host "Output:  $output"

if (Test-Path -LiteralPath $buildDirectory) {
    Write-Host "Cleaning generated Windows build output: $buildDirectory"
    Remove-Item -LiteralPath $buildDirectory -Recurse -Force
}
New-Item -ItemType Directory -Path $buildDirectory -Force | Out-Null

$unityArgs = @(
    "-batchmode",
    "-nographics",
    "-quit",
    "-projectPath", $projectRoot,
    "-executeMethod", "InterviewSimulator.EditorTools.ProjectBuilder.BuildWindows",
    "-logFile", $logPath
)
$process = Start-Process -FilePath $UnityPath -ArgumentList $unityArgs -WindowStyle Hidden -PassThru -Wait

if ($process.ExitCode -ne 0) {
    throw "Unity exited with code $($process.ExitCode). Read $logPath for details."
}

if (-not (Test-Path -LiteralPath $output)) {
    throw "Unity reported success but the build output is missing: $output"
}
$requiredBuildFiles = @(
    $output,
    (Join-Path $buildDirectory "UnityPlayer.dll"),
    (Join-Path $buildDirectory "面试对决_Data\Managed\Assembly-CSharp.dll")
)
foreach ($requiredFile in $requiredBuildFiles) {
    if (-not (Test-Path -LiteralPath $requiredFile)) {
        throw "Windows build is incomplete; missing: $requiredFile"
    }
}

Write-Host "BUILD OK: $output"
