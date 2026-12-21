$ErrorActionPreference = "Stop"
$projectRoot = Split-Path -Parent $PSScriptRoot
$coreDir = Join-Path $projectRoot "Assets\Scripts\Core"
$paths = @(
    (Join-Path $coreDir "Models.cs"),
    (Join-Path $coreDir "ResumeCases.cs"),
    (Join-Path $coreDir "ContentValidator.cs"),
    (Join-Path $coreDir "DisplayResolutionOptions.cs"),
    (Join-Path $coreDir "PlayerProfile.cs"),
    (Join-Path $coreDir "GameRules.cs"),
    (Join-Path $coreDir "JobCatalog.cs"),
    (Join-Path $coreDir "JobDrill.cs"),
    (Join-Path $coreDir "CampaignRules.cs"),
    (Join-Path $coreDir "InterviewGameCore.cs"),
    (Join-Path $coreDir "EndingEvaluator.cs"),
    (Join-Path $PSScriptRoot "CoreSmokeTests.cs"),
    (Join-Path $PSScriptRoot "ArchitectureSmokeTests.cs")
)

$source = "using System;`nusing System.Collections.Generic;`n" + (($paths | ForEach-Object {
    $content = Get-Content -LiteralPath $_ -Raw -Encoding UTF8
    $content -replace '(?m)^using [^;]+;\s*$', ''
}) -join "`n")

Add-Type -TypeDefinition $source -Language CSharp
$result = [InterviewSimulator.Core.CoreSmokeTests]::Run()
Write-Host $result
$architectureResult = [InterviewSimulator.Core.ArchitectureSmokeTests]::Run()
Write-Host $architectureResult
