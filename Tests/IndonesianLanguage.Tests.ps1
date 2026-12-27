# Exercise the built-in Indonesian resources in isolated processes, without changing machine settings.
[CmdletBinding()]
param([switch]$RequireWindows)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$tests = Join-Path $PSScriptRoot 'bin/Release/net10.0/Tests.dll'
foreach ($culture in 'id-ID', 'en-US', 'zh-CN') {
    $output = @(& dotnet $tests --indonesian-only $culture)
    $exitCode = $LASTEXITCODE
    $output | Out-Host
    if ($exitCode -ne 0 -or $output -notcontains "Indonesian regression passed on $culture.") {
        throw "Indonesian regression failed or did not run on $culture."
    }
}
if ([Environment]::OSVersion.Platform -eq [PlatformID]::Win32NT) {
    $runner = Join-Path $PSScriptRoot 'WpfBindings/bin/Release/net10.0-windows/WpfBindings.dll'
    $output = @(& dotnet $runner (Join-Path $root 'Desktop/MainWindow.xaml') --indonesian)
    $exitCode = $LASTEXITCODE
    $output | Out-Host
    if ($exitCode -ne 0 -or $output -notcontains 'Indonesian WPF regression passed.') {
        throw 'Indonesian WPF regression failed or did not run.'
    }
} elseif ($RequireWindows) {
    throw 'Windows is required for the Indonesian WPF gate.'
} else {
    Write-Host 'NOT RUN: Indonesian WPF runtime checks require Windows.'
}
