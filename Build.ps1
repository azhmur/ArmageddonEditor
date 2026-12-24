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

$project = Join-Path $PSScriptRoot 'ArmageddonEditor.csproj'
$artifacts = Join-Path $PSScriptRoot 'artifacts'
$output = Join-Path $artifacts 'ArmageddonEditor'
$testProject = Join-Path $PSScriptRoot 'tests\Armageddon.Tests.csproj'
$testBin = Join-Path $PSScriptRoot "tests\bin\$Configuration\net48"
$tests = Join-Path $testBin 'Armageddon.Tests.exe'

dotnet build $testProject --configuration $Configuration
if ($LASTEXITCODE -ne 0) { throw 'Test build failed.' }
$testArguments = @()
if ($GameRoot) {
    $testArguments = @($GameRoot, $SampleDirectory, (Join-Path $artifacts 'tests'))
}
& $tests @testArguments
if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }

dotnet publish $project --configuration $Configuration --no-build --output $output
if ($LASTEXITCODE -ne 0) { throw 'Publishing failed.' }

$tested = Get-FileHash -LiteralPath (Join-Path $testBin 'ArmageddonEditor.exe')
$published = Get-FileHash -LiteralPath (Join-Path $output 'ArmageddonEditor.exe')
if ($tested.Hash -ne $published.Hash) {
    throw 'The published editor differs from the tested binary.'
}
Write-Host "Editor published in $output"
