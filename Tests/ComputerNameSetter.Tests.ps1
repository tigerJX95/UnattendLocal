$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$source = Get-Content -Raw -LiteralPath (Join-Path $root 'vendor/UnattendGenerator/resource/SetComputerName.ps1')
$log = [IO.Path]::GetTempFileName()
try {
    $script = [scriptblock]::Create($source.Replace("'C:\Windows\Setup\Scripts\SetComputerName.log'", '$log'))
    function Get-Content { param($LiteralPath, [switch]$Raw) $candidate }
    function Set-ItemProperty { param($LiteralPath,$Name,$Type,$Value) throw "mock write: $Value" }
    foreach ($candidate in @('TEST-PC','ABCDEFGHIJKLMNO','ABCDEFGHIJKLMNOP','12345','A B','A/B','')) {
        $valid = $candidate -in @('TEST-PC','ABCDEFGHIJKLMNO')
        try { & $script; throw 'Missing rejection or mock write' }
        catch {
            if ($valid -and $_.Exception.Message -cne "mock write: $candidate") { throw }
            if (!$valid -and $_.Exception.Message -notmatch '^(Invalid computer name|No computer name)') { throw }
        }
    }
} finally { Remove-Item -LiteralPath $log }
Write-Host 'Computer name setter: 7 runtime cases passed using mock registry writes.'
