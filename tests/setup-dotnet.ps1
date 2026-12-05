param([string[]]$Workloads = @('maui-android', 'maui-windows'))
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
$installer = Join-Path ([IO.Path]::GetTempPath()) "dotnet-install-$([guid]::NewGuid()).ps1"
try {
    Invoke-WebRequest https://dot.net/v1/dotnet-install.ps1 -OutFile $installer
    & $installer -Version '11.0.100' -InstallDir "$PSScriptRoot/.dotnet" -NoPath
    if ($LASTEXITCODE -ne 0) { throw "SDK installation failed: $LASTEXITCODE" }
    & ./.dotnet/dotnet.exe workload install @Workloads --version 11.0.100.1
    if ($LASTEXITCODE -ne 0) { throw "Workload installation failed: $LASTEXITCODE" }
    & ./.dotnet/dotnet.exe --version
    & ./.dotnet/dotnet.exe workload list
    if ($LASTEXITCODE -ne 0) { throw "Workload verification failed: $LASTEXITCODE" }
} finally {
    Remove-Item -LiteralPath $installer -ErrorAction SilentlyContinue
    Pop-Location
}
