$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing.Common

$projectRoot = Split-Path -Parent $PSScriptRoot
$dataPath = Join-Path $projectRoot "Assets\InterviewContent\resumes.json"
$artDir = Join-Path $projectRoot "Assets\Resources\Art\Seedream"
$manifestPath = Join-Path $PSScriptRoot "seedream-assets.json"
$manifest = Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json

$coreAssemblyPath = Join-Path $projectRoot "Assets\Scripts\Core\InterviewSimulator.Core.asmdef"
$persistenceAssemblyPath = Join-Path $projectRoot "Assets\Scripts\Persistence\InterviewSimulator.Persistence.asmdef"
if (-not (Test-Path -LiteralPath $coreAssemblyPath) -or -not (Test-Path -LiteralPath $persistenceAssemblyPath)) {
    throw "Required Core or Persistence assembly boundary is missing."
}
$coreAssembly = Get-Content -LiteralPath $coreAssemblyPath -Raw -Encoding UTF8 | ConvertFrom-Json
$persistenceAssembly = Get-Content -LiteralPath $persistenceAssemblyPath -Raw -Encoding UTF8 | ConvertFrom-Json
if ($coreAssembly.noEngineReferences -ne $true -or @($coreAssembly.references).Count -ne 0) {
    throw "Core assembly must not reference UnityEngine or another assembly."
}
if (@($persistenceAssembly.references) -cnotcontains "InterviewSimulator.Core" -or
    @($persistenceAssembly.references).Count -ne 1) {
    throw "Persistence assembly must depend only on InterviewSimulator.Core."
}
$coreUnityReferences = @(Get-ChildItem -LiteralPath (Join-Path $projectRoot "Assets\Scripts\Core") -Filter "*.cs" -File |
    Select-String -Pattern "^\s*using\s+UnityEngine\b")
if ($coreUnityReferences.Count -gt 0) {
    throw "Core source contains a UnityEngine dependency: $($coreUnityReferences[0].Path):$($coreUnityReferences[0].LineNumber)."
}

