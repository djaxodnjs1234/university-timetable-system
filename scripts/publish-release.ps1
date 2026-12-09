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
$releaseManual = Join-Path $releaseRepository 'output\pdf\TIMETABLE_AI_개발활동증빙_및_사용설명서_2026년1학기.pdf'
foreach ($releaseRequiredFile in @($releaseExample, $releaseManual)) {
    if (-not (Test-Path -LiteralPath $releaseRequiredFile -PathType Leaf)) {
        throw "Required release content is missing: $releaseRequiredFile"
    }
}

dotnet test $releaseTests -c Release --logger 'console;verbosity=minimal'
if ($LASTEXITCODE -ne 0) { throw 'Release tests failed.' }
dotnet run --project (Join-Path $PSScriptRoot 'ReleaseExample\ReleaseExample.csproj') -c Release -- --verify $releaseExample
if ($LASTEXITCODE -ne 0) { throw 'Release example verification failed.' }
dotnet publish $releaseProject -c Release -p:Platform=x64 -p:RuntimeIdentifiers=win-x64 -p:PublishProfile=win-x64 -o $releaseStaging
if ($LASTEXITCODE -ne 0) { throw 'Release publish failed.' }
Copy-Item -LiteralPath (Join-Path $releaseRepository 'docs\user-guide.md') -Destination (Join-Path $releaseStaging '사용안내.md')
Copy-Item -LiteralPath (Join-Path $releaseRepository 'docs\install-guide.txt') -Destination (Join-Path $releaseStaging '먼저 읽어주세요.txt')
Copy-Item -LiteralPath $releaseManual -Destination (Join-Path $releaseStaging '사용설명서.pdf')
$releaseExampleDirectory = Join-Path $releaseStaging '예시'
New-Item -ItemType Directory -Path $releaseExampleDirectory -Force | Out-Null
Copy-Item -LiteralPath $releaseExample -Destination $releaseExampleDirectory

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
$releasePrerequisiteDirectory = Join-Path $releaseStaging '필수설치'
New-Item -ItemType Directory -Path $releasePrerequisiteDirectory -Force | Out-Null
Copy-Item -LiteralPath $releasePrerequisite -Destination $releasePrerequisiteDirectory
& (Join-Path $PSScriptRoot 'copy-release-licenses.ps1') -AssetsFile (Join-Path $releaseRepository 'TimetableScheduler\obj\project.assets.json') -Destination (Join-Path $releaseStaging 'ThirdPartyLicenses')
$releaseZip = Join-Path $releaseRoot ($releaseName + '.zip')
Compress-Archive -Path (Join-Path $releaseStaging '*') -DestinationPath $releaseZip -Force
$releaseChecksum = (Get-FileHash -LiteralPath $releaseZip -Algorithm SHA256).Hash.ToLowerInvariant()
[System.IO.File]::WriteAllText(($releaseZip + '.sha256'), "$releaseChecksum  $releaseName.zip`n", [System.Text.Encoding]::ASCII)
Write-Output "Release ZIP: $releaseZip"
Write-Output "SHA-256: $releaseChecksum"
Write-Output 'Before distribution, complete the real-PC acceptance checks in the implementation plan.'
