$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../Tools/ReleaseAssets.ps1')
$testState = @{ Checks=0; Assets=@(); Calls=@(); AssetReads=0; AddOnRead=0; Fail=$false; BadJson=$false; FailPost=0; Posts=0 }
$release = [pscustomobject]@{ id=101; tag_name='v1.22'; draft=$false; immutable=$false }
$previousExitValue = 0
if (Get-Variable LASTEXITCODE -Scope Global -ErrorAction SilentlyContinue) { $previousExitValue = $global:LASTEXITCODE }
function Assert-Release($value, $message) { if (-not $value) { throw $message }; $testState.Checks++ }
function Expect-ReleaseFailure([scriptblock]$Action, [string]$Message) {
    $failed=$false; try { & $Action | Out-Null } catch { $failed=$true }
    Assert-Release $failed $Message
}
function Start-Sleep { param($Seconds) } # No delay in simulated API calls.
function Reset-ReleaseTest {
    $testState.Mode=''; $testState.Renames=0; $testState.LastId=1000
    $testState.Assets=@(); $testState.Calls=@(); $testState.AssetReads=0; $testState.AddOnRead=0
    $testState.Fail=$false; $testState.BadJson=$false; $testState.FailPost=0; $testState.Posts=0
    $release.id=101; $release.tag_name='v1.22'; $release.draft=$false; $release.immutable=$false
}
function New-TestAsset([string]$Name, [long]$Size=10, [string]$State='uploaded') {
    $testState.LastId++
    [pscustomobject]@{ id=$testState.LastId; name=$Name; size=$Size; state=$State; digest=$null }
}
function gh {
    $cli=@($args); $testState.Calls+=, $cli; $global:LASTEXITCODE=0
    if ($testState.Fail) { $global:LASTEXITCODE=1; return '' }
    if ($testState.BadJson) { return '{broken' }
    if ($cli -contains 'DELETE' -or $cli -contains '--clobber') { throw 'Unexpected destructive request' }
    if ($cli -contains 'PATCH') {
        $testState.Renames++
        Assert-Release ($cli[3] -match '^repos/test/project/releases/assets/\d+$') 'Only rename an asset by ID'
        $id=[long]($cli[3].Split('/')[-1])
        $asset=@($testState.Assets | Where-Object { $_.id -eq $id })[0]
        $finalName=$cli[5].Substring(5)
        Assert-Release ($asset.name.StartsWith("$finalName.upload-") -and $asset.state -eq 'uploaded') 'Rename only staged uploads'
        if ($testState.Mode -eq 'RenameRetry' -and $testState.Renames -eq 1) { $global:LASTEXITCODE=1; return 'gh: HTTP 503' }
        if ($testState.Mode -eq 'NameConflict') { $global:LASTEXITCODE=1; return 'gh: HTTP 422' }
        $asset.name=$finalName
        if ($testState.Mode -eq 'RenameLost' -and $testState.Renames -eq 1) { $global:LASTEXITCODE=1; return 'gh: HTTP 504' }
        if ($testState.Mode -eq 'WrongFinal') { $asset.size++ }
        return ($asset | ConvertTo-Json -Compress)
    }
    if ($cli -contains 'POST') {
        $testState.Posts++
        if ($testState.FailPost -eq $testState.Posts) { $global:LASTEXITCODE=1; return '' }
        Assert-Release ($cli -contains '--input' -and $cli -notcontains '--clobber') 'Upload must read a local file and never replace assets'
        $url=$cli | Where-Object { $_ -like 'https://uploads.github.com/*' }
        Assert-Release ($url -like 'https://uploads.github.com/repos/test/project/releases/101/assets?name=*') 'Upload must use the fixed release ID'
        $file=Get-Item -LiteralPath $cli[[array]::IndexOf($cli,'--input')+1]
        $stage=[uri]::UnescapeDataString(($url -split '\?name=')[-1])
        Assert-Release ($stage.StartsWith("$($file.Name).upload-") -and $stage -match '\.upload-[0-9a-f]{32}$') 'Stage away from the final EXE name'
        Assert-Release ($stage -notin @($testState.Assets | ForEach-Object { $_.name })) 'Never reuse a reserved name'
        if ($testState.Mode -eq 'Denied') { $global:LASTEXITCODE=1; return 'gh: HTTP 403' }
        $asset=New-TestAsset $stage $file.Length
        $asset.digest='sha256:'+(Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        $testState.Assets+=,$asset
        if ($testState.Mode -eq 'WrongHash') { $asset.digest='sha256:bad' }
        if ($testState.Mode -eq 'WrongId') { return (@{name=$stage;id=42} | ConvertTo-Json -Compress) }
        if ($testState.Mode -eq 'Exhausted' -or ($testState.Mode -eq 'Starter' -and $testState.Posts -eq 1)) {
            $asset.state='starter'; $asset.digest=$null; $global:LASTEXITCODE=1; return 'gh: HTTP 504'
        }
        if ($testState.Mode -eq 'PostLost' -and $testState.Posts -eq 1) { $global:LASTEXITCODE=1; return 'gh: HTTP 504' }
        return ($asset | ConvertTo-Json -Compress)
    }
    if ($cli[1] -like '*/assets?*') {
        Assert-Release ($cli -contains '--paginate' -and $cli -contains '--slurp') 'Read all asset pages'
        if ($testState.Mode -eq 'MalformedPage') { return '[{}]' }
        $testState.AssetReads++
        if ($testState.AddOnRead -eq $testState.AssetReads) { $testState.Assets+=,(New-TestAsset 'manual.exe') }
        $all=@($testState.Assets)
        if ($all.Count -gt 100) {
            return ('[' + (ConvertTo-Json -InputObject @($all[0..99]) -Compress) + ',' + (ConvertTo-Json -InputObject @($all[100..($all.Count-1)]) -Compress) + ']')
        }
        return ('[' + (ConvertTo-Json -InputObject $all -Compress) + ']')
    }
    return ($release | ConvertTo-Json -Compress)
}
$root=Join-Path ([IO.Path]::GetTempPath()) ('UnattendLocal-release-tests-'+[guid]::NewGuid().ToString('N'))
try {
    New-Item -ItemType Directory -Path $root | Out-Null
    foreach($variant in 'SelfContained','FrameworkDependent') { [IO.File]::WriteAllBytes((Join-Path $root "UnattendLocal_V1.22_x64_$variant.exe"), [byte[]](1,2,3)) }
    Reset-ReleaseTest
    Assert-Release (Get-ReleaseBuildDecision 'test/project' 101 'v1.22').Build 'No EXE must request a build'
    foreach($name in 'manual.exe','MANUAL.EXE','UnattendLocal_V1.22_x64_SelfContained.exe') {
        Reset-ReleaseTest; $testState.Assets=@(New-TestAsset $name)
        Assert-Release (-not (Get-ReleaseBuildDecision 'test/project' 101 'v1.22').Build) 'Any single uploaded EXE must skip compilation'
        Assert-Release ($testState.Posts -eq 0) 'Checking attachments must be read-only'
    }
    Reset-ReleaseTest; $testState.Assets=@(New-TestAsset 'source.zip')
    Assert-Release (Get-ReleaseBuildDecision 'test/project' 101 'v1.22').Build 'Non-EXE assets must not block a build'
    Reset-ReleaseTest; $testState.Assets=@(1..100 | ForEach-Object { New-TestAsset "doc$_.txt" }); $testState.Assets+=,(New-TestAsset 'later.exe')
    Assert-Release (-not (Get-ReleaseBuildDecision 'test/project' 101 'v1.22').Build) 'EXE on a later page must skip compilation'
    foreach($asset in @((New-TestAsset 'bad.exe' 0), (New-TestAsset 'partial.exe' 20 'starter'))) {
        Reset-ReleaseTest; $testState.Assets=@($asset)
        Expect-ReleaseFailure { Get-ReleaseBuildDecision 'test/project' 101 'v1.22' } 'Incomplete EXE must stop rather than compile'
    }
    Reset-ReleaseTest
    $duplicate=New-TestAsset 'file.txt'
    $testState.Assets=@($duplicate,$duplicate)
    Expect-ReleaseFailure { Get-ReleaseBuildDecision 'test/project' 101 'v1.22' } 'Ambiguous asset IDs must fail closed'
    Assert-Release ($testState.Posts -eq 0) 'Ambiguous assets must not cause uploads'
    foreach($kind in 'Fail','BadJson','draft','immutable','tag','id') {
        Reset-ReleaseTest
        switch($kind) { 'Fail' {$testState.Fail=$true}; 'BadJson' {$testState.BadJson=$true}; 'draft' {$release.draft=$true}; 'immutable' {$release.immutable=$true}; 'tag' {$release.tag_name='v9.9'}; 'id' {$release.id=102} }
        Expect-ReleaseFailure { Get-ReleaseBuildDecision 'test/project' 101 'v1.22' } 'API or identity failure must stop automatic compilation'
        Assert-Release ($testState.Posts -eq 0) 'Preflight error must never upload'
    }
    Reset-ReleaseTest
    $release.tag_name='v1.60-rc1'
    Assert-Release (Get-ReleaseBuildDecision 'test/project' 101 'v1.60-rc1').Build 'Matching release candidate tag is accepted'
    Reset-ReleaseTest
    foreach($tag in 'v1.22;echo bad','../v1.22','v1.22-pre1','v1.60-rc0','v1.60-rc01','v1.60-RC1') { Expect-ReleaseFailure { Get-ReleaseBuildDecision 'test/project' 101 $tag } 'Reject invalid version tag' }
    Assert-Release ($testState.Calls.Count -eq 0) 'Invalid identifiers must not reach GitHub'
    Reset-ReleaseTest
    Publish-ReleaseExecutables 'test/project' 101 'v1.22' $root
    Assert-Release ($testState.Posts -eq 2 -and $testState.Assets.Count -eq 2) 'No EXE must upload both build outputs'
    Assert-Release ($release.tag_name -ceq 'v1.22') 'Release metadata remains unchanged'
    Publish-ReleaseExecutables 'test/project' 101 'v1.22' $root
    Assert-Release ($testState.Posts -eq 2) 'Retry with uploaded EXEs must never overwrite them'
    Reset-ReleaseTest; $testState.Assets=@(New-TestAsset 'manual.exe')
    Publish-ReleaseExecutables 'test/project' 101 'v1.22' $root
    Assert-Release ($testState.Posts -eq 0) 'Manual EXE uploaded during compilation must skip automatic upload'
    Reset-ReleaseTest; $testState.AddOnRead=2
    Publish-ReleaseExecutables 'test/project' 101 'v1.22' $root
    Assert-Release ($testState.Posts -eq 0) 'Manual EXE racing the first upload must remain untouched'
    Reset-ReleaseTest; $testState.AddOnRead=3
    Publish-ReleaseExecutables 'test/project' 101 'v1.22' $root
    Assert-Release ($testState.Posts -eq 1) 'Manual EXE racing the second upload must stop further writes'
    Assert-Release ($testState.Renames -eq 0) 'Do not publish over a manual EXE after staging'
    foreach ($mode in 'Starter','PostLost','RenameLost','RenameRetry') {
        Reset-ReleaseTest; $testState.Mode=$mode
        Publish-ReleaseExecutables 'test/project' 101 'v1.22' $root
        $expectedPosts=2; $expectedRenames=2
        if ($mode -eq 'Starter') {
            $expectedPosts++
            Assert-Release ($testState.Assets[0].state -eq 'starter') 'Leave incomplete temporary assets untouched'
        }
        if ($mode -eq 'RenameRetry') { $expectedRenames++ }
        Assert-Release ($testState.Posts -eq $expectedPosts -and $testState.Renames -eq $expectedRenames) "Bounded reconciliation: $mode"
        Assert-Release (@($testState.Assets | Where-Object { $_.name -match '\.exe$' -and $_.state -eq 'uploaded' }).Count -eq 2) "Confirm both EXEs: $mode"
    }
    foreach ($mode in 'Exhausted','Denied','NameConflict','WrongHash','WrongId','WrongFinal','MalformedPage') {
        Reset-ReleaseTest; $testState.Mode=$mode
        Expect-ReleaseFailure { Publish-ReleaseExecutables 'test/project' 101 'v1.22' $root } "Must fail safely: $mode"
        $expectedPosts=1; $expectedRenames=0
        if ($mode -eq 'Exhausted') { $expectedPosts=3 }
        if ($mode -eq 'MalformedPage') { $expectedPosts=0 }
        if ($mode -in 'NameConflict','WrongFinal') { $expectedRenames=1 }
        Assert-Release ($testState.Posts -eq $expectedPosts -and $testState.Renames -eq $expectedRenames) "Stop on error: $mode"
    }
    Reset-ReleaseTest; $testState.FailPost=2
    Expect-ReleaseFailure { Publish-ReleaseExecutables 'test/project' 101 'v1.22' $root } 'Upload failure must be surfaced'
    Assert-Release ($testState.Assets.Count -eq 1) 'Successful first upload must not be deleted after a later failure'
    Reset-ReleaseTest
    Remove-Item -LiteralPath (Join-Path $root 'UnattendLocal_V1.22_x64_FrameworkDependent.exe')
    Expect-ReleaseFailure { Publish-ReleaseExecutables 'test/project' 101 'v1.22' $root } 'Missing output must stop before any API writes'
    Assert-Release ($testState.Calls.Count -eq 0) 'Missing output must never reach GitHub'
    foreach ($next in '2.0.0','2.0.0-rc1') {
        Reset-ReleaseTest
        $release.tag_name="v$next"
        Expect-ReleaseFailure { Get-ReleaseBuildDecision 'test/project' 101 'v2.0' } 'Tag must include the explicit patch'
        Assert-Release (Get-ReleaseBuildDecision 'test/project' 101 "v$next").Build 'Three-part tag must be accepted'
        foreach ($variant in 'SelfContained','FrameworkDependent') {
            [IO.File]::WriteAllBytes((Join-Path $root "UnattendLocal_V$($next)_x64_$variant.exe"), [byte[]](1,2,3))
        }
        Publish-ReleaseExecutables 'test/project' 101 "v$next" $root
        foreach ($variant in 'SelfContained','FrameworkDependent') {
            Assert-Release ($testState.Assets.name -ccontains "UnattendLocal_V$($next)_x64_$variant.exe") 'Preserve patch and RC suffix in asset names'
        }
    }
    Write-Host "Release attachment simulation: $($testState.Checks) checks passed. No GitHub files or Releases were changed."
} finally {
    $global:LASTEXITCODE=$previousExitValue
    Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
}