$settingsUiPath = Join-Path $projectRoot "Assets\Scripts\UI\InterviewApp.Settings.cs"
if (-not (Test-Path -LiteralPath $settingsUiPath)) {
    throw "Missing split settings UI partial: InterviewApp.Settings.cs."
}
$settingsUiText = Get-Content -LiteralPath $settingsUiPath -Raw -Encoding UTF8
if ($settingsUiText -notmatch "ResetConfirmOverlayName" -or $settingsUiText -notmatch "TryOpenResetConfirm") {
    throw "Settings UI must own the reset confirmation overlay."
}
if ($settingsUiText -notmatch "DisplayResolutionOptions" -or $settingsUiText -notmatch "FullScreenWindow") {
    throw "Settings UI must map resolution presets and fullscreen mode."
}
$appText = Get-Content -LiteralPath (Join-Path $projectRoot "Assets\Scripts\UI\InterviewApp.cs") -Raw -Encoding UTF8
if ($appText -notmatch "TryOpenResetConfirm") {
    throw "Title screen reset entry must route through the confirmation flow."
}
if ($appText -notmatch "TryOpenExitRunConfirm" -or
    $settingsUiText -notmatch "ExitRunConfirmOverlayName" -or
    $settingsUiText -notmatch "ConfirmExitRun" -or
    $appText -match 'UiFactory\.Button\(bar, "Exit"[^\r\n]+ShowTitle' -or
    $appText -match 'UiFactory\.Button\(bar, "Exit"[^\r\n]+ShowCampaign') {
    throw "Active interview exit paths must route through the in-run confirmation overlay."
}
if ($appText -notmatch 'Application\.runInBackground\s*=\s*false' -or
    $appText -notmatch 'Resources\.Load<Font>\("Fonts/NotoSansCJKsc-Regular"\)') {
    throw "Application focus policy or bundled Chinese font loading is missing."
}
if ($appText -notmatch "TitleDossier" -or $appText -notmatch "TitleHeroMotion" -or $appText -notmatch "BattleAtmosphereLayer") {
    throw "Title composition and isolated battle atmosphere layers are missing."
}
if ($appText -notmatch "ResumeLandingEcho" -or
    $appText -notmatch "ClashCardAfterimage" -or
    $appText -notmatch "sealSettleWave" -or
    $appText -notmatch "speedLineCount" -or
    $appText -notmatch "burstRayCount" -or
    $appText -notmatch "debrisCount") {
    throw "Resume flight, clash choreography or quality-tiered effects are missing."
}
$projectBuilderText = Get-Content -LiteralPath (Join-Path $projectRoot "Assets\Editor\ProjectBuilder.cs") -Raw -Encoding UTF8
if ($projectBuilderText -notmatch "PlayerSettings\.forceSingleInstance\s*=\s*true" -or
    $projectBuilderText -notmatch "PlayerSettings\.runInBackground\s*=\s*false" -or
    $projectBuilderText -notmatch "PlayerSettings\.SetIconsForTargetGroup" -or
    $projectBuilderText -notmatch "IconKind\.Application") {
    throw "Windows player hardening settings are missing from ProjectBuilder."
}
$buildScriptText = Get-Content -LiteralPath (Join-Path $projectRoot "Tools\build_windows.ps1") -Raw -Encoding UTF8
if ($buildScriptText -notmatch 'Get-Process -Name "面试对决"' -or
    $buildScriptText -notmatch 'Remove-Item -LiteralPath \$buildDirectory -Recurse -Force' -or
    $buildScriptText -notmatch 'UnityPlayer\.dll' -or
    $buildScriptText -notmatch 'Assembly-CSharp\.dll') {
    throw "Windows build script must reject running builds, clean project-local output and verify core build files."
}
$uiFactoryPath = Join-Path $projectRoot "Assets\Scripts\UI\UiFactory.cs"
$uiFactoryText = Get-Content -LiteralPath $uiFactoryPath -Raw -Encoding UTF8
foreach ($requiredPattern in @("musicUpdating", "activeGhostCount", "ghostLifetime", "targetProgress", "HoverPreviewRelay", "ResumeAfterDrag", "UiExitMotion", "UiFadeIn", "ToggleButtonVisual", "TitleHeroMotion")) {
    if ($uiFactoryText -notmatch $requiredPattern) {
        throw "Runtime fluidity guard is missing from UiFactory: $requiredPattern"
    }
}
if ($settingsUiText -notmatch "SyncSettingsOverlay" -or
    $settingsUiText -notmatch "settingsOptionVisuals" -or
    $settingsUiText -notmatch "UiFactory\.DismissOverlay") {
    throw "Settings panel must update controls in place instead of rebuilding the overlay."
}
$resolutionPath = Join-Path $projectRoot "Assets\Scripts\Core\DisplayResolutionOptions.cs"
if (-not (Test-Path -LiteralPath $resolutionPath)) {
    throw "Missing Core resolution preset policy."
}
$profilePath = Join-Path $projectRoot "Assets\Scripts\Core\PlayerProfile.cs"
$profileText = Get-Content -LiteralPath $profilePath -Raw -Encoding UTF8
if ($profileText -notmatch "CurrentSchemaVersion\s*=\s*2" -or $profileText -notmatch "TryMigrateToCurrent") {
    throw "Player profile must stay on schema v2 with explicit migration."
}

