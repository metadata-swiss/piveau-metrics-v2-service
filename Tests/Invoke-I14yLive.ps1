# Run from a Windows PowerShell session with access to NuGet and the BFS network.
[CmdletBinding()]
param([ValidateRange(1024,65535)][int]$Port = 5080)

$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
$server = $null
try {
    $outDir = New-Item -ItemType Directory -Force -Path "Tests/TestResults/Live-$(Get-Date -Format yyyyMMdd-HHmmss)"
    Write-Host "Results: $($outDir.FullName)"
    $dns = foreach ($name in 'api.nuget.org','core.i14y.c.bfs.admin.ch','input-backend.i14y.c.bfs.admin.ch','data.europa.eu') {
        try { [void][Net.Dns]::GetHostAddresses($name) } catch { $name }
    }
    if ($dns) {
        Write-Warning "DNS lookup failed for $($dns -join ', '). A configured proxy may still provide access."
    }
    dotnet build metricsV2.slnx -c Release -m:1 -p:UseSharedCompilation=false 2>&1 | Tee-Object "$outDir/build.log"
    if ($LASTEXITCODE) { throw 'Release build failed. See build.log.' }
    dotnet test metricsV2.slnx -c Release --no-build --logger trx --results-directory $outDir.FullName
    if ($LASTEXITCODE) { throw 'Unit tests failed.' }

    $base = "http://127.0.0.1:$Port"
    $probe = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, $Port)
    try { $probe.Start() } finally { $probe.Stop() }
    $dll = Get-Item 'MetricsV2/bin/Release/net10.0/metricsV2.dll'
    $server = Start-Process dotnet -ArgumentList "`"$($dll.FullName)`" --urls $base --Catalog:BaseUrl=https://core.i14y.c.bfs.admin.ch/api/" `
        -WorkingDirectory (Resolve-Path MetricsV2).Path -WindowStyle Hidden -PassThru `
        -RedirectStandardOutput "$outDir/api.log" -RedirectStandardError "$outDir/api-error.log"
    $ready = $false
    for ($i=0; $i -lt 60 -and !$server.HasExited; $i++) {
        try {
            $doc = Invoke-RestMethod "$base/openapi/v1.json" -TimeoutSec 2
            if ($doc.paths.'/api/score-catalog/{catalogId}'.get) { $ready = $true; break }
        } catch { Start-Sleep -Milliseconds 500 }
    }
    if (!$ready -or $server.HasExited) { throw 'API did not start. Check api.log and api-error.log.' }
    & "$PSScriptRoot/Test-I14yCatalogs.ps1" -BaseUrl $base -OutputDirectory $outDir.FullName -CheckSfti |
        ForEach-Object {
            $_ | Export-Csv "$outDir/catalogs.csv" -NoTypeInformation -Append -Encoding UTF8
            $_
        }
} finally {
    if ($server -and !$server.HasExited) { $server.Kill(); $server.WaitForExit() }
    Pop-Location
}
