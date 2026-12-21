$ErrorActionPreference = "Stop"
$path = Join-Path (Split-Path -Parent $PSScriptRoot) "Assets/Scripts/UI/LocalPackKey.cs"
if (Test-Path -LiteralPath $path) { return }
$random = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$bytes = New-Object byte[] 64
try { $random.GetBytes($bytes) } finally { $random.Dispose() }
$code = @"
namespace InterviewSimulator.UI
{
    public static partial class ContentPack
    {
        static partial void LoadKeys(ref byte[] keys) { keys = new byte[] { $($bytes -join ',') }; }
    }
}
"@
[System.IO.File]::WriteAllText($path, $code)
