param(
    [string]$Configuration = "Debug"
)

$ErrorActionPreference = "Stop"
$projectRoot = Split-Path -Parent $PSScriptRoot
$projectPath = Join-Path $projectRoot "TimetableScheduler\TimetableScheduler.csproj"
$testRoot = Join-Path ([System.IO.Path]::GetTempPath()) "TimetableScheduler-startup-smoke"
$outputRoot = Join-Path $testRoot "bin"
$baseOutputPath = "$outputRoot$([System.IO.Path]::DirectorySeparatorChar)"

dotnet build $projectPath --no-restore "-p:Configuration=$Configuration" "-p:Platform=x64" "-p:BaseOutputPath=$baseOutputPath"
if ($LASTEXITCODE -ne 0) {
    throw "Startup smoke-test build failed."
}

$appPath = Join-Path $outputRoot "x64\$Configuration\net10.0-windows10.0.19041.0\win-x64\TimetableScheduler.exe"
if (-not (Test-Path -LiteralPath $appPath)) {
    throw "Startup smoke-test executable was not produced: $appPath"
}

Add-Type -AssemblyName UIAutomationClient
# Run against a fresh, isolated data folder so the smoke test never opens or changes the user's real
# database in %LOCALAPPDATA%\TimetableScheduler. The folder is new, so this is also a first-run start.
$dataDirectory = Join-Path $testRoot ("data-" + [guid]::NewGuid().ToString("N"))
$previousDataDirectory = $env:TIMETABLE_DATA_DIRECTORY
$env:TIMETABLE_DATA_DIRECTORY = $dataDirectory
$process = Start-Process -FilePath $appPath -PassThru
try {
    Start-Sleep -Seconds 3
    $running = Get-Process -Id $process.Id -ErrorAction SilentlyContinue
    if ($null -eq $running) {
        throw "The app exited during the startup smoke test."
    }

    $processCondition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ProcessIdProperty,
        $process.Id)
    $window = [System.Windows.Automation.AutomationElement]::RootElement.FindFirst(
        [System.Windows.Automation.TreeScope]::Children,
        $processCondition)
    if ($null -eq $window) {
        throw "The app process started but did not expose a window."
    }

    Write-Host "Startup smoke test passed: $($window.Current.Name)"
}
finally {
    if (Get-Process -Id $process.Id -ErrorAction SilentlyContinue) {
        Stop-Process -Id $process.Id
        Wait-Process -Id $process.Id -ErrorAction SilentlyContinue
    }
    $env:TIMETABLE_DATA_DIRECTORY = $previousDataDirectory
    Remove-Item -LiteralPath $dataDirectory -Recurse -Force -ErrorAction SilentlyContinue
}
