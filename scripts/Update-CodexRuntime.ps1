param(
    [Parameter(Mandatory=$true)][string]$ModRoot,
    [string]$ApplicationPath=''
)
$ErrorActionPreference='Stop'
if(!$ApplicationPath){$ApplicationPath=Join-Path $PSScriptRoot '..\LORModingBase\LORModingBase\bin\Release\LORModingBase.exe'}
$ApplicationPath=[IO.Path]::GetFullPath($ApplicationPath)
$editor=[Reflection.Assembly]::LoadFrom($ApplicationPath)
$flags=[Reflection.BindingFlags]'Public,NonPublic,Static'
$configType=$editor.GetType('LORModingBase.DM.Config')
$config=$configType.GetField('config',$flags).GetValue($null)
$config.LORFolderPath='G:\SteamLibrary\steamapps\common\Library Of Ruina'
$config.DLLCompilerPath=[IO.Path]::Combine([IO.Path]::GetDirectoryName($ApplicationPath),'compiler','csc.exe')
$configType.GetField('CurrentWorkingDirectory',$flags).SetValue($null,$ModRoot)
$projectPath=[IO.Path]::Combine($ModRoot,'SourceFiles','CodexReceptionProbe.json')
$listType=[Collections.Generic.List[LORModingBase.DLLEditor.CodeBlock]]
$jsonType=$editor.GetType('LORModingBase.Tools.JsonFile')
$blocks=$jsonType.GetMethod('LoadJsonFile',$flags).MakeGenericMethod($listType).Invoke($null,@($projectPath))
$support=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\tests\fixtures\CodexReception\ProbeSupport.cs'))
$probeBody=[regex]::Match($support,'(?s)namespace CodexReceptionProbe\s*\{(.*)\}\s*$').Groups[1].Value
foreach($block in $blocks){if($block.codes.Contains('public static class Probe')){$block.codes=$probeBody}}
foreach($block in @($blocks|Where-Object {$_.codes.Contains('class LocalizationSupportInitializer')})) {$blocks.Remove($block)|Out-Null}
$templatePath=[IO.Path]::Combine([IO.Path]::GetDirectoryName($ApplicationPath),'autoGenerateCodeBlock','LocalizationSupport.txt')
$source=[IO.File]::ReadAllText($templatePath).Replace('{{0}}','CodexReceptionProbe').Replace('{{1}}','codex.lormodingbase.reception.20261128')
$localeBlock=[LORModingBase.DLLEditor.CodeBlock]::new()
$localeBlock.type='BASE';$localeBlock.title='游戏语言切换支持';$localeBlock.description='使用BaseMod语言重载事件更新本模组核心书页文本。'
$localeBlock.codes=[regex]::Match($source,'(?s)namespace CodexReceptionProbe\s*\{(.*)\}\s*$').Groups[1].Value
foreach($match in [regex]::Matches($source,'(?m)^using ([\w.]+);')){$localeBlock.usings.Add($match.Groups[1].Value)}
$blocks.Add($localeBlock)
$generated=$editor.GetType('LORModingBase.DLLEditor.CodeBlockGenerator').GetMethod('GenerateSource',$flags).Invoke($null,[object[]]@($blocks,'CodexReceptionProbe'))
$arguments=[object[]]@($generated,'CodexReceptionProbe',$null)
$success=$editor.GetType('LORModingBase.DLLEditor.CompileDLL').GetMethod('TryCompile',$flags).Invoke($null,$arguments)
Write-Output $arguments[2]
if(!$success){throw 'Runtime update compilation failed; the previous DLL was preserved.'}
$jsonType.GetMethod('SaveJsonFile',$flags).MakeGenericMethod($listType).Invoke($null,[object[]]@($projectPath,$blocks))|Out-Null
[IO.File]::WriteAllText([IO.Path]::Combine($ModRoot,'Source','CodexReceptionProbe.cs'),$generated,(New-Object Text.UTF8Encoding($false)))
Copy-Item -LiteralPath (Join-Path $PSScriptRoot '..\tests\fixtures\CodexReception\ProbeSupport.cs') -Destination ([IO.Path]::Combine($ModRoot,'Source','ProbeSupport.cs'))
