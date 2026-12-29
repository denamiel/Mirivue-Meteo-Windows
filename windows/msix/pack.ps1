[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PackageName,
    [Parameter(Mandatory)][string]$Publisher,
    [Parameter(Mandatory)][string]$PublisherDisplayName,
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$Output,
    [switch]$Store
)
$ErrorActionPreference = 'Stop'
if ($PackageName -notmatch '^[A-Za-z0-9.-]{3,50}$' -or $Publisher -notmatch '^CN=' -or $Version -notmatch '^\d+\.\d+\.\d+\.0$') { throw 'Identité ou version invalide' }
if ($Store -and ($PackageName -eq 'MeteoWindows.Development' -or $Publisher -eq 'CN=MeteoWindowsDevelopmentOnly')) { throw 'Identité de production requise' }
$root = (Resolve-Path "$PSScriptRoot/../..").Path
$stage = Join-Path ([System.IO.Path]::GetTempPath()) ("MeteoMSIX-" + [guid]::NewGuid())
New-Item -ItemType Directory -Path $stage | Out-Null
try {
    dotnet publish "$root/windows/src/MeteoWindows.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:IncludeNativeLibrariesForSelfExtract=false -p:EnableCompressionInSingleFile=false -o $stage
    if ($LASTEXITCODE -ne 0) { throw 'Compilation échouée' }
    [xml]$manifest=Get-Content "$PSScriptRoot/AppxManifest.xml" -Raw
    $ns=New-Object System.Xml.XmlNamespaceManager($manifest.NameTable)
    $ns.AddNamespace('f','http://schemas.microsoft.com/appx/manifest/foundation/windows10')
    $identity=$manifest.SelectSingleNode('/f:Package/f:Identity',$ns)
    $identity.SetAttribute('Name',$PackageName);$identity.SetAttribute('Publisher',$Publisher);$identity.SetAttribute('Version',$Version)
    $manifest.SelectSingleNode('/f:Package/f:Properties/f:PublisherDisplayName',$ns).InnerText=$PublisherDisplayName
    $manifest.Save("$stage/AppxManifest.xml")
    New-Item -ItemType Directory "$stage/StoreAssets" | Out-Null
    Copy-Item "$root/windows/msix/assets/*.png" "$stage/StoreAssets/"
    Copy-Item "$root/LICENSE" "$stage/LICENSE-code.txt"
    Copy-Item "$root/package/contents/icons/LICENSE" "$stage/LICENSE-icones-MET.txt"
    Copy-Item "$root/windows/msix/PRIVACY.md" "$stage/CONFIDENTIALITE.txt"
    Copy-Item "$root/windows/msix/LICENSE-GEONAMES.txt" "$stage/LICENSE-GeoNames.txt"
    Copy-Item "$root/windows/msix/LICENSE-COMMUNES.txt" "$stage/LICENSE-Communes.txt"
    $sdk = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin" -Directory | Where-Object { Test-Path "$($_.FullName)\x64\makeappx.exe" } | Sort-Object Name -Descending | Select-Object -First 1
    if (!$sdk) { throw 'Windows SDK introuvable' }
    & "$($sdk.FullName)\x64\makeappx.exe" pack /d $stage /p $Output /o
    if ($LASTEXITCODE -ne 0) { throw 'MakeAppx a échoué' }
    Get-FileHash $Output -Algorithm SHA256
} finally { Remove-Item -LiteralPath $stage -Recurse -Force }
