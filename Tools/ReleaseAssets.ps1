# Never delete assets. Rename only a verified temporary upload created by this invocation.
Set-StrictMode -Version 2.0

function Invoke-ReleaseApi {
    param([string[]]$Arguments)
    # Windows PowerShell represents redirected native stderr as ErrorRecord objects.
    $previous = $ErrorActionPreference
    try {
        $ErrorActionPreference = 'Continue'
        $json = @(& gh @Arguments 2>&1)
        $exit = $LASTEXITCODE
    } finally { $ErrorActionPreference = $previous }
    $raw = $json -join [Environment]::NewLine
    if ($exit -ne 0) {
        if ($raw -match '(?i)\bHTTP\s+(408|50[0234])\b') { throw "Transient Release API error HTTP $($Matches[1])" }
        if ($raw -match '(?i)connection reset|unexpected EOF|TLS handshake timeout|i/o timeout|context deadline exceeded') {
            throw 'Transient Release API error during transfer'
        }
        if ($raw -match '(?i)\bHTTP\s+(\d{3})\b') { throw "Release API error HTTP $($Matches[1])" }
        throw "GitHub CLI failed (exit $exit). Check authentication and permissions."
    }
    if ([string]::IsNullOrWhiteSpace($raw)) { throw 'Empty GitHub response.' }
    # Keep the two levels of arrays from gh --paginate --slurp, including [[]].
    try {
        $parsed = ('{"data":' + $raw + '}') | ConvertFrom-Json -ErrorAction Stop
        return ,$parsed.data
    }
    catch { throw 'GitHub returned invalid Release JSON.' }
}
function Get-ReleaseSnapshot {
    param([string]$Repository, [long]$ReleaseId, [string]$Tag)
    if ($Repository -notmatch '^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$' -or $ReleaseId -le 0 -or $Tag -cnotmatch '^v\d+\.\d+(?:\.\d+)?(?:-rc[1-9][0-9]*)?\z') {
        throw 'Invalid repository, release ID or version tag.'
    }
    $release = Invoke-ReleaseApi -Arguments @('api', "repos/$Repository/releases/$ReleaseId")
    if ([long]$release.id -ne $ReleaseId -or $release.tag_name -cne $Tag -or $release.draft) {
        throw 'Release identity changed or is still a draft; refusing to continue.'
    }
    $pages = Invoke-ReleaseApi -Arguments @('api', "repos/$Repository/releases/$ReleaseId/assets?per_page=100", '--paginate', '--slurp')
    if ($pages -isnot [array] -or $pages.Count -lt 1) { throw 'Invalid asset list response.' }
    $seenIds = @{}
    $assets = @(foreach ($page in $pages) {
        if ($page -isnot [array]) { throw 'Invalid asset page.' }
        foreach ($asset in $page) {
            if ([string]::IsNullOrEmpty($asset.name) -or [long]$asset.id -le 0) { throw 'Invalid asset record.' }
            $assetId = [long]$asset.id
            if ($seenIds.ContainsKey($assetId)) { throw 'Ambiguous asset ID in release listing.' }
            $seenIds[$assetId] = $true
            $asset
        }
    })
    return [pscustomobject]@{ Release=$release; Assets=$assets }
}
function Get-ReleaseBuildDecision {
    param([string]$Repository, [long]$ReleaseId, [string]$Tag)
    $snapshot = Get-ReleaseSnapshot -Repository $Repository -ReleaseId $ReleaseId -Tag $Tag
    # Any EXE means a manual distribution exists, including a single variant or a custom filename.
    $executables = @($snapshot.Assets | Where-Object { $_.name -match '(?i)\.exe$' })
    if ($executables.Count -gt 0) {
        foreach ($asset in $executables) {
            if ($asset.state -ne 'uploaded' -or [long]$asset.size -le 0) { throw 'An EXE attachment is incomplete; finish or remove it before retrying.' }
        }
        return [pscustomobject]@{ Build=$false; Reason='EXE attachment already present; automatic compilation and upload skipped.' }
    }
    if ($snapshot.Release.PSObject.Properties['immutable'] -and $snapshot.Release.immutable) {
        throw 'This Release is immutable and cannot accept EXE attachments.'
    }
    return [pscustomobject]@{ Build=$true; Reason='No EXE attachments; build both executables and attach them to this Release.' }
}

function Test-ReleaseFile {
    param($Asset, $File, [string]$Digest)
    return ($Asset.state -ceq 'uploaded' -and [long]$Asset.size -eq $File.Length -and
        $Asset.PSObject.Properties['digest'] -and $Asset.digest -eq $Digest)
}

function Get-WritableRelease {
    param([string]$Repository, [long]$ReleaseId, [string]$Tag)
    $state = Get-ReleaseSnapshot $Repository $ReleaseId $Tag
    if ($state.Release.PSObject.Properties['immutable'] -and $state.Release.immutable) {
        throw 'The Release is immutable.'
    }
    return $state
}