$brandingDirectory = Join-Path $projectRoot "Assets\Art\Branding"
$expectedIcons = @{
    "app_icon_1024.png" = 1024
    "app_icon.png" = 512
    "app_icon_256.png" = 256
    "app_icon_128.png" = 128
    "app_icon_96.png" = 96
    "app_icon_64.png" = 64
    "app_icon_48.png" = 48
    "app_icon_32.png" = 32
    "app_icon_24.png" = 24
    "app_icon_16.png" = 16
}
foreach ($entry in $expectedIcons.GetEnumerator()) {
    $iconPath = Join-Path $brandingDirectory $entry.Key
    if (-not (Test-Path -LiteralPath $iconPath)) {
        throw "Missing Windows application icon: $iconPath"
    }
    $iconImage = [System.Drawing.Image]::FromFile($iconPath)
    try {
        if ($iconImage.Width -ne $entry.Value -or $iconImage.Height -ne $entry.Value) {
            throw "Application icon has the wrong dimensions: $($entry.Key) is $($iconImage.Width)x$($iconImage.Height), expected $($entry.Value)x$($entry.Value)."
        }
    } finally {
        $iconImage.Dispose()
    }
    $iconMetaText = Get-Content -LiteralPath ($iconPath + ".meta") -Raw -Encoding UTF8
    if ($iconMetaText -notmatch "(?m)^\s+enableMipMap: 0\r?$" -or
        $iconMetaText -notmatch "(?m)^\s+nPOTScale: 0\r?$" -or
        $iconMetaText -notmatch "(?m)^\s+textureCompression: 0\r?$" -or
        $iconMetaText -notmatch "(?m)^\s+compressionQuality: 100\r?$") {
        throw "Windows application icon must preserve exact dimensions and lossless color: $iconPath.meta"
    }
}

