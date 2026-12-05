param(
    [Parameter(Mandatory)][ValidateSet('android', 'ios', 'maccatalyst', 'windows10.0.19041.0')][string]$Platform,
    [string]$Device,
    [string]$Runtime,
    [string]$Configuration = 'Release',
    [switch]$BuildOnly
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
Push-Location $PSScriptRoot
$reverseCreated = $false
try {
    $dotnet = if ($IsWindows) { './.dotnet/dotnet.exe' } else { './.dotnet/dotnet' }
    $results = Join-Path $PSScriptRoot "artifacts/$Platform"
    New-Item -ItemType Directory -Force $results | Out-Null
    $arguments = @(
        'PJ.Gestures.Maui.DeviceTests', '-f', "net11.0-$Platform",
        "-p:DeviceTestPlatform=$Platform", '-c', $Configuration,
        "-p:DirectoryBuildPropsPath=$PSScriptRoot/DeviceTests.Build.props"
    )
    if ($Runtime) { $arguments += @('-r', $Runtime) }
    if ($BuildOnly) {
        # Same properties as the test invocation so its incremental build is a no-op.
        & $dotnet build @arguments "-bl:$results/prebuild.binlog" 2>&1 | Tee-Object "$results/prebuild.log"
        exit $LASTEXITCODE
    }
    $arguments = @('test') + $arguments + @(
        '--logger', 'trx;LogFileName=test-results.trx', '--results-directory', $results,
        "-bl:$results/build.binlog"
    )
    if ($Device) {
        $arguments += "-p:DeviceRunnersDevice=$Device"
        if ($Platform -eq 'android') { $arguments += "-p:AdbTarget=-s $Device" }
    }
    $report = Join-Path $results 'test-results.trx'
    if (Test-Path $report) { Remove-Item -LiteralPath $report }
    if ($Platform -eq 'android' -and $Device) {
        $mappings = & adb -s $Device reverse --list
        if ($LASTEXITCODE -ne 0) { throw 'Could not inspect Android result transport' }
        $existing = $mappings | Where-Object { $_ -match '\stcp:16384\s' }
        if ($existing -and $existing -notmatch '\stcp:16384\stcp:16384$') {
            throw 'Android port 16384 is already forwarded to another host port'
        }
        if (-not $existing) {
            & adb -s $Device reverse tcp:16384 tcp:16384
            if ($LASTEXITCODE -ne 0) { throw 'Could not configure Android result transport' }
            $reverseCreated = $true
        }
    }
    & $dotnet @arguments 2>&1 | Tee-Object "$results/console.log"
    $testExitCode = $LASTEXITCODE
    $expected = if ($Platform -eq 'android') { 50 } elseif ($Platform -like 'windows*') { 23 } else { 31 }
    & python3 "$PSScriptRoot/verify_results.py" "$results/test-results.trx" $expected
    $reportExitCode = $LASTEXITCODE
    if ($testExitCode -ne 0) { exit $testExitCode }
    exit $reportExitCode
} finally {
    if ($reverseCreated) {
        & adb -s $Device reverse --remove tcp:16384
        if ($LASTEXITCODE -ne 0) { Write-Warning 'Could not remove test-created Android port forwarding' }
    }
    Pop-Location
}
