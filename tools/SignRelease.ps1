[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$CertificateFile,
    [Parameter(Mandatory)][string]$Provider,
    [Parameter(Mandatory)][string]$KeyContainer,
    [string]$SignTool = 'signtool.exe'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$app = Join-Path $root 'artifacts\ArmageddonEditor\ArmageddonEditor.exe'
$tested = Join-Path $root 'tests\bin\Release\net48\ArmageddonEditor.exe'
$url = 'https://github.com/azhmur/ArmageddonEditor'
$version = (Get-Item -LiteralPath $app).VersionInfo.ProductVersion
$certificate = [System.Security.Cryptography.X509Certificates.X509Certificate2]::new(
    (Resolve-Path -LiteralPath $CertificateFile).Path
)
if ($certificate.HasPrivateKey) { throw 'Provide a public .cer file for the hardware certificate.' }
if ((Get-FileHash -LiteralPath $app).Hash -ne (Get-FileHash -LiteralPath $tested).Hash) {
    throw 'Run Build.ps1 first. Only the tested Release build can be signed.'
}

# The smart-card provider handles its own PIN prompt.
& $SignTool sign /fd SHA256 /f $CertificateFile /csp $Provider /kc $KeyContainer /d "Armageddon Campaign Editor $version" /du $url $app
if ($LASTEXITCODE) { throw 'SignTool signing failed.' }
& $SignTool timestamp /tr http://time.certum.pl /td SHA256 $app
if ($LASTEXITCODE) { throw 'Timestamp failed. Do not publish this file.' }
& $SignTool verify /pa /tw $app
if ($LASTEXITCODE) { throw 'Authenticode verification failed.' }
$signature = Get-AuthenticodeSignature -LiteralPath $app
if ($signature.Status -ne 'Valid' -or !$signature.TimeStamperCertificate -or
    $signature.SignerCertificate.Thumbprint -ne $certificate.Thumbprint) {
    throw 'The timestamp or signing certificate does not match.'
}
Get-FileHash -LiteralPath $app