function Send-ReleaseFile {
    param([string]$Repository, [long]$ReleaseId, [string]$Tag, [IO.FileInfo]$File,
          [string]$Digest, [scriptblock]$AllowWrite)
    $name = $File.Name
    # An interrupted binary POST can reserve its name as "starter" for hours.
    # Use a different, non-EXE name for every attempt. Never reuse a failed name.
    for ($attempt = 1; $attempt -le 3; $attempt++) {
        $before = Get-WritableRelease $Repository $ReleaseId $Tag
        if (-not (& $AllowWrite $before)) { return $null }
        if (@($before.Assets | Where-Object { $_.name -ieq $name }).Count) { throw "Name already in use: $name" }
        $stage = "$name.upload-$([guid]::NewGuid().ToString('N'))"
        if (@($before.Assets | Where-Object { $_.name -ieq $stage }).Count) { throw 'Unexpected staging collision.' }
        $url = "https://uploads.github.com/repos/$Repository/releases/$ReleaseId/assets?name=$([Uri]::EscapeDataString($stage))"
        $posted = $null
        try {
            $posted = Invoke-ReleaseApi @('api','--method','POST',$url,'-H','Content-Type: application/octet-stream','--input',$File.FullName)
        } catch {
            if ($_.Exception.Message -notlike 'Transient Release API error*') { throw }
            Write-Warning "$name upload $attempt/3 failed. $($_.Exception.Message). Checking server state."
            Start-Sleep -Seconds (3 * $attempt)
        }
        if ($null -ne $posted -and ($posted.name -cne $stage -or [long]$posted.id -le 0)) {
            throw 'Upload response does not identify this attempt.'
        }

        # Read back even on a timeout: GitHub may already have committed the bytes.
        $state = Get-WritableRelease $Repository $ReleaseId $Tag
        $matchesByName = @($state.Assets | Where-Object { $_.name -ceq $stage })
        if ($matchesByName.Count -gt 1) { throw 'Ambiguous staged upload.' }
        if ($matchesByName.Count -eq 0 -or $matchesByName[0].state -ceq 'starter') {
            if ($null -ne $posted) { throw "GitHub did not confirm the staged upload: $stage" }
            if ($attempt -eq 3) { throw "Upload retries exhausted: $name. Check Actions artifacts." }
            continue
        }
        $asset = $matchesByName[0]
        $id = [long]$asset.id
        if ($id -le 0 -or @($before.Assets | Where-Object { [long]$_.id -eq $id }).Count -ne 0 -or
            ($null -ne $posted -and [long]$posted.id -ne $id) -or
            -not (Test-ReleaseFile $asset $File $Digest)) {
            throw "Unverified staged upload: $stage. Refusing to rename it."
        }

        # PATCH by ID only. No clobber. A competing upload of the final name wins.
        for ($rename = 1; $rename -le 3; $rename++) {
            if (-not (& $AllowWrite $state)) { return $null }
            if (@($state.Assets | Where-Object { $_.name -ieq $name }).Count) { throw "Name already in use: $name" }
            $retry = $false
            try {
                $null = Invoke-ReleaseApi @('api','--method','PATCH',"repos/$Repository/releases/assets/$id",'-f',"name=$name")
            } catch {
                if ($_.Exception.Message -notlike 'Transient Release API error*') { throw }
                $retry = $true
                Start-Sleep -Seconds (3 * $rename)
            }
            $state = Get-WritableRelease $Repository $ReleaseId $Tag
            $current = @($state.Assets | Where-Object { [long]$_.id -eq $id })
            if ($current.Count -ne 1 -or -not (Test-ReleaseFile $current[0] $File $Digest)) {
                throw "Cannot verify published asset ID $id."
            }
            if ($current[0].name -ceq $name) {
                Write-Host "Verified: $name $Digest"
                return $current[0]
            }
            if (-not $retry -or $current[0].name -cne $stage) { throw "Unexpected asset name for ID $id." }
        }
        throw "Could not confirm final name for asset ID $id."
    }
}

function Publish-ReleaseExecutables {
    param([string]$Repository, [long]$ReleaseId, [string]$Tag, [string]$PackageDirectory)
    $version = $Tag.Substring(1)
    $files = @('SelfContained','FrameworkDependent' | ForEach-Object {
        $path = Join-Path $PackageDirectory "UnattendLocal_V${version}_x64_$_.exe"
        $file = Get-Item -LiteralPath $path -ErrorAction Stop
        if ($file.PSIsContainer -or $file.Length -le 0) { throw "Missing or empty build output: $path" }
        $file
    })
    $decision = Get-ReleaseBuildDecision -Repository $Repository -ReleaseId $ReleaseId -Tag $Tag
    if (-not $decision.Build) { Write-Host $decision.Reason; return }

    $published = @{}
    $allow = {
        param($snapshot)
        foreach ($item in @($snapshot.Assets | Where-Object { $_.name -match '(?i)\.exe$' })) {
            if (-not $published.ContainsKey($item.name)) { return $false }
        }
        foreach ($key in $published.Keys) {
            $prior = $published[$key]
            $item = @($snapshot.Assets | Where-Object { $_.name -ceq $key })
            if ($item.Count -ne 1 -or $item[0].id -ne $prior.id -or $item[0].state -cne 'uploaded' -or
                $item[0].size -ne $prior.size -or $item[0].digest -ne $prior.digest) {
                throw "Previously published EXE changed: $key"
            }
        }
        return $true
    }
    foreach ($file in $files) {
        $digest = 'sha256:' + (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        $asset = Send-ReleaseFile $Repository $ReleaseId $Tag $file $digest $allow
        if ($null -eq $asset) { Write-Host 'A manual EXE appeared. Stopping without overwriting it.'; return }
        $published[$file.Name] = $asset
    }
    $final = Get-WritableRelease $Repository $ReleaseId $Tag
    if (-not (& $allow $final)) { throw 'Unexpected executable in final Release check.' }
}
