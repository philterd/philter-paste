<#
.SYNOPSIS
    Builds Philter Paste for release and signs it with Azure Artifact Signing.

.DESCRIPTION
    For each platform this produces, in artifacts\<version>\:

      PhilterPaste-<version>-win-<platform>.zip   The app as a folder (run PhilterPaste.exe, no install).
                                                  Every file that isn't already signed (the exe, our DLLs,
                                                  unsigned third-party DLLs) is signed with Philterd's
                                                  certificate.
      PhilterPaste_<version>_<platform>.msix      The package for business customers. The files inside it
                                                  are signed the same way, then the package itself is signed.
                                                  Its Publisher is the certificate's subject, as signing
                                                  requires, in place of the Store's publisher.
      PhilterPaste_<version>_<platform>_store.msix
                                                  The package for Partner Center, with the Store identity from
                                                  Package.appxmanifest. The files inside are signed; the
                                                  package isn't, because the Store signs it. Not made with
                                                  -NoSign.

      PhilterPaste-<platform>.appinstaller        The App Installer file for business customers. Users open
                                                  this instead of the MSIX, and Windows then keeps Philter
                                                  Paste up to date from it. Its name has no version, so its
                                                  web address never changes.

    The version is the one in PhilterPaste\Package.appxmanifest. Raise it for every release: Windows only
    installs a higher version over an installed one.

    Where each file goes:
      - Partner Center (individuals buy in the Store): the _store.msix files.
      - Business customers (they buy from Philterd): send the signed .msix (or the zip). For customers who
        want automatic updates, upload the .msix and .appinstaller files to -DownloadUrl, replacing the
        previous .appinstaller files, and give them the .appinstaller link. Keep that address unlisted:
        anyone with it can install the full app, and App Installer can't sign in to a protected site. The
        web server must send .appinstaller files as application/appinstaller and .msix files as
        application/msix. Installed copies check the .appinstaller at launch and in the background, and
        update when it names a newer version.

    Signing settings come from signing.local.json next to this script, which git ignores so the account
    details stay out of the repository. Copy signing.local.json.example to signing.local.json and fill it
    in (it uses the same keys as Philter Desktop's):

      { "Endpoint": "https://eus.codesigning.azure.net/",
        "CodeSigningAccountName": "...",
        "CertificateProfileName": "..." }

    -Endpoint, -Account and -CertificateProfile override the file for one run.

    Signing signs in to Azure with DefaultAzureCredential. Before running, sign in with the Azure CLI
    (az login) or with Visual Studio, or set AZURE_CLIENT_ID, AZURE_TENANT_ID and AZURE_CLIENT_SECRET for a
    service principal. That identity needs the "Artifact Signing Certificate Profile Signer" role on the
    certificate profile.

.EXAMPLE
    .\build.ps1
    Tests, builds and signs x64 and ARM64.

.EXAMPLE
    .\build.ps1 -Platform x64 -NoSign
    An unsigned x64 build, to check the build without Azure. The unsigned MSIX won't install.
#>
[CmdletBinding()]
param(
    [ValidateSet('x64', 'ARM64')]
    [string[]] $Platform = @('x64', 'ARM64'),

    # Build without signing.
    [switch] $NoSign,

    # Don't run the unit tests first.
    [switch] $SkipTests,

    # Override signing.local.json's Endpoint, e.g. https://eus.codesigning.azure.net
    [string] $Endpoint,

    # Override signing.local.json's CodeSigningAccountName.
    [string] $Account,

    # Override signing.local.json's CertificateProfileName.
    [string] $CertificateProfile,

    # Where the release goes. Defaults to artifacts\ next to this script.
    [string] $OutputDir,

    # The unlisted web folder business customers update from; the .appinstaller files point there.
    # A placeholder: pass the real address.
    [string] $DownloadUrl = 'https://downloads.philterd.ai/philter-paste',

    # How often an installed copy checks for an update when it starts, in hours (0 = every launch).
    [ValidateRange(0, 255)]
    [int] $HoursBetweenUpdateChecks = 8
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

if (-not $OutputDir) { $OutputDir = Join-Path $PSScriptRoot 'artifacts' }

$project = Join-Path $PSScriptRoot 'PhilterPaste\PhilterPaste.csproj'
$testProject = Join-Path $PSScriptRoot 'PhilterPaste.Core.Tests\PhilterPaste.Core.Tests.csproj'
$manifestPath = Join-Path $PSScriptRoot 'PhilterPaste\Package.appxmanifest'
$timestampUrl = 'http://timestamp.acs.microsoft.com'

function Write-Step([string] $text) {
    Write-Host ''
    Write-Host "==> $text" -ForegroundColor Cyan
}

# Runs a program and stops the script if it fails.
function Invoke-Tool([string] $file, [string[]] $arguments) {
    & $file @arguments
    if ($LASTEXITCODE -ne 0) {
        throw "$([IO.Path]::GetFileName($file)) failed with exit code $LASTEXITCODE."
    }
}

# Fill signing values not given as parameters from signing.local.json (git ignores it).
$signingConfigPath = Join-Path $PSScriptRoot 'signing.local.json'
if (-not $NoSign -and (Test-Path -LiteralPath $signingConfigPath)) {
    try {
        $signingConfig = Get-Content -LiteralPath $signingConfigPath -Raw | ConvertFrom-Json
    }
    catch {
        throw "signing.local.json isn't valid JSON: $($_.Exception.Message)"
    }
    function Get-SigningValue([string] $name) {
        $property = $signingConfig.PSObject.Properties[$name]
        if ($property) { [string] $property.Value } else { '' }
    }
    if (-not $Endpoint) { $Endpoint = Get-SigningValue 'Endpoint' }
    if (-not $Account) { $Account = Get-SigningValue 'CodeSigningAccountName' }
    if (-not $CertificateProfile) { $CertificateProfile = Get-SigningValue 'CertificateProfileName' }
}

# Signing values, passed to every build so the MSIX and the exe use the same settings.
$signingProperties = @()
if ($Endpoint) { $signingProperties += "-p:ArtifactSigningEndpoint=$Endpoint" }
if ($Account) { $signingProperties += "-p:ArtifactSigningAccount=$Account" }
if ($CertificateProfile) { $signingProperties += "-p:ArtifactSigningCertificateProfile=$CertificateProfile" }

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'The .NET SDK (dotnet) was not found. Install the .NET 10 SDK and try again.'
}

[xml] $manifest = Get-Content -LiteralPath $manifestPath -Raw
$version = $manifest.Package.Identity.Version
$publisher = $manifest.Package.Identity.Publisher
$releaseDir = Join-Path $OutputDir $version

Write-Host "Philter Paste $version ($($Platform -join ', '))$(if ($NoSign) { ', unsigned' })"

# --- Signing setup -----------------------------------------------------------------------------------

$signTool = $null
$makeAppx = $null
$dlib = $null
$metadataPath = $null

if (-not $NoSign) {
    Write-Step 'Reading signing settings'
    Invoke-Tool dotnet (@('restore', $project, '-r', 'win-x64', '-p:Platform=x64', '--verbosity', 'quiet') + $signingProperties)

    $query = & dotnet msbuild $project -p:Configuration=Release -p:Platform=x64 -p:RuntimeIdentifier=win-x64 @signingProperties `
        -getProperty:ArtifactSigningEndpoint -getProperty:ArtifactSigningAccount -getProperty:ArtifactSigningCertificateProfile `
        -getProperty:PkgMicrosoft_ArtifactSigning_Client -getProperty:WindowsSDKBuildToolsBinVersionedArchFolder
    if ($LASTEXITCODE -ne 0) { throw "Couldn't read the project's properties:`n$query" }
    $props = ($query -join "`n" | ConvertFrom-Json).Properties

    if (-not $props.ArtifactSigningEndpoint -or -not $props.ArtifactSigningAccount -or -not $props.ArtifactSigningCertificateProfile) {
        throw 'Signing needs ArtifactSigningEndpoint, ArtifactSigningAccount and ArtifactSigningCertificateProfile. Copy signing.local.json.example to signing.local.json and fill it in, or pass -Endpoint, -Account and -CertificateProfile. (Use -NoSign to build without signing.)'
    }

    # signtool and the dlib must be the same architecture; both are x64 (x64 runs emulated on ARM64).
    $dlib = Join-Path $props.PkgMicrosoft_ArtifactSigning_Client 'bin\x64\Azure.CodeSigning.Dlib.dll'
    if (-not (Test-Path -LiteralPath $dlib)) { throw "The Artifact Signing client was not found at '$dlib'." }

    $signTool = Join-Path ($props.WindowsSDKBuildToolsBinVersionedArchFolder -replace '\\(x86|arm64)\\?$', '\x64') 'signtool.exe'
    if (-not (Test-Path -LiteralPath $signTool)) {
        $found = Get-ChildItem -Path (Join-Path $env:USERPROFILE '.nuget\packages\microsoft.windows.sdk.buildtools') -Filter signtool.exe -Recurse -ErrorAction SilentlyContinue |
            Where-Object { $_.Directory.Name -eq 'x64' } | Sort-Object FullName -Descending | Select-Object -First 1
        if (-not $found) { throw 'signtool.exe was not found. Restore packages (dotnet restore) and try again.' }
        $signTool = $found.FullName
    }

    # makeappx comes in the same package, next to signtool.
    $makeAppx = Join-Path (Split-Path -Parent $signTool) 'makeappx.exe'
    if (-not (Test-Path -LiteralPath $makeAppx)) { throw "makeappx.exe was not found next to $signTool." }

    Write-Host "Account $($props.ArtifactSigningAccount), profile $($props.ArtifactSigningCertificateProfile), $($props.ArtifactSigningEndpoint)"

    New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
    $metadataPath = Join-Path $OutputDir 'signing-metadata.json'
    [ordered]@{
        Endpoint               = $props.ArtifactSigningEndpoint
        CodeSigningAccountName = $props.ArtifactSigningAccount
        CertificateProfileName = $props.ArtifactSigningCertificateProfile
        CorrelationId          = "philter-paste-$version"
    } | ConvertTo-Json | Set-Content -LiteralPath $metadataPath -Encoding ASCII
}

function Invoke-Sign([string[]] $files) {
    # A few dozen files per call keeps the command line short; each call signs in to Azure once.
    for ($i = 0; $i -lt $files.Count; $i += 40) {
        $batch = $files[$i..([Math]::Min($i + 39, $files.Count - 1))]
        Invoke-Tool $signTool (@('sign', '/q', '/fd', 'SHA256', '/tr', $timestampUrl, '/td', 'SHA256', '/dlib', $dlib, '/dmdf', $metadataPath) + $batch)
    }
}

function Test-Signature([string] $file) {
    Invoke-Tool $signTool @('verify', '/pa', '/q', $file)
}

# Signs every exe and DLL in a folder that has no signature yet. Files Microsoft or another publisher
# signed keep their own signature.
function Invoke-SignFolder([string] $folder) {
    $unsigned = @(Get-ChildItem -LiteralPath $folder -Recurse -File -Include *.exe, *.dll |
        Where-Object { (Get-AuthenticodeSignature -LiteralPath $_.FullName).Status -eq 'NotSigned' } |
        ForEach-Object { $_.FullName })
    Write-Host "$($unsigned.Count) unsigned files"
    if ($unsigned.Count -gt 0) { Invoke-Sign $unsigned }
    Test-Signature (Join-Path $folder 'PhilterPaste.exe')
}

# Writes PhilterPaste-<arch>.appinstaller, which points at this release's MSIX on the download site.
# Updates: at launch (at most every $HoursBetweenUpdateChecks hours, without blocking the launch or
# prompting) and from a background task every 8 hours, so copies that stay in the tray update too.
# The app registers with Windows to start again, in the tray, when an update closes it.
function Write-AppInstaller([string] $Architecture, [string] $MsixName, [string] $Publisher) {
    $base = $DownloadUrl.TrimEnd('/')
    $name = "PhilterPaste-$Architecture.appinstaller"
    $esc = { param($s) [Security.SecurityElement]::Escape($s) }
    $xml = @"
<?xml version="1.0" encoding="utf-8"?>
<AppInstaller
    xmlns="http://schemas.microsoft.com/appx/appinstaller/2021"
    Version="$version"
    Uri="$(& $esc "$base/$name")">
  <MainPackage
      Name="$(& $esc $manifest.Package.Identity.Name)"
      Publisher="$(& $esc $Publisher)"
      Version="$version"
      ProcessorArchitecture="$Architecture"
      Uri="$(& $esc "$base/$MsixName")" />
  <UpdateSettings>
    <OnLaunch HoursBetweenUpdateChecks="$HoursBetweenUpdateChecks" ShowPrompt="false" UpdateBlocksActivation="false" />
    <AutomaticBackgroundTask />
  </UpdateSettings>
</AppInstaller>
"@
    [xml] $xml | Out-Null  # Stop here if it isn't well-formed.
    $path = Join-Path $releaseDir $name
    [IO.File]::WriteAllText($path, $xml, (New-Object Text.UTF8Encoding $false))
}

# --- Tests -------------------------------------------------------------------------------------------

if (-not $SkipTests) {
    # The name-detection test needs the PhEye model. Fetch it now (the Release build below would anyway;
    # the download checks its hashes and is skipped when the model is already there) and point the tests
    # at it. With PHEYE_MODEL_DIR set the test runs rather than skips, so a missing model fails the build.
    Write-Step 'Getting the name model for the tests'
    Invoke-Tool dotnet @('msbuild', $project, '-t:DownloadPhEyeModel', '-p:Configuration=Release',
        '-p:DownloadPhEyeModel=true', '-nologo', '-verbosity:minimal')

    Write-Step 'Running tests'
    $previousModelDir = $env:PHEYE_MODEL_DIR
    $env:PHEYE_MODEL_DIR = Join-Path $PSScriptRoot 'PhilterPaste\Models\ph-eye-pii-en-xsmall'
    try {
        Invoke-Tool dotnet @('test', $testProject, '-c', 'Release', '--verbosity', 'quiet')
    }
    finally {
        # build.ps1 runs in the caller's PowerShell: don't leave the variable set there.
        $env:PHEYE_MODEL_DIR = $previousModelDir
    }
}

# --- Build -------------------------------------------------------------------------------------------

if (Test-Path -LiteralPath $releaseDir) { Remove-Item -LiteralPath $releaseDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $releaseDir | Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem

foreach ($p in $Platform) {
    $rid = "win-$($p.ToLowerInvariant())"
    $workDir = Join-Path $OutputDir "work\$rid"
    if (Test-Path -LiteralPath $workDir) { Remove-Item -LiteralPath $workDir -Recurse -Force }

    # The app as a plain folder. It carries .NET and the Windows App SDK, so it runs without installing.
    Write-Step "Publishing the app folder ($p)"
    $publishDir = Join-Path $workDir 'app'
    Invoke-Tool dotnet (@('publish', $project, '-c', 'Release', "-p:Platform=$p", '-r', $rid, "-p:Version=$version",
            "-p:PublishDir=$publishDir\", '--verbosity', 'minimal') + $signingProperties)

    # Debug symbols stay out of the download.
    Get-ChildItem -LiteralPath $publishDir -Recurse -Filter *.pdb | Remove-Item -Force

    if (-not $NoSign) {
        Write-Step "Signing the app folder ($p)"
        Invoke-SignFolder $publishDir
    }

    $zip = Join-Path $releaseDir "PhilterPaste-$version-$rid.zip"
    [IO.Compression.ZipFile]::CreateFromDirectory($publishDir, $zip, [IO.Compression.CompressionLevel]::Optimal, $false)

    # The MSIX, built unsigned. Signing then unpacks it, signs the files inside, packs it again and signs
    # the package, so the exe is signed whether or not it runs from the package.
    Write-Step "Packaging the MSIX ($p)"
    $packageDir = Join-Path $workDir 'msix'
    Invoke-Tool dotnet (@('build', $project, '-c', 'Release', "-p:Platform=$p", '-r', $rid, "-p:Version=$version",
            '-p:GenerateAppxPackageOnBuild=true', '-p:AppxPackageSigningEnabled=false', '-p:AppxBundle=Never',
            "-p:AppxPackageDir=$packageDir\", '--verbosity', 'minimal') + $signingProperties)

    $msix = Get-ChildItem -LiteralPath $packageDir -Recurse -Filter *.msix | Select-Object -First 1
    if (-not $msix) { throw "The build didn't produce an MSIX in $packageDir." }

    $downloadName = $msix.Name                                   # PhilterPaste_<version>_<arch>.msix
    $storeName = $msix.BaseName + '_store' + $msix.Extension     # PhilterPaste_<version>_<arch>_store.msix
    $downloadPublisher = $publisher

    if ($NoSign) {
        Copy-Item -LiteralPath $msix.FullName -Destination (Join-Path $releaseDir $downloadName)
    }
    else {
        Write-Step "Signing the files in the MSIX ($p)"
        $layoutDir = Join-Path $workDir 'msix-layout'
        Invoke-Tool $makeAppx @('unpack', '/p', $msix.FullName, '/d', $layoutDir, '/o')
        # makeappx writes these again when it packs; the signature files come from signing.
        foreach ($generated in @('AppxBlockMap.xml', '[Content_Types].xml', 'AppxSignature.p7x', 'AppxMetadata')) {
            $path = Join-Path $layoutDir $generated
            if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Recurse -Force }
        }
        Invoke-SignFolder $layoutDir

        # The Store MSIX keeps the Store's identity from Package.appxmanifest. The Store signs it on
        # submission, so the package itself stays unsigned; the files inside are signed.
        Write-Step "Packing the Store MSIX ($p)"
        Invoke-Tool $makeAppx @('pack', '/d', $layoutDir, '/p', (Join-Path $releaseDir $storeName), '/h', 'SHA256', '/o')

        # The download MSIX is signed with Philterd's certificate, so its Publisher must be the
        # certificate's subject. Read it from the exe just signed with that certificate.
        $downloadPublisher = (Get-AuthenticodeSignature -LiteralPath (Join-Path $layoutDir 'PhilterPaste.exe')).SignerCertificate.Subject
        $layoutManifestPath = Join-Path $layoutDir 'AppxManifest.xml'
        $layoutManifest = New-Object Xml.XmlDocument
        $layoutManifest.PreserveWhitespace = $true
        $layoutManifest.Load($layoutManifestPath)
        $layoutManifest.Package.Identity.Publisher = $downloadPublisher
        $layoutManifest.Save($layoutManifestPath)
        Write-Host "Download MSIX publisher: $downloadPublisher"

        Write-Step "Signing the download MSIX ($p)"
        $downloadPath = Join-Path $releaseDir $downloadName
        Invoke-Tool $makeAppx @('pack', '/d', $layoutDir, '/p', $downloadPath, '/h', 'SHA256', '/o')
        Invoke-Sign @($downloadPath)
        Test-Signature $downloadPath
    }

    Write-AppInstaller -Architecture $p.ToLowerInvariant() -MsixName $downloadName -Publisher $downloadPublisher
}

Remove-Item -LiteralPath (Join-Path $OutputDir 'work') -Recurse -Force -ErrorAction SilentlyContinue
if ($metadataPath) { Remove-Item -LiteralPath $metadataPath -Force -ErrorAction SilentlyContinue }

Write-Step 'Done'
Get-ChildItem -LiteralPath $releaseDir | ForEach-Object {
    '{0,-45} {1,8:N0} MB' -f $_.Name, ($_.Length / 1MB)
}
if ($NoSign) { Write-Host 'Unsigned: the MSIX will not install until it is signed.' -ForegroundColor Yellow }
if (-not $NoSign) {
    Write-Host "Store: upload the _store.msix files in Partner Center. Business updates: upload the other .msix and .appinstaller files to $DownloadUrl/."
}
