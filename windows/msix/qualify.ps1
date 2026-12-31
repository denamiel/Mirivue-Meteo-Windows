param([Parameter(Mandatory)][string]$Package)
$ErrorActionPreference='Stop'
$publisher='CN=MeteoWindowsDevelopmentOnly'
$packageName='MeteoWindows.Development'
if (Get-AppxPackage -Name $packageName) { throw 'Identité de test déjà installée' }
$cert=$null;$publicCert=$null
$certDir=Join-Path ([System.IO.Path]::GetTempPath()) ('MeteoDevCert-'+[guid]::NewGuid())
New-Item -ItemType Directory $certDir | Out-Null
try {
    $cert=New-SelfSignedCertificate -Subject $publisher -Type CodeSigningCert -CertStoreLocation 'Cert:\CurrentUser\My' -KeyExportPolicy NonExportable -NotAfter (Get-Date).AddDays(1)
    $publicCert=Join-Path $certDir 'public.cer'
    Export-Certificate -Cert $cert -FilePath $publicCert | Out-Null
    Import-Certificate -FilePath $publicCert -CertStoreLocation 'Cert:\LocalMachine\TrustedPeople' | Out-Null
    $sdk=Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin" -Directory | Where-Object { Test-Path "$($_.FullName)\x64\signtool.exe" } | Sort-Object Name -Descending | Select-Object -First 1
    if (!$sdk) { throw 'SignTool introuvable' }
    # Sign a disposable copy only. Never expose the development key or sign the Store artifact.
    $signed=Join-Path $certDir 'test.msix'
    Copy-Item $Package $signed
    & "$($sdk.FullName)\x64\signtool.exe" sign /fd SHA256 /sha1 $cert.Thumbprint $signed
    if ($LASTEXITCODE -ne 0) { throw 'Signature de développement échouée' }
    & "$($sdk.FullName)\x64\signtool.exe" verify /pa $signed
    if ($LASTEXITCODE -ne 0) { throw 'Signature de développement non vérifiée' }
    Add-AppxPackage -Path $signed -ErrorAction Stop
    $installed=Get-AppxPackage -Name $packageName
    if (!$installed -or $installed.Version.ToString() -ne '0.1.7.0') { throw 'Paquet non installé à la version attendue' }
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
[ComImport, Guid("2E941141-7F97-4756-BA1D-9DECDE894A3D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IApplicationActivationManager {
    [PreserveSig] int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string appUserModelId,[MarshalAs(UnmanagedType.LPWStr)] string arguments,uint options,out uint processId);
}
[ComImport, Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C")]
class ApplicationActivationManager {}
public static class ActivateMeteo {
    public static uint Run(string app,string args) {
        var manager=(IApplicationActivationManager)new ApplicationActivationManager();
        try { uint pid; int hr=manager.ActivateApplication(app,args,0,out pid); if(hr<0)Marshal.ThrowExceptionForHR(hr); return pid; }
        finally { Marshal.ReleaseComObject(manager); }
    }
}
'@
    $png=Join-Path $PWD 'msix-smoke.png'
    $log=Join-Path $PWD 'msix-error.txt'
    $args='--smoke "'+$png+'" "'+$log+'"'
    $processId=[ActivateMeteo]::Run($installed.PackageFamilyName+'!MeteoWindows',$args)
    $p=[System.Diagnostics.Process]::GetProcessById($processId)
    if (!$p.WaitForExit(60000)) { $p.Kill(); throw 'Délai du test MSIX' }
    if (Test-Path $log) { Get-Content $log; throw 'App reported smoke failure' }
    # ActivationManager launches a non-child process. Its exit code may be unavailable to PowerShell;
    # the fresh PNG plus end-of-smoke package identity below are required irrespective of exit code.
    $exitCode=$null; try { $exitCode=$p.ExitCode } catch { Write-Host 'Exit code unavailable for activated process' }
    Write-Host "Activated process exited; exit code: $exitCode"
    if (($null -ne $exitCode -and $exitCode -ne 0) -or !(Test-Path $png)) { throw 'MSIX launch failed' }
    $report=Get-Content (Join-Path $PWD 'meteo-glass-test.txt') -Raw
    if ($report -notmatch 'aide démarrage Store et portable OK' -or $report -notmatch 'English forecast and help OK') {throw 'Help or localization not exercised'}
    if ($report -notmatch 'MSIX identity: MeteoWindows.Development') { throw 'Identité du processus non confirmée' }
    if ($report -notmatch 'METEO_GEOCODING_WPF_OK') {throw 'Recherche WPF non qualifiée'}
    Write-Host $report
    Write-Host 'METEO_MSIX_INSTALLED_SMOKE_OK'
} finally {
    $installed=Get-AppxPackage -Name $packageName
    if ($installed) { Remove-AppxPackage -Package $installed.PackageFullName }
    if ($cert) {
       Remove-Item "Cert:\LocalMachine\TrustedPeople\$($cert.Thumbprint)" -ErrorAction SilentlyContinue
       Remove-Item "Cert:\CurrentUser\My\$($cert.Thumbprint)" -ErrorAction SilentlyContinue
    }
    Remove-Item -LiteralPath $certDir -Recurse -Force
}
