param([switch]$CheckOnly)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath($PSScriptRoot)
$minimumRelease = 461808
$runtimeRelease = 0
try {
    $runtimeRelease = (Get-ItemProperty -LiteralPath 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full' -Name Release).Release
} catch { }
$runtimeReady = $runtimeRelease -ge $minimumRelease
$compilerReady = @('csc.exe','Microsoft.CodeAnalysis.dll','Microsoft.CodeAnalysis.CSharp.dll','System.Collections.Immutable.dll' |
    Where-Object {![IO.File]::Exists([IO.Path]::Combine($root,'compiler',$_))}).Count -eq 0
$resourcesReady = @('resources','localize','autoGenerateCodeBlock','codeBlockDictionary','codeBlockPreset' |
    Where-Object {![IO.Directory]::Exists([IO.Path]::Combine($root,$_))}).Count -eq 0
$installer = [IO.Path]::Combine($root,'prerequisites','NDP48-x86-x64-AllOS-ENU.exe')
if ($CheckOnly) {
    [PSCustomObject]@{RuntimeReady=$runtimeReady;RuntimeRelease=$runtimeRelease;CompilerReady=$compilerReady;ResourcesReady=$resourcesReady;OfflineInstallerPresent=[IO.File]::Exists($installer)} | ConvertTo-Json
    exit 0
}
try {
    if (!$compilerReady -or !$resourcesReady) {
        throw 'Release files are incomplete. Extract the entire ZIP, including compiler and resource folders. See INSTALL.txt.'
    }
    if (!$runtimeReady) {
        if (![IO.File]::Exists($installer)) {
            throw '.NET Framework 4.7.2 or later is required. Install the Microsoft .NET Framework 4.8 runtime from https://go.microsoft.com/fwlink/?linkid=2088631 and run Start.cmd again.'
        }
        $signature = Get-AuthenticodeSignature -LiteralPath $installer
        if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation') {
            throw 'The .NET installer signature is invalid. Download a fresh copy from Microsoft.'
        }
        Write-Host 'The Microsoft .NET Framework installer will open. Follow its instructions and accept its license terms.'
        $process = Start-Process -FilePath $installer -ArgumentList '/norestart' -Verb RunAs -WindowStyle Normal -PassThru -Wait
        if ($process.ExitCode -in 1641,3010) {
            Write-Host 'Restart Windows, then run Start.cmd again.'
            exit 3010
        }
        if ($process.ExitCode -ne 0) { throw ('The .NET installer exited with code ' + $process.ExitCode) }
        $runtimeRelease = (Get-ItemProperty -LiteralPath 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full' -Name Release).Release
        if ($runtimeRelease -lt $minimumRelease) { throw 'Runtime installation is incomplete. Restart Windows and try again.' }
    }
    Start-Process -FilePath ([IO.Path]::Combine($root,'LORModingBase.exe')) -WorkingDirectory $root -WindowStyle Normal
} catch {
    Write-Host $_.Exception.Message -ForegroundColor Red
    exit 1
}
