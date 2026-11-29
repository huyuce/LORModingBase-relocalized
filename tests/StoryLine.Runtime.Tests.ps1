param([string]$ApplicationPath='',[string]$OutputDirectory='')
$ErrorActionPreference='Stop'
if(!$ApplicationPath){$ApplicationPath=Join-Path $PSScriptRoot '..\LORModingBase\LORModingBase\bin\Release\LORModingBase.exe'}
if(!$OutputDirectory){$OutputDirectory=Join-Path $PSScriptRoot '..\outputs\regression\storyline-20261129\runtime'}
$OutputDirectory=[IO.Path]::GetFullPath($OutputDirectory)
$appDirectory=[IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($ApplicationPath))
[IO.Directory]::CreateDirectory((Join-Path $OutputDirectory 'Assemblies'))|Out-Null
[IO.Directory]::CreateDirectory((Join-Path $OutputDirectory 'Resource\StoryIcons'))|Out-Null
Copy-Item -LiteralPath (Join-Path $PSScriptRoot '..\LORModingBase\LORModingBase\Resources\icon.png') -Destination (Join-Path $OutputDirectory 'Resource\StoryIcons\icon.png') -Force
$source=[IO.File]::ReadAllText((Join-Path $appDirectory 'autoGenerateCodeBlock\CustomStoryLine.txt'))
$parameters=@('RegressionStory','regression.harmony','RegressionMod','AuditStory','Resource/StoryIcons/icon.png','-950,5556')
for($i=0;$i-lt $parameters.Count;$i++){$source=$source.Replace('{{'+$i+'}}',$parameters[$i])}
$sourcePath=Join-Path $OutputDirectory 'StoryTemplate.cs'
[IO.File]::WriteAllText($sourcePath,$source)
$harness=Join-Path $PSScriptRoot 'fixtures\StoryLineRuntimeHarness.cs'
$exe=Join-Path $OutputDirectory 'Assemblies\StoryRuntime.exe'
& (Join-Path $appDirectory 'compiler\csc.exe') /nologo /target:exe ('/out:'+$exe) $sourcePath $harness
if($LASTEXITCODE-ne 0){throw 'Template simulation compilation failed'}
& $exe
if($LASTEXITCODE-ne 0){throw 'Template runtime simulation failed'}
