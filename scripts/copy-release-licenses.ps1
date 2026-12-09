param(
    [Parameter(Mandatory = $true)][string]$AssetsFile,
    [Parameter(Mandatory = $true)][string]$Destination
)

$ErrorActionPreference = 'Stop'
$licenseAssets = Get-Content -LiteralPath $AssetsFile -Raw | ConvertFrom-Json
New-Item -ItemType Directory -Path $Destination -Force | Out-Null
$licenseIndex = [System.Collections.Generic.List[string]]::new()
$licenseIndex.Add('Third-party package notices. Package names, versions and copyright statements follow. Font licenses are in Assets/Fonts.')
foreach ($licenseLibrary in $licenseAssets.libraries.PSObject.Properties) {
    if ($licenseLibrary.Value.type -ne 'package') { continue }
    $licensePackagePath = $null
    foreach ($licenseRoot in $licenseAssets.packageFolders.PSObject.Properties.Name) {
        $licenseCandidate = Join-Path $licenseRoot $licenseLibrary.Value.path
        if (Test-Path -LiteralPath $licenseCandidate) { $licensePackagePath = $licenseCandidate; break }
    }
    if (-not $licensePackagePath) { throw "Package license source is missing: $($licenseLibrary.Name)" }
    $licenseNuspec = Get-ChildItem -LiteralPath $licensePackagePath -Filter '*.nuspec' -File | Select-Object -First 1
    $licenseMetadata = ([xml](Get-Content -LiteralPath $licenseNuspec.FullName)).package.metadata
    $licenseTarget = Join-Path $Destination ($licenseLibrary.Name.Replace('/', '-'))
    New-Item -ItemType Directory -Path $licenseTarget -Force | Out-Null
    Copy-Item -LiteralPath $licenseNuspec.FullName -Destination $licenseTarget
    $licenseIndex.Add("`n$($licenseLibrary.Name)`n$($licenseMetadata.authors)`n$($licenseMetadata.copyright)`n$($licenseMetadata.license.InnerText)`n$($licenseMetadata.licenseUrl)`n$($licenseMetadata.projectUrl)")
    $licenseFiles = Get-ChildItem -LiteralPath $licensePackagePath -Recurse -File | Where-Object {
        $_.Name -match '(?i)license|notice|copying|copyright' -and $_.Extension -in @('', '.txt', '.md')
    }
    foreach ($licenseFile in $licenseFiles) {
        $licenseRelative = $licenseFile.FullName.Substring($licensePackagePath.Length).TrimStart('\', '/')
        $licenseFileTarget = Join-Path $licenseTarget $licenseRelative
        New-Item -ItemType Directory -Path (Split-Path -Parent $licenseFileTarget) -Force | Out-Null
        Copy-Item -LiteralPath $licenseFile.FullName -Destination $licenseFileTarget
    }
    if ($licenseMetadata.license.type -eq 'expression') {
        $licenseExpression = $licenseMetadata.license.InnerText
        $licenseText = Join-Path $Destination ($licenseExpression + '.txt')
        if (-not (Test-Path -LiteralPath $licenseText)) {
            Invoke-WebRequest -Uri ("https://raw.githubusercontent.com/spdx/license-list-data/main/text/$licenseExpression.txt") -OutFile $licenseText
        }
    }
}
[System.IO.File]::WriteAllLines((Join-Path $Destination 'THIRD-PARTY-NOTICES.txt'), $licenseIndex, [System.Text.Encoding]::UTF8)
