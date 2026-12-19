$ErrorActionPreference = "Stop"
if (-not $env:SPTRoot) { throw "Set SPTRoot to the root of your SPT 4.1.6 installation." }

foreach ($project in "Client", "Server") {
    dotnet build (Join-Path $PSScriptRoot $project) -c Release
    if ($LASTEXITCODE) { throw "$project build failed." }
}
