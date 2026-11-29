param(
    [string]$MSBuildPath = 'C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe',
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '..\outputs\releases'),
    [string]$RuntimeInstallerPath = '',
    [switch]$SkipOfflineRuntime
)
$ErrorActionPreference = 'Stop'
$repo = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
if (![IO.File]::Exists($MSBuildPath)) { throw 'MSBuild was not found. Install the .NET desktop build tools and the .NET Framework 4.7.2 developer pack.' }
$solution = Get-ChildItem -LiteralPath (Join-Path $repo 'LORModingBase') -Filter '*.sln' | Select-Object -First 1
$staging = [IO.Path]::Combine([IO.Path]::GetTempPath(), 'LORModingBase-release-' + [Guid]::NewGuid().ToString('N'))
$application = [IO.Path]::Combine($staging, 'LORModingBase')
[IO.Directory]::CreateDirectory($application) | Out-Null
& $MSBuildPath $solution.FullName /restore /p:RestorePackagesConfig=true /p:Configuration=Release /m /nologo /v:minimal "/p:OutDir=$application\" "/p:BaseIntermediateOutputPath=$staging\obj\" "/p:IntermediateOutputPath=$staging\obj\Release\"
if ($LASTEXITCODE -ne 0) { throw 'Release build failed.' }
Copy-Item -LiteralPath (Join-Path $repo 'LICENSE') -Destination $application
Get-ChildItem -LiteralPath (Join-Path $repo 'distribution') -File | Copy-Item -Destination $application
if (!$SkipOfflineRuntime) {
    if (!$RuntimeInstallerPath) {
        $cache = [IO.Path]::Combine([Environment]::GetFolderPath('LocalApplicationData'), 'LORModingBase-build-cache')
        [IO.Directory]::CreateDirectory($cache) | Out-Null
        $RuntimeInstallerPath = [IO.Path]::Combine($cache, 'NDP48-x86-x64-AllOS-ENU.exe')
        if (![IO.File]::Exists($RuntimeInstallerPath)) {
            [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
            Invoke-WebRequest -UseBasicParsing -Uri 'https://download.microsoft.com/download/f/3/a/f3a6af84-da23-40a5-8d1c-49cc10c8e76f/NDP48-x86-x64-AllOS-ENU.exe' -OutFile $RuntimeInstallerPath
        }
    }
    $signature = Get-AuthenticodeSignature -LiteralPath $RuntimeInstallerPath
    if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation') { throw 'Microsoft runtime installer signature verification failed.' }
    $prerequisites = [IO.Path]::Combine($application, 'prerequisites')
    [IO.Directory]::CreateDirectory($prerequisites) | Out-Null
    [IO.File]::Copy($RuntimeInstallerPath, [IO.Path]::Combine($prerequisites, 'NDP48-x86-x64-AllOS-ENU.exe'))
}
$checks = & powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File (Join-Path $application 'Start.ps1') -CheckOnly | ConvertFrom-Json
if (!$checks.CompilerReady -or !$checks.ResourcesReady) { throw 'Release is missing compiler files or editor resources.' }
$hashes = Get-ChildItem -LiteralPath $application -Recurse -File | Sort-Object FullName | ForEach-Object {
    (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash + '  ' + $_.FullName.Substring($application.Length + 1).Replace('\','/')
}
[IO.File]::WriteAllLines((Join-Path $application 'SHA256SUMS.txt'), [string[]]$hashes, (New-Object Text.UTF8Encoding($false)))
[IO.Directory]::CreateDirectory($OutputDirectory) | Out-Null
$suffix = if ($SkipOfflineRuntime) {'-lite'} else {'-offline'}
$archive = [IO.Path]::Combine($OutputDirectory, 'LORModingBase-relocalized-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + $suffix + '.zip')
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($application, $archive, [IO.Compression.CompressionLevel]::Optimal, $true)
Write-Output ('Release: ' + $archive)
Write-Output ('Staging: ' + $application)
Get-FileHash -LiteralPath $archive -Algorithm SHA256
