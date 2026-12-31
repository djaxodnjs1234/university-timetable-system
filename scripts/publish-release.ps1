param(
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '..\artifacts\releases')
)

$ErrorActionPreference = 'Stop'
$releaseRepository = Split-Path -Parent $PSScriptRoot
$releaseProject = Join-Path $releaseRepository 'TimetableScheduler\TimetableScheduler.csproj'
$releaseTests = Join-Path $releaseRepository 'tests\TimetableScheduler.Data.Tests\TimetableScheduler.Data.Tests.csproj'
$releaseVersion = ([xml](Get-Content -LiteralPath $releaseProject)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
$releaseName = "TIMETABLE-AI-$releaseVersion-win-x64"
$releaseRoot = [System.IO.Path]::GetFullPath($OutputDirectory)
$releaseStaging = Join-Path $releaseRoot ($releaseName + '-' + [Guid]::NewGuid().ToString('N'))
$releaseExample = Join-Path $releaseRepository 'docs\examples\2026-1학기_예시프로젝트.db'
$releaseManual = Join-Path $releaseRepository 'output\pdf\TIMETABLE_AI_사용설명서.pdf'
$releaseConstraints = Join-Path $releaseRepository 'output\pdf\TIMETABLE_AI_제약조건_안내.pdf'
& (Join-Path $PSScriptRoot 'build-manual.ps1') -Output $releaseManual
foreach ($releaseRequiredFile in @($releaseExample, $releaseManual, $releaseConstraints)) {
    if (-not (Test-Path -LiteralPath $releaseRequiredFile -PathType Leaf)) {
        throw "Required release content is missing: $releaseRequiredFile"
    }
}

dotnet test $releaseTests -c Release --logger 'console;verbosity=minimal'
if ($LASTEXITCODE -ne 0) { throw 'Release tests failed.' }
$releaseExampleProject = Join-Path $PSScriptRoot 'ReleaseExample\ReleaseExample.csproj'
dotnet run --project $releaseExampleProject -c Release -- --create $releaseExample
if ($LASTEXITCODE -ne 0) { throw 'Release example creation failed.' }
dotnet run --project $releaseExampleProject -c Release -- --verify $releaseExample
if ($LASTEXITCODE -ne 0) { throw 'Release example verification failed.' }
dotnet publish $releaseProject -c Release -p:Platform=x64 -p:RuntimeIdentifiers=win-x64 -p:PublishProfile=win-x64 -o $releaseStaging
if ($LASTEXITCODE -ne 0) { throw 'Release publish failed.' }
$releaseDiagnostics = Join-Path $releaseRoot ('diagnostics-' + [Guid]::NewGuid().ToString('N'))
dotnet publish (Join-Path $PSScriptRoot 'Diagnostics\Diagnostics.csproj') -c Release -r win-x64 --self-contained true -o $releaseDiagnostics
if ($LASTEXITCODE -ne 0) { throw 'Diagnostics tool publish failed.' }
foreach ($releaseDiagnosticFile in @('TimetableDiagnostics.exe', 'TimetableDiagnostics.dll', 'TimetableDiagnostics.deps.json', 'TimetableDiagnostics.runtimeconfig.json')) {
    Copy-Item -LiteralPath (Join-Path $releaseDiagnostics $releaseDiagnosticFile) -Destination $releaseStaging
}
Copy-Item -LiteralPath (Join-Path $releaseRepository 'docs\user-guide.md') -Destination (Join-Path $releaseStaging '사용안내.md')
Copy-Item -LiteralPath (Join-Path $releaseRepository 'docs\install-guide.txt') -Destination (Join-Path $releaseStaging '먼저 읽어주세요.txt')
Copy-Item -LiteralPath $releaseManual -Destination (Join-Path $releaseStaging '사용설명서.pdf')
Copy-Item -LiteralPath $releaseConstraints -Destination (Join-Path $releaseStaging '제약조건안내.pdf')
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'startup-check.cmd') -Destination (Join-Path $releaseStaging '실행점검.cmd')
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'collect-startup-crash.cmd') -Destination (Join-Path $releaseStaging '실행오류수집.cmd')
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'export-diagnostics.cmd') -Destination (Join-Path $releaseStaging '진단기록저장.cmd')
# Keep Microsoft's installer intact and verify its publisher before redistribution.
$releasePrerequisiteCache = Join-Path $releaseRoot 'prerequisites'
New-Item -ItemType Directory -Path $releasePrerequisiteCache -Force | Out-Null
$releasePrerequisite = Join-Path $releasePrerequisiteCache 'VC_redist.x64.exe'
if (-not (Test-Path -LiteralPath $releasePrerequisite)) {
    Invoke-WebRequest -Uri 'https://aka.ms/vc14/vc_redist.x64.exe' -OutFile $releasePrerequisite
}
$releaseSignature = Get-AuthenticodeSignature -LiteralPath $releasePrerequisite
if ($releaseSignature.Status -ne 'Valid' -or $releaseSignature.SignerCertificate.Subject -notmatch '(^|,\s*)O=Microsoft Corporation(,|$)') {
    throw 'The Visual C++ installer does not have a valid Microsoft signature.'
}
& (Join-Path $PSScriptRoot 'copy-release-licenses.ps1') -AssetsFile (Join-Path $releaseRepository 'TimetableScheduler\obj\project.assets.json') -Destination (Join-Path $releaseStaging 'ThirdPartyLicenses')
# Package the verified publish output into one Setup.exe with Inno Setup (ISCC). Not code-signed.
$releaseCompiler = @(
    $env:ISCC_PATH,
    (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),
    (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
    (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe')
) | Where-Object { $_ -and (Test-Path -LiteralPath $_) } | Select-Object -First 1
if (-not $releaseCompiler) { throw 'ISCC.exe (Inno Setup 6) was not found. Install it or set ISCC_PATH.' }
$releaseSetupName = "TIMETABLE-AI-$releaseVersion-Setup-x64"
& $releaseCompiler "/DAppVersion=$releaseVersion" "/DSourceDir=$releaseStaging" "/DPrerequisite=$releasePrerequisite" "/DOutputDir=$releaseRoot" (Join-Path $releaseRepository 'installer\TimetableScheduler.iss')
if ($LASTEXITCODE -ne 0) { throw 'Inno Setup compilation failed.' }
$releaseSetup = Join-Path $releaseRoot ($releaseSetupName + '.exe')
$releaseChecksum = (Get-FileHash -LiteralPath $releaseSetup -Algorithm SHA256).Hash.ToLowerInvariant()
[System.IO.File]::WriteAllText(($releaseSetup + '.sha256'), "$releaseChecksum  $releaseSetupName.exe`n", [System.Text.Encoding]::ASCII)
Write-Output "Setup: $releaseSetup"
Write-Output "SHA-256: $releaseChecksum"
Write-Output 'The installer is not code-signed. Run the install/update/uninstall checks in docs/release.md before distribution.'
