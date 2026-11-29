<#
.SYNOPSIS
  Builds the FolderVault MSIX package.

.DESCRIPTION
  1. Publishes FolderVault (self-contained, win-x64).
  2. Stages the app, Assets\ and AppxManifest.xml (from Package.appxmanifest, with the version and
     identity filled in).
  3. Builds resources.pri (makepri) and packs the .msix (makeappx), both from the Windows SDK.

  The resulting .msix is UNSIGNED. That is what you upload to Partner Center: the Store signs it.
  Use -TestSign to also produce a copy signed with a self-signed certificate (plus the .cer) so you
  can install it on your own PC before submitting.

.EXAMPLE
  .\packaging\msix\build-msix.ps1 -Version 1.0.0

.EXAMPLE
  .\packaging\msix\build-msix.ps1 -Version 1.0.0 -TestSign `
    -IdentityName "12345YourName.FolderVault" -Publisher "CN=XXXXXXXX-XXXX-XXXX-XXXX-XXXXXXXXXXXX" -PublisherDisplayName "Your Name"
#>
[CmdletBinding()]
param(
    # App version: 1.2.3 becomes 1.2.3.0 (the Store requires the fourth part to be 0).
    [string] $Version = "1.0.0",

    # Partner Center > Product identity > Package/Identity/Name. Empty = keep the manifest value.
    [string] $IdentityName = "",
    # Partner Center > Product identity > Package/Identity/Publisher. Empty = keep the manifest value.
    [string] $Publisher = "",
    # Partner Center > Product identity > Package/Properties/PublisherDisplayName. Empty = keep the manifest value.
    [string] $PublisherDisplayName = "",

    # Also produce a test-signed copy + .cer for sideloading.
    [switch] $TestSign,

    # Use an existing publish folder instead of running dotnet publish.
    [string] $PublishDir = "",

    [string] $OutDir = "dist-msix"
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot "..\..")
$msixDir = $PSScriptRoot
if (-not [System.IO.Path]::IsPathRooted($OutDir)) { $OutDir = Join-Path $repoRoot $OutDir }
$workDir = Join-Path $repoRoot "obj\msix"
$stageDir = Join-Path $workDir "stage"

# --- Version -----------------------------------------------------------------------------------
$parts = @($Version.Split('-')[0].Split('.') | ForEach-Object { [int]$_ })
while ($parts.Count -lt 3) { $parts += 0 }
$msixVersion = "{0}.{1}.{2}.0" -f $parts[0], $parts[1], $parts[2]
Write-Host "MSIX version: $msixVersion"

# --- Windows SDK tools ---------------------------------------------------------------------------
function Find-SdkTool([string] $name) {
    $roots = @("${env:ProgramFiles(x86)}\Windows Kits\10\bin", "$env:ProgramFiles\Windows Kits\10\bin") | Where-Object { Test-Path $_ }
    $tool = $roots |
        ForEach-Object { Get-ChildItem -Path $_ -Directory -Filter "10.*" } |
        Sort-Object { [version]$_.Name } -Descending |
        ForEach-Object { Join-Path $_.FullName "x64\$name" } |
        Where-Object { Test-Path $_ } |
        Select-Object -First 1
    if (-not $tool) { throw "$name not found. Install the Windows 10/11 SDK." }
    return $tool
}
$makeappx = Find-SdkTool "makeappx.exe"
$makepri = Find-SdkTool "makepri.exe"
Write-Host "makeappx: $makeappx"

# --- Publish ------------------------------------------------------------------------------------
if (-not $PublishDir) {
    $PublishDir = Join-Path $repoRoot "publish\msix-app"
    & dotnet publish (Join-Path $repoRoot "src\FolderVault") -c Release -r win-x64 --self-contained true `
        "-p:Version=$Version" -o $PublishDir
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed" }
}
if (-not (Test-Path (Join-Path $PublishDir "FolderVault.exe"))) { throw "FolderVault.exe not found in $PublishDir" }