$fontManifestPath = Join-Path $projectRoot "Docs\font-assets.json"
if (-not (Test-Path -LiteralPath $fontManifestPath)) {
    throw "Missing bundled font manifest."
}
$fontManifest = Get-Content -LiteralPath $fontManifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
$fontLicensePath = Join-Path $projectRoot $fontManifest.licensePath
if (-not (Test-Path -LiteralPath $fontLicensePath)) {
    throw "Bundled font or its license record is missing."
}
$actualFontLicenseHash = (Get-FileHash -LiteralPath $fontLicensePath -Algorithm SHA256).Hash.ToLowerInvariant()
if ($actualFontLicenseHash -ne $fontManifest.licenseSha256 -or
    $fontManifest.license -ne "SIL Open Font License 1.1") {
    throw "Bundled Chinese font license identity does not match."
}
$fontEntries = @(
    @{ Resource = $fontManifest.resource; Sha256 = $fontManifest.fontSha256; Label = "Regular" },
    @{ Resource = $fontManifest.boldResource; Sha256 = $fontManifest.boldFontSha256; Label = "Bold" }
)
foreach ($fontEntry in $fontEntries) {
    if ([string]::IsNullOrWhiteSpace($fontEntry.Resource) -or [string]::IsNullOrWhiteSpace($fontEntry.Sha256)) {
        throw "Bundled Chinese $($fontEntry.Label) font record is incomplete."
    }
    $fontPath = Join-Path $projectRoot $fontEntry.Resource
    if (-not (Test-Path -LiteralPath $fontPath)) {
        throw "Bundled Chinese $($fontEntry.Label) font is missing: $fontPath"
    }
    $fontBytes = [System.IO.File]::ReadAllBytes($fontPath)
    if ($fontBytes.Length -lt 4 -or [System.Text.Encoding]::ASCII.GetString($fontBytes, 0, 4) -ne "OTTO") {
        throw "Bundled Chinese $($fontEntry.Label) font is not a valid OpenType font."
    }
    $actualFontHash = (Get-FileHash -LiteralPath $fontPath -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($actualFontHash -ne $fontEntry.Sha256) {
        throw "Bundled Chinese $($fontEntry.Label) font bytes do not match its manifest identity."
    }
}
$fontLicenseText = Get-Content -LiteralPath $fontLicensePath -Raw -Encoding UTF8
if ($fontLicenseText -notmatch "SIL Open Font License" -or
    $fontLicenseText -notmatch "Version 1\.1") {
    throw "Bundled font license snapshot does not declare SIL OFL 1.1."
}

$coreTestPath = Join-Path $PSScriptRoot "test_core.ps1"
$coreTestText = Get-Content -LiteralPath $coreTestPath -Raw -Encoding UTF8
if ($coreTestText -notmatch "DisplayResolutionOptions\.cs") {
    throw "Core tests must compile the display resolution policy."
}

$data = Get-Content -LiteralPath $dataPath -Raw -Encoding UTF8 | ConvertFrom-Json
if ($data.Items.Count -ne 8) {
    throw "Expected 8 resumes, found $($data.Items.Count)."
}

$questionCount = 0
$portraits = @()
foreach ($resume in $data.Items) {
    foreach ($field in @("Id", "Role", "Company", "Candidate", "Summary", "Gap", "CandidatePortrait", "InterviewerPortrait", "InterviewerName")) {
        if ([string]::IsNullOrWhiteSpace($resume.$field)) {
            throw "Resume $($resume.Id) has an empty $field."
        }
    }
    if ($resume.Questions.Count -ne 12) {
        throw "Resume $($resume.Id) has $($resume.Questions.Count) questions; expected 12."
    }
    if ($resume.Original.Count -lt 4) {
        throw "Resume $($resume.Id) has fewer than 4 resume entries."
    }
    $negativeClaims = @("不会", "没做过", "未参与", "正在入门", "不擅长", "缺少", "短板")
    $displayClaims = @($resume.Summary) + @($resume.Skills) + @($resume.Original | ForEach-Object { $_.Text })
    foreach ($claim in $displayClaims) {
        foreach ($negative in $negativeClaims) {
            if ($claim.Contains($negative)) {
                throw "Resume $($resume.Id) exposes a negative capability claim in its displayed resume: '$claim' contains '$negative'."
            }
        }
    }
    $topics = @{}
    $portraits += $resume.CandidatePortrait
    $portraits += $resume.InterviewerPortrait
    foreach ($question in $resume.Questions) {
        $questionCount += 1
        foreach ($field in @("CheckPoint", "EvidenceLine", "Challenge")) {
            if ([string]::IsNullOrWhiteSpace($question.$field)) { throw "Missing $field in $($question.Topic)" }
        }
        if ([string]::IsNullOrWhiteSpace($question.Topic) -or $topics.ContainsKey($question.Topic)) {
            throw "Resume $($resume.Id) has an empty or duplicate question topic: '$($question.Topic)'."
        }
        $topics[$question.Topic] = $true
        if (@("", "edu", "exp1", "exp2", "skill") -cnotcontains $question.Target) {
            throw "Resume $($resume.Id), question '$($question.Topic)' has an unsupported Target '$($question.Target)'."
        }
        if (@(0, 1, 2) -notcontains $question.Honest.Kind -or
            $question.Polish.Kind -ne 1 -or
            $question.Stretch.Kind -ne 2) {
            throw "Resume $($resume.Id), question '$($question.Topic)' has invalid answer kinds."
        }
        foreach ($option in @($question.Honest, $question.Polish, $question.Stretch)) {
            foreach ($field in @("Text", "Reply", "Feedback")) {
                if ([string]::IsNullOrWhiteSpace($option.$field)) {
                    throw "Resume $($resume.Id), question '$($question.Topic)' has an empty $field."
                }
            }
        }
    }
}

if ($questionCount -ne 96) {
    throw "Expected 96 questions across all resumes, found $questionCount."
}

$cases = @(Get-Content (Join-Path $projectRoot "Assets/InterviewContent/cases.json") -Raw -Encoding UTF8 | ConvertFrom-Json)
if ($cases.Count -ne 136) { throw "Expected 136 additional candidate records." }
$lookup = @{}
foreach ($case in $cases) {
    foreach ($field in "Id","Family","Candidate","Record","Project","Task","Metric","Caveat","Prompt","Plan","Background","Education","City","Company","Period","Employer","Position","Expertise","Partner","Portrait","Test","Trap","Clue","Dilemma","Action","Shortcut") {
        if ([string]::IsNullOrWhiteSpace($case.$field)) { throw "Missing $field for $($case.Id)" }
    }
    if ($lookup.ContainsKey($case.Id) -or $case.Id -in $data.Items.Id) { throw "Duplicate ID: $($case.Id)" }
    $lookup[$case.Id] = $case
    $portraits += $case.Portrait
}
foreach ($resume in $data.Items) {
    if (@($cases | Where-Object Family -eq $resume.Id).Count -ne 8) { throw "Invalid pool for $($resume.Id)" }
}
foreach ($track in "teacher","accounting","food", "hotel", "logistics", "factory", "retail", "farm") {
    if (@($cases | Where-Object Family -eq $track).Count -ne 9) { throw "Invalid pool for $track" }
}
foreach ($case in $cases) {
    $paired = $lookup[$case.Partner]
    if (!$paired -or $paired.Family -ne $case.Family -or $paired.Record -eq $case.Record) { throw "Invalid partner project: $($case.Id)" }
}
# The editor also checks these titles against JobCatalog when building a player.
$roleBank = Get-Content -LiteralPath (Join-Path $projectRoot "Assets/InterviewContent/drills.json") -Raw -Encoding UTF8 | ConvertFrom-Json
$roles = @($roleBank.PSObject.Properties)
if ($roles.Count -ne 192) { throw "Expected 192 role banks, found $($roles.Count)." }
$uniqueFields = @{}
foreach ($field in @("Situation", "Probe")) {
    $uniqueFields[$field] = [System.Collections.Generic.HashSet[string]]::new()
}
foreach ($role in $roles) {
    if ($role.Name.StartsWith("@") -or @($role.Value).Count -lt 3) {
        throw "Expected at least three dedicated drills for $($role.Name)."
    }
    foreach ($drill in $role.Value) {
        if ($null -ne $drill.Related) { throw "Shared drill reference in $($role.Name)." }
        foreach ($field in @("Situation", "Probe", "Action", "Alternative", "Check", "Proxy")) {
            $line = ([string]$drill.$field).Trim().TrimEnd([char]0xff1f, [char]63)
            if (!$line -or ($uniqueFields.ContainsKey($field) -and !$uniqueFields[$field].Add($line))) {
                throw "Missing or repeated $field in $($role.Name) / $line"
            }
        }
    }
}
Write-Host "ROLE DATA OK: $($roles.Count) roles, $($uniqueFields.Situation.Count) unique drills and probes."
Write-Host "CASE DATA OK: 136 linked profiles plus 8 base resumes across 16 tracks."
$pngFiles = @(Get-ChildItem -LiteralPath $artDir -Filter "*.png" -File)
if ($manifest.Count -lt 1) {
    throw "Seedream manifest is empty."
}
if ($pngFiles.Count -ne $manifest.Count) {
    throw "Expected $($manifest.Count) Seedream PNG files from the manifest, found $($pngFiles.Count)."
}
foreach ($portrait in $portraits) {
    if (-not (Test-Path -LiteralPath (Join-Path $artDir ($portrait + ".png")))) {
        throw "Missing portrait: $portrait.png"
    }
}

$dimensions = @()
foreach ($png in $pngFiles) {
    $image = [System.Drawing.Image]::FromFile($png.FullName)
    try {
        $dimensions += "$($png.BaseName):$($image.Width)x$($image.Height)"
        if ($image.Width -lt 1024 -or $image.Height -lt 1024) {
            throw "Image is below the delivery size: $($png.Name)"
        }
    } finally {
        $image.Dispose()
    }
    $metaText = Get-Content -LiteralPath ($png.FullName + ".meta") -Raw -Encoding UTF8
    if ($metaText -notmatch "(?m)^\s+enableMipMap: 0\r?$" -or
        $metaText -notmatch "(?m)^\s+textureCompression: 0\r?$" -or
        $metaText -notmatch "(?m)^\s+compressionQuality: 100\r?$" -or
        $metaText -notmatch "(?m)^\s+maxTextureSize: 4096\r?$") {
        throw "High-quality texture import settings are missing: $($png.Name).meta"
    }
}

foreach ($entry in $manifest) {
    if (-not (Test-Path -LiteralPath (Join-Path $projectRoot $entry.file))) {
        throw "Manifest points to a missing file: $($entry.file)"
    }
    if ($entry.model -ne "doubao-seedream-5-5-261028") {
        throw "Unexpected image model for $($entry.file): $($entry.model)"
    }
}

$jsonText = Get-Content -LiteralPath $dataPath -Raw -Encoding UTF8
if ($jsonText -cmatch '"items"\s*:') {
    throw "Resume JSON still contains lowercase root keys and cannot deserialize with Unity JsonUtility."
}
if (Test-Path -LiteralPath (Join-Path $projectRoot "Assets\Art\Seedream")) {
    $stale = @(Get-ChildItem -LiteralPath (Join-Path $projectRoot "Assets\Art\Seedream") -Filter "*.png" -File)
    if ($stale.Count -gt 0) {
        throw "Old non-Resources art files remain in Assets/Art/Seedream."
    }
}

$audioManifestPath = Join-Path $projectRoot "Docs\audio-assets.json"
$audioManifest = @(Get-Content -LiteralPath $audioManifestPath -Raw -Encoding UTF8 | ConvertFrom-Json)
$audioDir = Join-Path $projectRoot "Assets\Resources\Audio"
$audioFiles = @(Get-ChildItem -LiteralPath $audioDir -Filter "*.ogg" -File)
if ($audioManifest.Count -ne 12 -or $audioFiles.Count -ne 12) {
    throw "Expected 12 licensed audio assets, found manifest=$($audioManifest.Count), files=$($audioFiles.Count)."
}
foreach ($entry in $audioManifest) {
    $audioPath = Join-Path $projectRoot $entry.resource
    if (-not (Test-Path -LiteralPath $audioPath)) {
        throw "Missing mapped audio asset: $($entry.resource)"
    }
    $header = [System.IO.File]::ReadAllBytes($audioPath)
    if ($header.Length -lt 4 -or
        [System.Text.Encoding]::ASCII.GetString($header, 0, 4) -ne "OggS") {
        throw "Audio asset is not a valid Ogg container: $($entry.resource)"
    }
    $actualHash = (Get-FileHash -LiteralPath $audioPath -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($actualHash -ne $entry.sha256) {
        throw "Audio hash mismatch for $($entry.resource): expected $($entry.sha256), found $actualHash."
    }
    if ($entry.sourcePage -notlike "https://kenney.nl/assets/*") {
        throw "Audio mapping uses an unexpected source: $($entry.sourcePage)"
    }
}

$uiAudioLicensePath = Join-Path $projectRoot "Docs\AudioLicenses\Kenney_UI_Audio_License.txt"
$interfaceSoundsLicensePath = Join-Path $projectRoot "Docs\AudioLicenses\Kenney_Interface_Sounds_License.txt"
foreach ($licensePath in @($uiAudioLicensePath, $interfaceSoundsLicensePath)) {
    if (-not (Test-Path -LiteralPath $licensePath)) {
        throw "Missing audio license record: $licensePath"
    }
    $licenseText = Get-Content -LiteralPath $licensePath -Raw -Encoding UTF8
    if ($licenseText -notmatch "Creative Commons Zero, CC0") {
        throw "Audio license record does not declare CC0: $licensePath"
    }
}

$bgmManifestPath = Join-Path $projectRoot "Docs\bgm-assets.json"
$bgmManifest = @(Get-Content -LiteralPath $bgmManifestPath -Raw -Encoding UTF8 | ConvertFrom-Json)
$bgmFiles = @(Get-ChildItem -LiteralPath $audioDir -Filter "*.mp3" -File)
if ($bgmManifest.Count -ne 2 -or $bgmFiles.Count -ne 2) {
    throw "Expected 2 licensed BGM assets, found manifest=$($bgmManifest.Count), files=$($bgmFiles.Count)."
}
$bgmLicenseSnapshots = @{
    "https://opengameart.org/content/bossa-nova" = Join-Path $projectRoot "Docs\AudioLicenses\Bossa_Nova_OpenGameArt_CC0.html"
    "https://opengameart.org/content/spy-loop" = Join-Path $projectRoot "Docs\AudioLicenses\Spy_Loop_OpenGameArt_CC0.html"
}
foreach ($entry in $bgmManifest) {
    $bgmPath = Join-Path $projectRoot $entry.resource
    if (-not (Test-Path -LiteralPath $bgmPath)) {
        throw "Missing mapped BGM asset: $($entry.resource)"
    }
    $bgmHeader = [System.IO.File]::ReadAllBytes($bgmPath)
    $hasId3Header = $bgmHeader.Length -ge 3 -and
                    [System.Text.Encoding]::ASCII.GetString($bgmHeader, 0, 3) -eq "ID3"
    $hasMpegFrame = $bgmHeader.Length -ge 2 -and $bgmHeader[0] -eq 0xFF -and ($bgmHeader[1] -band 0xE0) -eq 0xE0
    if (-not ($hasId3Header -or $hasMpegFrame)) {
        throw "BGM asset is not a recognized MP3 container: $($entry.resource)"
    }
    $actualBgmHash = (Get-FileHash -LiteralPath $bgmPath -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($actualBgmHash -ne $entry.sha256) {
        throw "BGM hash mismatch for $($entry.resource): expected $($entry.sha256), found $actualBgmHash."
    }
    if ($entry.license -ne "CC0 1.0" -or -not $bgmLicenseSnapshots.ContainsKey($entry.sourcePage)) {
        throw "BGM mapping does not have an explicit CC0 1.0 license record: $($entry.resource)"
    }
    $licensePath = $bgmLicenseSnapshots[$entry.sourcePage]
    if (-not (Test-Path -LiteralPath $licensePath)) {
        throw "Missing BGM license snapshot: $licensePath"
    }
    $licenseHtml = Get-Content -LiteralPath $licensePath -Raw -Encoding UTF8
    if ($licenseHtml -notmatch "creativecommons\.org/publicdomain/zero/1\.0/" -or
        $licenseHtml -notmatch "license-name[^>]*>\s*CC0\s*<") {
        throw "BGM license snapshot does not declare CC0 1.0: $licensePath"
    }
}

Write-Host "PROJECT DATA OK: $($data.Items.Count) resumes, 12 questions each, $questionCount questions total, clean displayed resume claims and 3 answer options per question."
Write-Host "SEEDREAM ASSETS OK: $($pngFiles.Count) PNGs, manifest verified, delivery dimensions and lossless high-quality import settings intact."
Write-Host "AUDIO ASSETS OK: $($audioManifest.Count) CC0 Ogg clips, source hashes and license records verified."
Write-Host "BGM ASSETS OK: $($bgmManifest.Count) CC0 MP3 tracks, page snapshots, source hashes and license mappings verified."
Write-Host "FONT ASSETS OK: bundled Noto Sans CJK SC Regular and Bold, OpenType containers, SHA-256 and SIL OFL 1.1 snapshot verified."
Write-Host "WINDOWS PLAYER OK: 10 square app icon sources, single-instance policy, focus policy, in-run exit confirmation and clean build verified."
Write-Host "SETTINGS ARCHITECTURE OK: schema v2 migration, resolution presets, split settings UI and reset confirmation verified."
