# Exercise the actual embedded policy script against a fake registry only.
$ErrorActionPreference = 'Stop'
$text = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../Core/EdgeShortcut.cs'))
$body = [regex]::Match($text, '(?s)private const string Body = """(.*?)""";')
if (-not $body.Success) { throw 'Missing Edge desktop policy script.' }
$script = [scriptblock]::Create($body.Groups[1].Value)
function Test-EdgePolicyCase([bool]$exists, [string[]]$names, [bool]$denied, [int]$writes) {
    $target = 'HKLM:\SOFTWARE\Policies\Microsoft\EdgeUpdate'
    $state = @{ Created=0; Writes=0; Warnings=0; Read=0; Invalid=$false }
    function Test-Path { param($LiteralPath,$ErrorAction)
        if ($LiteralPath -cne $target -or $ErrorAction -ne 'Stop') { $state.Invalid=$true }
        return $exists
    }
    function New-Item { param($Path,$ErrorAction,[switch]$Force)
        if ($Path -cne $target -or $Force -or $ErrorAction -ne 'Stop') { $state.Invalid=$true }
        $state.Created++
    }
    function Get-Item { param($LiteralPath,$ErrorAction)
        if ($LiteralPath -cne $target -or $ErrorAction -ne 'Stop') { $state.Invalid=$true }
        $state.Read++
        if ($denied) { throw 'Simulated policy read failure' }
        $item = [pscustomobject]@{ Values=$names }
        $item | Add-Member -MemberType ScriptMethod -Name GetValueNames -Value { return $this.Values }
        return $item
    }
    function New-ItemProperty { param($LiteralPath,$Name,$PropertyType,$Value,$ErrorAction,[switch]$Force)
        if ($LiteralPath -cne $target -or $Name -cne 'CreateDesktopShortcutDefault' -or $PropertyType -ne 'DWord' -or
            $Value -ne 0 -or $Force -or $ErrorAction -ne 'Stop') { $state.Invalid=$true }
        $state.Writes++
    }
    function Write-Warning { $state.Warnings++ }
    & $script
    if ($state.Invalid -or $state.Read -ne 1 -or $state.Writes -ne $writes -or $state.Created -ne [int](-not $exists) -or
        $state.Warnings -ne (1-$writes)) { throw "Unexpected shortcut policy operations: $($state | ConvertTo-Json -Compress)" }
}
Test-EdgePolicyCase $false @() $false 1
Test-EdgePolicyCase $true @('UpdateDefault') $false 1
Test-EdgePolicyCase $true @('CreateDesktopShortcutDefault') $false 0
Test-EdgePolicyCase $true @('UpdateDefault','createdesktopshortcut{00000000-0000-0000-0000-000000000000}') $false 0
Test-EdgePolicyCase $true @() $true 0
Write-Host 'Edge shortcut policy: 5 simulated cases passed.'
