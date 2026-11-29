param(
    [string]$ApplicationPath=(Join-Path $PSScriptRoot '..\LORModingBase\LORModingBase\bin\Release\LORModingBase.exe'),
    [string]$GameRoot='G:\SteamLibrary\steamapps\common\Library Of Ruina',
    [string]$OutputDirectory=(Join-Path $PSScriptRoot ('..\outputs\regression\startup-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))),
    [ValidateSet('All','Fresh','Cancel','Missing','Existing')][string]$Scenario='All'
)
$ErrorActionPreference='Stop'
$ApplicationPath=[IO.Path]::GetFullPath($ApplicationPath)
$OutputDirectory=[IO.Path]::GetFullPath($OutputDirectory)
if($Scenario -eq 'All') {
    # 构建目录可能保留旧config.json；仅复制程序资源，避免把旧配置误当首次启动。
    $cleanApplication=Join-Path $OutputDirectory 'application'
    [IO.Directory]::CreateDirectory($cleanApplication)|Out-Null
    $source=Split-Path -Parent $ApplicationPath
    foreach($name in @('LORModingBase.exe','LORModingBase.exe.config','compiler','localize','resources','codeBlockGroup','autoGenerateCodeBlock','codeBlockDictionary','codeBlockPreset')) {
        $item=Join-Path $source $name
        if(Test-Path -LiteralPath $item){Copy-Item -LiteralPath $item -Destination $cleanApplication -Recurse}
    }
    $ApplicationPath=Join-Path $cleanApplication 'LORModingBase.exe'
    foreach($case in @('Fresh','Cancel','Missing','Existing')) {
        & powershell.exe -NoProfile -Sta -ExecutionPolicy Bypass -File $PSCommandPath -ApplicationPath $ApplicationPath -GameRoot $GameRoot -OutputDirectory (Join-Path $OutputDirectory $case) -Scenario $case
        if($LASTEXITCODE -ne 0) {throw ('Startup scenario failed: '+$case)}
    }
    exit 0
}
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase
$references=@([Windows.Application].Assembly.Location,[Windows.Media.Visual].Assembly.Location,[Windows.DependencyObject].Assembly.Location,'System.Core.dll','System.Xaml.dll')
Add-Type -Path (Join-Path $PSScriptRoot 'fixtures\StartupHarness.cs') -ReferencedAssemblies $references
[StartupHarness]::Run($ApplicationPath,$GameRoot,$OutputDirectory,$Scenario)