# --- Stage --------------------------------------------------------------------------------------
if (Test-Path $workDir) { Remove-Item $workDir -Recurse -Force }
New-Item -ItemType Directory -Force $stageDir | Out-Null
Copy-Item (Join-Path $PublishDir "*") $stageDir -Recurse -Force
Get-ChildItem $stageDir -Filter *.pdb -Recurse | Remove-Item -Force
Copy-Item (Join-Path $msixDir "Assets") (Join-Path $stageDir "Assets") -Recurse -Force

[xml] $manifest = Get-Content (Join-Path $msixDir "Package.appxmanifest") -Raw
$ns = New-Object System.Xml.XmlNamespaceManager($manifest.NameTable)
$ns.AddNamespace("m", "http://schemas.microsoft.com/appx/manifest/foundation/windows10")
$identity = $manifest.SelectSingleNode("/m:Package/m:Identity", $ns)
$identity.SetAttribute("Version", $msixVersion)
if ($IdentityName) { $identity.SetAttribute("Name", $IdentityName) }
if ($Publisher) { $identity.SetAttribute("Publisher", $Publisher) }
if ($PublisherDisplayName) {
    $manifest.SelectSingleNode("/m:Package/m:Properties/m:PublisherDisplayName", $ns).InnerText = $PublisherDisplayName
}
$publisherValue = $identity.GetAttribute("Publisher")
Write-Host "Identity: $($identity.GetAttribute('Name')) / $publisherValue"
$manifestPath = Join-Path $stageDir "AppxManifest.xml"
$manifest.Save($manifestPath)

# --- resources.pri (lets Windows pick the right logo size / unplated taskbar icon) ---------------
$priConfig = Join-Path $workDir "priconfig.xml"
& $makepri createconfig /cf $priConfig /dq en-US /pv 10.0.0 /o
if ($LASTEXITCODE -ne 0) { throw "makepri createconfig failed" }
& $makepri new /pr $stageDir /cf $priConfig /mn $manifestPath /of (Join-Path $stageDir "resources.pri") /o
if ($LASTEXITCODE -ne 0) { throw "makepri new failed" }

# --- Pack ---------------------------------------------------------------------------------------
New-Item -ItemType Directory -Force $OutDir | Out-Null
$msixPath = Join-Path $OutDir "FolderVault_${msixVersion}_x64.msix"
& $makeappx pack /d $stageDir /p $msixPath /o
if ($LASTEXITCODE -ne 0) { throw "makeappx pack failed" }
Write-Host "Store package (unsigned): $msixPath"

# --- Optional test signing ------------------------------------------------------------------------
if ($TestSign) {
    $signtool = Find-SdkTool "signtool.exe"
    $cert = Get-ChildItem Cert:\CurrentUser\My |
        Where-Object { $_.Subject -eq $publisherValue -and $_.NotAfter -gt (Get-Date) -and $_.HasPrivateKey } |
        Select-Object -First 1
    if (-not $cert) {
        Write-Host "Creating a self-signed test certificate for $publisherValue"
        $cert = New-SelfSignedCertificate -Type Custom -Subject $publisherValue `
            -KeyUsage DigitalSignature -FriendlyName "FolderVault MSIX test signing" `
            -CertStoreLocation "Cert:\CurrentUser\My" `
            -TextExtension @("2.5.29.37={text}1.3.6.1.5.5.7.3.3", "2.5.29.19={text}")
    }
    $signedPath = Join-Path $OutDir "FolderVault_${msixVersion}_x64_TestSigned.msix"
    Copy-Item $msixPath $signedPath -Force
    & $signtool sign /fd SHA256 /sha1 $cert.Thumbprint $signedPath
    if ($LASTEXITCODE -ne 0) { throw "signtool failed" }
    $cerPath = Join-Path $OutDir "FolderVault_TestCertificate.cer"
    Export-Certificate -Cert $cert -FilePath $cerPath | Out-Null
    Write-Host "Test-signed package: $signedPath"
    Write-Host "Test certificate:    $cerPath (install to Local Machine > Trusted People to sideload)"
}
