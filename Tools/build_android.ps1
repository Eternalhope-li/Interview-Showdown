param(
    [string]$UnityPath = $env:UNITY_EDITOR,
    [string]$UnityProjectPath = "D:\InterviewSimulatorBuild",
    [string]$AndroidSdkRoot = "D:\Android",
    [string]$DesktopOutputPath = (Join-Path ([Environment]::GetFolderPath("Desktop")) "面试对决.apk")
)

$ErrorActionPreference = "Stop"
& (Join-Path $PSScriptRoot "prepare_content_key.ps1")
$projectRoot = [System.IO.Path]::GetFullPath((Split-Path -Parent $PSScriptRoot))
$buildDirectory = [System.IO.Path]::GetFullPath((Join-Path $projectRoot "Builds\Android"))
$output = Join-Path $buildDirectory "面试对决.apk"
$logDirectory = Join-Path $projectRoot "Tools\Logs"
New-Item -ItemType Directory -Path $logDirectory -Force | Out-Null
$logPath = Join-Path $logDirectory "build_android.log"

$projectPrefix = $projectRoot.TrimEnd([System.IO.Path]::DirectorySeparatorChar) +
                 [System.IO.Path]::DirectorySeparatorChar
if (-not $buildDirectory.StartsWith($projectPrefix, [System.StringComparison]::OrdinalIgnoreCase) -or
    [System.IO.Path]::GetFileName($buildDirectory) -ne "Android") {
    throw "Refusing to clean a build directory outside the project: $buildDirectory"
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
if (-not (Test-Path -LiteralPath $UnityProjectPath)) {
    throw "ASCII Unity project junction is missing: $UnityProjectPath"
}

$editorDirectory = Split-Path -Parent $UnityPath
$editorInstallRoot = Split-Path -Parent $editorDirectory
$androidPlayerRoot = Join-Path $editorDirectory "Data\PlaybackEngines\AndroidPlayer"
$embeddedSdkRoot = Join-Path $androidPlayerRoot "SDK"
$embeddedNdkRoot = Join-Path $androidPlayerRoot "NDK"
$embeddedJdkRoot = Join-Path $androidPlayerRoot "OpenJDK"

foreach ($requiredPath in @(
    $androidPlayerRoot,
    (Join-Path $embeddedJdkRoot "bin\java.exe"),
    (Join-Path $embeddedNdkRoot "source.properties"),
    (Join-Path $embeddedSdkRoot "platform-tools\adb.exe")
)) {
    if (-not (Test-Path -LiteralPath $requiredPath)) {
        throw "Android build dependency is missing: $requiredPath"
    }
}

if (-not (Test-Path -LiteralPath $AndroidSdkRoot)) {
    throw "Android SDK directory was not found: $AndroidSdkRoot"
}

$env:JAVA_HOME = $embeddedJdkRoot
$env:ANDROID_HOME = $AndroidSdkRoot
$env:ANDROID_SDK_ROOT = $AndroidSdkRoot
$env:ANDROID_NDK_HOME = $embeddedNdkRoot
$env:ANDROID_NDK_ROOT = $embeddedNdkRoot

Write-Host "Project:  $projectRoot"
Write-Host "UnityProject: $UnityProjectPath"
Write-Host "Unity:    $UnityPath"
Write-Host "Android:  $AndroidSdkRoot"
Write-Host "Log:      $logPath"
Write-Host "Output:   $output"

if (Test-Path -LiteralPath $buildDirectory) {
    Write-Host "Cleaning generated Android build output: $buildDirectory"
    Remove-Item -LiteralPath $buildDirectory -Recurse -Force
}
New-Item -ItemType Directory -Path $buildDirectory -Force | Out-Null

$unityArgs = @(
    "-batchmode",
    "-nographics",
    "-quit",
    "-buildTarget", "Android",
    "-projectPath", $UnityProjectPath,
    "-executeMethod", "InterviewSimulator.EditorTools.ProjectBuilder.BuildAndroid",
    "-logFile", $logPath
)
$process = Start-Process -FilePath $UnityPath -ArgumentList $unityArgs -WindowStyle Hidden -PassThru -Wait

if ($process.ExitCode -ne 0) {
    throw "Unity exited with code $($process.ExitCode). Read $logPath for details."
}

if (-not (Test-Path -LiteralPath $output)) {
    throw "Unity reported success but the APK is missing: $output"
}

$apk = Get-Item -LiteralPath $output
if ($apk.Length -lt 1MB) {
    throw "Generated APK is unexpectedly small ($($apk.Length) bytes): $output"
}

$desktopDirectory = Split-Path -Parent $DesktopOutputPath
New-Item -ItemType Directory -Path $desktopDirectory -Force | Out-Null
Copy-Item -LiteralPath $output -Destination $DesktopOutputPath -Force

$hash = (Get-FileHash -LiteralPath $DesktopOutputPath -Algorithm SHA256).Hash
Write-Host "Desktop APK: $DesktopOutputPath"
Write-Host "APK size:    $([math]::Round($apk.Length / 1MB, 2)) MB"
Write-Host "SHA-256:     $hash"
Write-Host "BUILD OK: $DesktopOutputPath"
