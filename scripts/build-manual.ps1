# Renders docs\manual\manual.html to a PDF with Microsoft Edge (headless). Screenshots are in docs\manual\shots.
param([string]$Output = (Join-Path $PSScriptRoot '..\output\pdf\TIMETABLE_AI_사용설명서.pdf'))
$ErrorActionPreference = 'Stop'
$edge = @("${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe", "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe") | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $edge) { throw 'Microsoft Edge was not found.' }
$html = (Resolve-Path (Join-Path $PSScriptRoot '..\docs\manual\manual.html')).Path
New-Item -ItemType Directory -Force (Split-Path -Parent $Output) | Out-Null
$Output = [System.IO.Path]::GetFullPath($Output)
if (Test-Path -LiteralPath $Output) { Remove-Item -LiteralPath $Output }
# Edge writes harmless diagnostics to stderr; Windows PowerShell turns redirected stderr into errors, so
# ignore it here and judge success by the PDF itself.
$previousPreference = $ErrorActionPreference
$ErrorActionPreference = 'Continue'
try { & $edge --headless --disable-gpu --no-pdf-header-footer "--print-to-pdf=$Output" ([System.Uri]$html).AbsoluteUri 2>$null | Out-Null }
finally { $ErrorActionPreference = $previousPreference }
if (-not (Test-Path -LiteralPath $Output)) { throw 'PDF was not created.' }
Write-Output "Manual: $Output"
