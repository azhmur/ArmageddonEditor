[CmdletBinding()]
param(
    [ValidateSet('Release', 'Debug')]
    [string]$Configuration = 'Release',
    [string]$GameRoot,
    [string]$SampleDirectory
)

$ErrorActionPreference = 'Stop'
if ([bool]$GameRoot -ne [bool]$SampleDirectory) {
    throw 'To run integration tests, provide both GameRoot and SampleDirectory.'
}

$solution = Join-Path $PSScriptRoot 'ArmageddonEditor.sln'
$artifacts = Join-Path $PSScriptRoot 'artifacts'
$application = Join-Path $PSScriptRoot "src\ArmageddonEditor\bin\$Configuration\net48"
$tests = Join-Path $PSScriptRoot "tests\Armageddon.Tests\bin\$Configuration\net48\Armageddon.Tests.exe"

dotnet build $solution --configuration $Configuration
if ($LASTEXITCODE -ne 0) { throw 'Solution build failed.' }

$testArguments = @()
if ($GameRoot) {
    $testArguments = @($GameRoot, $SampleDirectory, (Join-Path $artifacts 'tests'))
}
& $tests @testArguments
if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }

$output = Join-Path $artifacts 'ArmageddonEditor'
New-Item -ItemType Directory -Force -Path $output | Out-Null
foreach ($file in 'ArmageddonEditor.exe', 'ArmageddonEditor.exe.config', 'Armageddon.Core.dll') {
    Copy-Item -LiteralPath (Join-Path $application $file) -Destination $output -Force
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'docs\QuickStart.txt') -Destination $output -Force
Write-Host "Editor built in $output"
