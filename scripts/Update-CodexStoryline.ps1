param([Parameter(Mandatory=$true)][string]$ModRoot,[string]$ApplicationPath='')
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
$packageId=[string]$configType.GetMethod('GetCurrentModPackageId',$flags).Invoke($null,@())
$projectPath=[IO.Path]::Combine($ModRoot,'SourceFiles','CodexReceptionProbe.json')
$listType=[Collections.Generic.List[LORModingBase.DLLEditor.CodeBlock]]
$jsonType=$editor.GetType('LORModingBase.Tools.JsonFile')
$blocks=$jsonType.GetMethod('LoadJsonFile',$flags).MakeGenericMethod($listType).Invoke($null,@($projectPath))
foreach($block in @($blocks|Where-Object {$_.codes.Contains('class CustomStoryLineInitializer')})){$blocks.Remove($block)|Out-Null}
$relativeIcon='Resource/StoryIcons/codex-probe.png'
$icon=[IO.Path]::Combine($ModRoot,$relativeIcon)
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($icon))|Out-Null
if(!(Test-Path -LiteralPath $icon)){Copy-Item -LiteralPath (Join-Path $PSScriptRoot '..\LORModingBase\LORModingBase\Resources\icon.png') -Destination $icon}
$template=[IO.File]::ReadAllText([IO.Path]::Combine([IO.Path]::GetDirectoryName($ApplicationPath),'autoGenerateCodeBlock','CustomStoryLine.txt'))
$parameters=@('CodexReceptionProbe','codex.reception.story',$packageId,'CodexReceptionProbeStory',$relativeIcon,'0,5556')
$source=$template
for($i=0;$i-lt $parameters.Count;$i++){$source=$source.Replace('{{'+$i+'}}',$parameters[$i])}
$block=[LORModingBase.DLLEditor.CodeBlock]::new()
$block.type='BASE';$block.title='自定义故事线入口';$block.description='原版地图坐标(0,5556)，同故事类型按ID展开，使用原版书籍邀请流程。'
$block.codes=[regex]::Match($source,'(?s)namespace CodexReceptionProbe\s*\{(.*)\}\s*$').Groups[1].Value
foreach($match in [regex]::Matches($source,'(?m)^using ([\w.]+);')){$block.usings.Add($match.Groups[1].Value)}
$blocks.Add($block)
$generated=$editor.GetType('LORModingBase.DLLEditor.CodeBlockGenerator').GetMethod('GenerateSource',$flags).Invoke($null,[object[]]@($blocks,'CodexReceptionProbe'))
$arguments=[object[]]@($generated,'CodexReceptionProbe',$null)
$success=$editor.GetType('LORModingBase.DLLEditor.CompileDLL').GetMethod('TryCompile',$flags).Invoke($null,$arguments)
Write-Output $arguments[2]
if(!$success){throw 'Storyline compilation failed; the previous DLL was preserved.'}
$stagePath=[IO.Path]::Combine($ModRoot,'Data','StageInfo.xml')
$stageData=[LORModingBase.DM.XmlData]::new([string]$stagePath)
$stage=$stageData.rootDataNode.GetXmlDataNodesByPath('Stage')|Where-Object {$_.attribute['id']-eq '930401'}
if(!$stage){throw 'Reception 930401 was not found'}
$stage.SetXmlInfoByPath('StoryType','CodexReceptionProbeStory')|Out-Null
$stageData.SaveNodeData($stagePath)
$jsonType.GetMethod('SaveJsonFile',$flags).MakeGenericMethod($listType).Invoke($null,[object[]]@($projectPath,$blocks))|Out-Null
[IO.File]::WriteAllText([IO.Path]::Combine($ModRoot,'Source','CodexReceptionProbe.cs'),$generated,(New-Object Text.UTF8Encoding($false)))
[IO.File]::WriteAllText([IO.Path]::Combine($ModRoot,'Source','CustomStoryLine.cs'),$source,(New-Object Text.UTF8Encoding($false)))
[IO.File]::WriteAllText([IO.Path]::Combine($ModRoot,'Source','StoryLineParameters.json'),($parameters|ConvertTo-Json),(New-Object Text.UTF8Encoding($false)))
Write-Output 'Storyline deployed: package/story filtered, native position 0,5556, one existing reception, Book 31 x1.'
