param(
    [string]$UnityEditor = 'C:\Program Files\Unity\Hub\Editor\6000.3.21f1\Editor\Unity.exe'
)

$ErrorActionPreference = 'Stop'
$workspace = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$sourceProject = Join-Path $workspace 'Shooting_Game'
$testProject = Join-Path $sourceProject 'Temp\ArcadeSmokeProject'
$logPath = Join-Path $sourceProject 'Temp\arcade-smoke.log'
if (-not (Test-Path -LiteralPath $UnityEditor -PathType Leaf)) { throw 'Unity Editor was not found.' }
if (-not (Test-Path -LiteralPath (Join-Path $sourceProject 'Library\PackageCache'))) {
    throw 'Open the original Unity project once to populate its local package cache.'
}

# Copy, never move or mirror: the open editor and its Library stay untouched.
New-Item -ItemType Directory -Path $testProject -Force | Out-Null
foreach ($directory in @('Assets', 'ProjectSettings')) {
    & robocopy (Join-Path $sourceProject $directory) (Join-Path $testProject $directory) /E /NFL /NDL /NJH /NJS /NP
    if ($LASTEXITCODE -gt 7) { throw "Failed to copy $directory" }
}
New-Item -ItemType Directory -Path (Join-Path $testProject 'Packages') -Force | Out-Null
$manifest = Get-Content -Raw -LiteralPath (Join-Path $sourceProject 'Packages\manifest.json') | ConvertFrom-Json
foreach ($package in Get-ChildItem -LiteralPath (Join-Path $sourceProject 'Library\PackageCache') -Directory) {
    $packageJsonPath = Join-Path $package.FullName 'package.json'
    if (-not (Test-Path -LiteralPath $packageJsonPath)) { continue }
    $packageJson = Get-Content -Raw -LiteralPath $packageJsonPath | ConvertFrom-Json
    $manifest.dependencies | Add-Member -NotePropertyName $packageJson.name -NotePropertyValue ('file:' + $package.FullName.Replace('\', '/')) -Force
}
[IO.File]::WriteAllText((Join-Path $testProject 'Packages\manifest.json'),
    ($manifest | ConvertTo-Json -Depth 20), (New-Object Text.UTF8Encoding($false)))

$arguments = @('-batchmode', '-projectPath', ('"' + $testProject + '"'),
    '-executeMethod', 'ArcadeSmokeTest.Run', '-arcadeSmoke', '-logFile', ('"' + $logPath + '"'))
$process = Start-Process -FilePath $UnityEditor -ArgumentList $arguments -WindowStyle Hidden -PassThru
if (-not $process.WaitForExit(300000)) {
    Stop-Process -Id $process.Id
    throw "The isolated test exceeded five minutes. See $logPath"
}
$report = Join-Path $testProject 'ArcadeReports\report.txt'
if ($process.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $report)) {
    throw "Unity smoke test failed. See $logPath"
}
$reportText = Get-Content -Raw -LiteralPath $report
Write-Output $reportText
if (-not $reportText.StartsWith('PASS')) { throw 'The gameplay assertions failed.' }
$reviewPath = Join-Path $workspace '.utmp\arcade-review'
New-Item -ItemType Directory -Path $reviewPath -Force | Out-Null
Get-ChildItem -LiteralPath (Join-Path $testProject 'ArcadeReports') -File |
    Copy-Item -Destination $reviewPath -Force
Write-Output "Screenshots and report: $reviewPath"
