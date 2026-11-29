param(
    [string]$ApplicationPath=(Join-Path $PSScriptRoot '..\LORModingBase\LORModingBase\bin\Release\LORModingBase.exe'),
    [string]$GameRoot='G:\SteamLibrary\steamapps\common\Library Of Ruina',
    [string]$OutputDirectory=(Join-Path $PSScriptRoot ('..\outputs\regression\code-blocks-'+(Get-Date -Format 'yyyyMMdd-HHmmss')))
)
$ErrorActionPreference='Stop'
[Console]::OutputEncoding=New-Object Text.UTF8Encoding($false)
$ApplicationPath=[IO.Path]::GetFullPath($ApplicationPath)
$OutputDirectory=[IO.Path]::GetFullPath($OutputDirectory)
[IO.Directory]::CreateDirectory($OutputDirectory)|Out-Null
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase
$app=[Reflection.Assembly]::LoadFrom($ApplicationPath)
[Windows.Application]::ResourceAssembly=$app
$static=[Reflection.BindingFlags]'Public,NonPublic,Static'
$instance=[Reflection.BindingFlags]'Public,NonPublic,Instance'
$passed=0
function Check([bool]$Condition,[string]$Message){if(!$Condition){throw ('FAIL: '+$Message)};$script:passed++;Write-Output ('PASS: '+$Message)}
function Invoke-Library([string]$Type,[string]$Method,[object[]]$Arguments=@()){return ,$app.GetType('LORModingBase.'+$Type).GetMethod($Method,$static).Invoke($null,$Arguments)}
function Set-Library([string]$Type,[string]$Field,$Value){$app.GetType('LORModingBase.'+$Type).GetField($Field,$static).SetValue($null,$Value)}
function Block([string]$Path){return (Invoke-Library 'DLLEditor.CodeBlockDataManagement' 'GetBaseBlockFromTargetPathOrTitle' @($Path)).Copy()}
function Roots($Root){$list=[Collections.Generic.List[LORModingBase.DLLEditor.CodeBlock]]::new();$list.Add($Root);return ,$list}
function Names($Blocks){return @($Blocks|ForEach-Object{$_.title.Split(':')[-1]})}
function Children($Parent,$Roots){return Invoke-Library 'DLLEditor.CodeBlockGuidance' 'Children' @($Parent,$Roots)}
function Validate($Roots){return Invoke-Library 'DLLEditor.CodeBlockGuidance' 'Validate' (,$Roots)}
function Source($Roots){return Invoke-Library 'DLLEditor.CodeBlockGenerator' 'GenerateSource' @($Roots,'BlockLibraryProbe')}
function Compile([string]$Source,[string]$Name){
    [object[]]$arguments=@($Source,$Name,$null)
    $success=$app.GetType('LORModingBase.DLLEditor.CompileDLL').GetMethod('TryCompile',$static).Invoke($null,$arguments)
    [IO.File]::WriteAllText((Join-Path $OutputDirectory ($Name+'.log')),[string]$arguments[2])
    Check $success ('Generated code compiles against installed game DLLs: '+$Name+'; '+$arguments[2])
}
function Capture($Window,[string]$Name){
    $Window.UpdateLayout()
    $image=[Windows.Media.Imaging.RenderTargetBitmap]::new([int]$Window.ActualWidth,[int]$Window.ActualHeight,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $image.Render($Window);$encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new();$encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($image))
    $stream=[IO.File]::Create((Join-Path $OutputDirectory ($Name+'.png')));try{$encoder.Save($stream)}finally{$stream.Dispose()}
}
foreach($entry in @(@('USER_DATA_DIRECTORY',$OutputDirectory),@('CONFIG',(Join-Path $OutputDirectory 'config.json')),@('DIC_EXPORT_DATAS',(Join-Path $OutputDirectory 'exports')),@('DEBUG_TEST',(Join-Path $OutputDirectory 'debug.txt')))){Set-Library 'DS.PROGRAM_PATHS' $entry[0] $entry[1]}
[IO.File]::WriteAllText((Join-Path $OutputDirectory 'config.json'),(@{LORFolderPath=$GameRoot;isFirstLaunch=$false;localizeOption='cn';isDirectBaseModeExport=$false}|ConvertTo-Json))
Invoke-Library 'DM.Config' 'LoadData'|Out-Null
Invoke-Library 'DM.LocalizeCore' 'LoadAllDatas'|Out-Null
Invoke-Library 'DLLEditor.CodeBlockDataManagement' 'LoadData'|Out-Null
Invoke-Library 'DLLEditor.CodeBlockPresetDataManagerment' 'LoadData'|Out-Null
Set-Library 'DM.Config' 'CurrentWorkingDirectory' $OutputDirectory
Invoke-Library 'DM.Config' 'CreateModFolderStructure' @($OutputDirectory)|Out-Null
$dictionary=$app.GetType('LORModingBase.DLLEditor.CodeBlockDataManagement').GetField('loadedCodeBlocks',$static).GetValue($null)
$all=@($dictionary.Values|ForEach-Object{$_.Values})
Check ($all.Count -eq 598) 'All 598 library blocks, including the complete core API, are loaded'
Check (@($all|Where-Object{$_.title -notmatch '[\u4e00-\u9fff]' -or $_.description -notmatch '[\u4e00-\u9fff]'}).Count -eq 0) 'Every library block has a Chinese title and explanation'
Check (@($all|Where-Object{$_.parameterList.Count -ne $_.inputtedParameterList.Count -or $_.parameterList.Count -gt 6}).Count -eq 0) 'All parameter captions match editable fields'

$root=Block 'BASE_PASSIVE_CODES/BASE_KEY_CARD_PASSIVE'
$round=Block 'BASE_PASSIVE_CODES/BASE_ON_ROUND_START';$root.subCodeBlocks.Add($round);$roots=Roots $root
$available=Names (Children $round $roots)
Check ($available -contains 'TARGET_BLOCKS/SELF' -and $available -notcontains 'DICE_ACTIONS/POWER') 'A round-start parent offers targets and hides unavailable dice effects'
Check ($available -notcontains 'BASE_PASSIVE_CODES/BASE_ON_CREATED') 'Method bodies cannot accidentally contain another event method'
Check ($available -notcontains 'TARGET_ACTIONS/HEAL_HP') 'Target effects require a target selector first'
Check ((Names (Children $root $roots)) -notcontains 'BASE_PASSIVE_CODES/BASE_ON_ROUND_START') 'Already connected events are removed from the recommended choices'
Check (@((Children $round $roots)|Where-Object{$_.title.EndsWith(':FLOW_BLOCKS/CHANCE')}).Count -eq 1) 'The typed probability block takes precedence over duplicate legacy choices'
$roll=Block 'BASE_PASSIVE_CODES/BASE_ON_BEFORE_ROLL_DICE';$root.subCodeBlocks.Add($roll)
Check ((Names (Children $roll $roots)) -contains 'DICE_ACTIONS/POWER') 'Dice effects become available when the selected event supplies behavior'
$self=Block 'TARGET_BLOCKS/SELF';$round.subCodeBlocks.Add($self)
Check ((Names (Children $self $roots)) -contains 'TARGET_ACTIONS/HEAL_HP') 'A target selector exposes reusable target actions'
$counter=Block 'STATE_BLOCKS/CHANGE_COUNTER';$round.subCodeBlocks.Add($counter)
Check ((Validate $roots).Count -gt 0) 'Using a counter before declaring it is diagnosed'
$root.subCodeBlocks.Add((Block 'STATE_BLOCKS/DECLARE_COUNTER'))
Check ((Validate $roots).Count -eq 0) 'Declaring the matching counter resolves the diagnosis'
$root.subCodeBlocks.Add($round.Copy())
Check ((Validate $roots|Out-String) -match '重复') 'Duplicate events are diagnosed before compilation'
$root.subCodeBlocks.RemoveAt($root.subCodeBlocks.Count-1)
$heal=Block 'TARGET_ACTIONS/HEAL_HP';$self.subCodeBlocks.Add($heal);$heal.inputtedParameterList[0]='bad'
Check ((Validate $roots|Out-String) -match '整数') 'Non-numeric typed parameters are diagnosed in Chinese'
$heal.inputtedParameterList[0]='3'
$chance=Block 'FLOW_BLOCKS/CHANCE';$chance.inputtedParameterList[0]='101';$self.subCodeBlocks.Add($chance)
Check ((Validate $roots|Out-String) -match '0～100') 'Probabilities outside 0 to 100 are rejected'
$self.subCodeBlocks.Remove($chance)|Out-Null
$handRoot=Block 'BASE_CARD_ABILITY_SELF_CODES/BASE_DICE_CARD_SELF_ABILITY'
$hand=Block 'BASE_CARD_ABILITY_SELF_CODES/BASE_ON_ROUND_START_IN_HAND';$handRoot.subCodeBlocks.Add($hand)
Check ((Names (Children $hand (Roots $handRoot))) -notcontains 'ACTION_CARD_CODES/ACTION_DRAW_CARDS') 'Hand callbacks hide actions that dereference an unbound battle card owner'
$queryRoot=Block 'BASE_PASSIVE_CODES/BASE_KEY_CARD_PASSIVE';$queryRoot.subCodeBlocks.Add((Block 'BASE_PASSIVE_CODES/BASE_GET_DAMAGE_REDUCTION_ALL'))
Check ((Validate (Roots $queryRoot)|Out-String) -match '默认') 'A query without a default return value is diagnosed'
$duplicate=Block 'BASE_PASSIVE_CODES/BASE_KEY_CARD_PASSIVE';$duplicate.subCodeBlocks.Add((Block 'BASE_PASSIVE_CODES/BASE_ON_TAKE_DAMAGE'));$duplicate.subCodeBlocks.Add((Block 'PASSIVE_EFFECT_CODES/ON_TAKE_DAMAGE_RETALIATE'))
Check ((Validate (Roots $duplicate)|Out-String) -match '重复') 'Duplicate hooks are recognized even when their parameter names differ'
$duplicateRoots=Roots (Block 'BASE_PASSIVE_CODES/BASE_KEY_CARD_PASSIVE');$duplicateRoots.Add((Block 'BASE_PASSIVE_CODES/BASE_KEY_CARD_PASSIVE'))
Check ((Validate $duplicateRoots|Out-String) -match '脚本名重复') 'Duplicate class IDs are diagnosed before compilation'
$legacy=Block 'CUSTOM_BUFF_CODES/BUFF_ATK_UP_PER_STACK';$legacy.codes='this.stack = 0;'
Check ((Invoke-Library 'DLLEditor.CodeBlockGuidance' 'DescriptionOf' @($legacy)).Contains('旧代码') -and $legacy.codes -eq 'this.stack = 0;') 'Old saved code is preserved and clearly distinguished from the repaired library implementation'

# 将每个新块和修复后的完整效果放入有效上下文，在一个独立DLL中同时验证。
$matrix=[Collections.Generic.List[LORModingBase.DLLEditor.CodeBlock]]::new()
$cases=@{}
$id=940000
$resource=Join-Path ([IO.Path]::GetDirectoryName($ApplicationPath)) 'codeBlockDictionary'
foreach($file in Get-ChildItem -LiteralPath $resource -Recurse -Filter '*.json'){
    $data=[IO.File]::ReadAllText($file.FullName)|ConvertFrom-Json
    if($data.PSObject.Properties.Name -notcontains 'parameterTypes'){continue}
    $path=$file.Directory.Name+'/'+$file.BaseName
    $block=Block $path
    $family=if($path -match '^(BASE_UNIT_BUFF_CODES|CUSTOM_BUFF_CODES)/'){'BASE_UNIT_BUFF_CODES/BASE_BATTLE_UNIT_BUF'}elseif($path -match '^(BASE_CARD_ABILITY_SELF_CODES|CARD_SELF_CODES)/'){'BASE_CARD_ABILITY_SELF_CODES/BASE_DICE_CARD_SELF_ABILITY'}elseif($path -match '^DICE_ABILITY_CODES/'){'BASE_CARD_ABILITY_CODES/BASE_CARD_ABILITY'}else{'BASE_PASSIVE_CODES/BASE_KEY_CARD_PASSIVE'}
    $frame=Block $family;$frame.inputtedParameterList[0]=[string]$id;$id++
    if($block.codes.TrimStart() -match '^(public|protected|private)\s'){$frame.subCodeBlocks.Add($block)}
    else{
        $hook=if($block.requiredContext.Contains('behavior')){'BASE_PASSIVE_CODES/BASE_ON_BEFORE_ROLL_DICE'}elseif($block.requiredContext.Contains('attacker')){'BASE_PASSIVE_CODES/BASE_AFTER_TAKE_DAMAGE'}elseif($block.requiredContext.Contains('target')){'BASE_PASSIVE_CODES/BASE_ON_KILL'}elseif($block.requiredContext.Contains('unit')){'BASE_PASSIVE_CODES/BASE_ON_DIE_OTHER_UNIT'}else{'BASE_PASSIVE_CODES/BASE_ON_ROUND_START'}
        $event=Block $hook;$frame.subCodeBlocks.Add($event)
        if($path -match '^TARGET_(ACTIONS|CONDITIONS)/'){$selector=Block 'TARGET_BLOCKS/SELF';$event.subCodeBlocks.Add($selector);$selector.subCodeBlocks.Add($block)}
        else{$event.subCodeBlocks.Add($block)}
        if($path -match '^STATE_BLOCKS/'){$frame.subCodeBlocks.Insert(0,(Block 'STATE_BLOCKS/DECLARE_COUNTER'))}
        if($block.targetVariable){$block.subCodeBlocks.Add((Block 'TARGET_ACTIONS/HEAL_HP'))}
    }
    $matrix.Add($frame);$cases[$path]=$frame
}
Check ($matrix.Count -eq 95) 'The matrix covers 71 new blocks, 23 repaired effects and the native status selector'
$customBuf=Block 'BASE_UNIT_BUFF_CODES/BASE_BATTLE_UNIT_BUF'
$spyFields=[LORModingBase.DLLEditor.CodeBlock]::new();$spyFields.type='BASE';$spyFields.title='测试回调字段';$spyFields.codes='public int AddedCalls; public int AddedStackTotal; public bool BlockApplications; public override bool IsImmune(BattleUnitBuf buf) { return BlockApplications; }';$customBuf.subCodeBlocks.Add($spyFields)
$onAdd=Block 'BASE_UNIT_BUFF_CODES/BASE_ON_ADD_BUF'
$spyAction=[LORModingBase.DLLEditor.CodeBlock]::new();$spyAction.type='ACTION';$spyAction.title='测试添加状态回调';$spyAction.codes='AddedCalls++; AddedStackTotal += addedStack;';$onAdd.subCodeBlocks.Add($spyAction);$customBuf.subCodeBlocks.Add($onAdd)
$matrix.Add($customBuf)
$counterProbe=Block 'BASE_PASSIVE_CODES/BASE_KEY_CARD_PASSIVE';$counterProbe.inputtedParameterList[0]='940999'
$declare=Block 'STATE_BLOCKS/DECLARE_COUNTER';$declare.inputtedParameterList[0]='计数';$counterProbe.subCodeBlocks.Add($declare)
$counterRound=Block 'BASE_PASSIVE_CODES/BASE_ON_ROUND_START';$counterProbe.subCodeBlocks.Add($counterRound)
$increment=Block 'STATE_BLOCKS/CHANGE_COUNTER';$increment.inputtedParameterList[0]='计数';$counterRound.subCodeBlocks.Add($increment)
$compare=Block 'STATE_BLOCKS/IF_COUNTER';$compare.inputtedParameterList[0]='计数';$compare.inputtedParameterList[1]='==';$compare.inputtedParameterList[2]='2';$counterRound.subCodeBlocks.Add($compare)
$set=Block 'STATE_BLOCKS/SET_COUNTER';$set.inputtedParameterList[0]='计数';$set.inputtedParameterList[1]='7';$compare.subCodeBlocks.Add($set)
$matrix.Add($counterProbe)
$quoted=Block 'BASE_PASSIVE_CODES/BASE_KEY_CARD_PASSIVE';$quoted.inputtedParameterList[0]='941000'
$quotedRound=Block 'BASE_PASSIVE_CODES/BASE_ON_ROUND_START';$quoted.subCodeBlocks.Add($quotedRound)
$quotedTarget=Block 'TARGET_BLOCKS/SELF';$quotedRound.subCodeBlocks.Add($quotedTarget)
$quotedCard=Block 'TARGET_ACTIONS/ADD_MOD_CARD';$quotedCard.inputtedParameterList[0]='测试"包\path';$quotedTarget.subCodeBlocks.Add($quotedCard);$matrix.Add($quoted)
$zero=Block 'BASE_PASSIVE_CODES/BASE_KEY_CARD_PASSIVE';$zero.inputtedParameterList[0]='941001'
$zeroRound=Block 'BASE_PASSIVE_CODES/BASE_ON_ROUND_START';$zero.subCodeBlocks.Add($zeroRound)
$zeroTarget=Block 'TARGET_BLOCKS/SELF';$zeroRound.subCodeBlocks.Add($zeroTarget)
$zeroBuf=Block 'TARGET_ACTIONS/CUSTOM_BUF';$zeroBuf.inputtedParameterList[1]='0';$zeroTarget.subCodeBlocks.Add($zeroBuf);$matrix.Add($zero)
$errors=Validate $matrix
Check ($errors.Count -eq 0) ('All matrix chains pass structural validation: '+($errors -join '; '))
$source=Source $matrix
[IO.File]::WriteAllText((Join-Path $OutputDirectory 'matrix.cs'),$source)
Compile $source 'matrix'
Check ($source.Contains('@"测试""包\path"')) 'Mod package IDs are escaped as C# string literals'

# 对不依赖Unity场景的生成方法执行原生CLR调用，确认真实数值和状态变化。
$game=[Reflection.Assembly]::LoadFrom((Join-Path $GameRoot 'LibraryOfRuina_Data\Managed\Assembly-CSharp.dll'))
$compiled=[Reflection.Assembly]::LoadFrom((Join-Path $OutputDirectory 'Assemblies\matrix.dll'))
# 原版BattleUnitBuf同时有hide/Hide，绕过PowerShell不区分大小写的对象适配器。
Add-Type -TypeDefinition 'public static class NativeBlockProbe { public static System.Type TypeOf(object value) { return value.GetType(); } }'
function Instance-Of($Root){
    $class=[regex]::Match($Root.codes,'\bclass\s+([^\s:]+)').Groups[1].Value.Replace('{{0}}',$Root.inputtedParameterList[0])
    return [Activator]::CreateInstance($compiled.GetType('BlockLibraryProbe.'+$class,$true))
}
$speed=Instance-Of $cases['BASE_PASSIVE_CODES/BASE_SPEED_VALUE']
Check ($speed.GetType().GetMethod('GetSpeedDiceAdder').Invoke($speed,@(8)) -eq 1) 'Generated speed modifier returns the configured value in the native model'
$damageType=[Enum]::Parse($game.GetType('DamageType'),'Passive');$keyword=[Enum]::Parse($game.GetType('KeywordBuf'),'None')
$factor=Instance-Of $cases['BASE_PASSIVE_CODES/BASE_DAMAGE_FACTOR']
$value=$factor.GetType().GetMethod('DmgFactor').Invoke($factor,@(10,$damageType,$keyword))
Check ([Math]::Abs([double]$value-0.8) -lt 0.00001) 'Generated damage factor returns 80 percent rather than an additive value'
$stacked=Instance-Of $cases['CUSTOM_BUFF_CODES/BUFF_DEF_DOWN_PER_STACK'];[NativeBlockProbe]::TypeOf($stacked).GetField('stack',$instance).SetValue($stacked,3)
$value=[NativeBlockProbe]::TypeOf($stacked).GetMethod('DmgFactor').Invoke($stacked,@(10,$damageType,$keyword))
Check ([Math]::Abs([double]$value-1.03) -lt 0.00001 -and [NativeBlockProbe]::TypeOf($stacked).GetField('stack',$instance).GetValue($stacked) -eq 3) 'Repaired per-stack vulnerability computes its multiplier without clearing stacks'
$attack=Instance-Of $cases['CUSTOM_BUFF_CODES/BUFF_ATK_UP_PER_STACK'];[NativeBlockProbe]::TypeOf($attack).GetField('stack',$instance).SetValue($attack,4)
$behavior=[Activator]::CreateInstance($game.GetType('BattleDiceBehavior'))
[NativeBlockProbe]::TypeOf($attack).GetMethod('BeforeGiveDamage').Invoke($attack,@($behavior))|Out-Null
$bonus=$behavior.GetType().GetField('_statBonus',$instance).GetValue($behavior)
Check ($bonus.dmgRate -eq 4 -and [NativeBlockProbe]::TypeOf($attack).GetField('stack',$instance).GetValue($attack) -eq 4) 'Repaired per-stack damage really modifies the native dice bonus'
$runtimeCounter=Instance-Of $counterProbe
$runtimeCounter.GetType().GetMethod('OnRoundStart').Invoke($runtimeCounter,@())|Out-Null
$counterField=$runtimeCounter.GetType().GetField('_codexCounter_计数',$instance)
Check ($counterField.GetValue($runtimeCounter) -eq 1) 'A generated modular counter persists after the first event'
$runtimeCounter.GetType().GetMethod('OnRoundStart').Invoke($runtimeCounter,@())|Out-Null
Check ($counterField.GetValue($runtimeCounter) -eq 7) 'Nested modular conditions and actions execute in order on the second event'
$unit=[Activator]::CreateInstance($game.GetType('BattleUnitModel'),[object[]]@(12345))
[NativeBlockProbe]::TypeOf($unit).GetField('faction',$instance).SetValue($unit,[Enum]::Parse($game.GetType('Faction'),'Enemy'))
$provider=Instance-Of $cases['TARGET_ACTIONS/CUSTOM_BUF'];$provider.GetType().GetField('owner',$instance).SetValue($provider,$unit)
$provider.GetType().GetMethod('OnRoundStart').Invoke($provider,@())|Out-Null
$provider.GetType().GetMethod('OnRoundStart').Invoke($provider,@())|Out-Null
$detail=[NativeBlockProbe]::TypeOf($unit).GetField('bufListDetail',$instance).GetValue($unit)
$active=[NativeBlockProbe]::TypeOf($detail).GetMethod('GetActivatedBufList').Invoke($detail,@())
Check ($active.Count -eq 1 -and [NativeBlockProbe]::TypeOf($active[0]).GetField('stack',$instance).GetValue($active[0]) -eq 2) 'Custom status application reuses the native active status and accumulates stacks'
Check ([NativeBlockProbe]::TypeOf($active[0]).GetField('AddedCalls',$instance).GetValue($active[0]) -eq 2 -and [NativeBlockProbe]::TypeOf($active[0]).GetField('AddedStackTotal',$instance).GetValue($active[0]) -eq 2) 'Both first application and stacking invoke the modular OnAddBuf effect'
$zeroInstance=Instance-Of $zero;$zeroInstance.GetType().GetField('owner',$instance).SetValue($zeroInstance,$unit)
$zeroInstance.GetType().GetMethod('OnRoundStart').Invoke($zeroInstance,@())|Out-Null
Check ([NativeBlockProbe]::TypeOf($active[0]).GetField('AddedCalls',$instance).GetValue($active[0]) -eq 2) 'Zero stacks do not spuriously invoke the added-status effect'
[NativeBlockProbe]::TypeOf($active[0]).GetField('BlockApplications',$instance).SetValue($active[0],$true)
$provider.GetType().GetMethod('OnRoundStart').Invoke($provider,@())|Out-Null
Check ([NativeBlockProbe]::TypeOf($active[0]).GetField('stack',$instance).GetValue($active[0]) -eq 2 -and [NativeBlockProbe]::TypeOf($active[0]).GetField('AddedCalls',$instance).GetValue($active[0]) -eq 2) 'Rejected or immune stacking changes neither the stack nor the callback count'
[NativeBlockProbe]::TypeOf($active[0]).GetField('BlockApplications',$instance).SetValue($active[0],$false)
[NativeBlockProbe]::TypeOf($active[0]).GetMethod('Destroy').Invoke($active[0],@())|Out-Null
$provider.GetType().GetMethod('OnRoundStart').Invoke($provider,@())|Out-Null
Check ($active.Count -eq 2 -and ![Object]::ReferenceEquals($active[0],$active[1]) -and [NativeBlockProbe]::TypeOf($active[1]).GetField('stack',$instance).GetValue($active[1]) -eq 1) 'Adding after destruction creates a fresh active status instead of reviving the destroyed object'
Check ([NativeBlockProbe]::TypeOf($active[1]).GetField('AddedCalls',$instance).GetValue($active[1]) -eq 1) 'The replacement status receives its first-application callback exactly once'

$presets=$app.GetType('LORModingBase.DLLEditor.CodeBlockPresetDataManagerment').GetField('loadedCodeBlockPresets',$static).GetValue($null)
foreach($preset in $presets|Where-Object{$_.title.StartsWith('入门')}){
    Check ((Validate $preset.rootCodeBlocks).Count -eq 0) ('Beginner example has a valid modular chain: '+$preset.title)
    Compile (Source $preset.rootCodeBlocks) ('example-'+($preset.title.Substring(2,1)))
}
Check (@($presets|Where-Object{$_.title.StartsWith('入门')}).Count -eq 7) 'Seven beginner examples are present'

# 后续界面检查仍使用同一隔离工程，不读写用户的真实配置和模组。
$application=[Activator]::CreateInstance($app.GetType('LORModingBase.App'));$application.InitializeComponent()
[Windows.Application].GetField('_startupUri',$instance).SetValue($application,$null)
$application.ShutdownMode=[Windows.ShutdownMode]::OnExplicitShutdown
$main=[Activator]::CreateInstance($app.GetType('LORModingBase.MainWindow'));$application.MainWindow=$main
$main.ShowInTaskbar=$false;$main.Left=-10000;$main.Top=-10000;$main.Show()
Set-Library 'DM.Config' 'CurrentWorkingDirectory' $OutputDirectory
$editor=$null
try{
    $roots=Roots (Block 'BASE_PASSIVE_CODES/BASE_KEY_CARD_PASSIVE')
    $editorType=$app.GetType('LORModingBase.DLLEditor.DLLEditorMainWindow')
    $uiName='ui-block-'+[Guid]::NewGuid().ToString('N')
    $editor=[Activator]::CreateInstance($editorType,[object[]]@($uiName,$null,$roots))
    $editor.ShowInTaskbar=$false;$editor.Left=-10000;$editor.Top=-10000;$editor.Show()
    $select=$editorType.GetMethod('SelectBlock',$instance)
    $select.Invoke($editor,@($roots[0]))|Out-Null
    $list=$editor.FindName('LbxRecommendedBlocks')
    Check ($list.Items.Count -gt 20) 'Selecting a base highlights available child events in the assistant'
    Check (@($list.Items|Where-Object{$_.Block.title.Contains(':GAME_API_')}).Count -eq 0) 'Advanced interfaces do not crowd the beginner recommendations'
    $editor.FindName('ChkAdvancedChildren').IsChecked=$true
    Check (@($list.Items|Where-Object{$_.Block.title.Contains(':GAME_API_')}).Count -gt 70) 'The advanced checkbox exposes the complete compatible interface catalog'
    $editor.FindName('ChkAdvancedChildren').IsChecked=$false
    $choice=$list.Items|Where-Object{$_.Block.title.EndsWith(':BASE_PASSIVE_CODES/BASE_ON_ROUND_START')}|Select-Object -First 1
    $list.SelectedItem=$choice;$editor.FindName('BtnConnectChild').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    Check ($roots[0].subCodeBlocks.Count -eq 1) 'The assistant connects an event to the selected parent'
    $choice=$list.Items|Where-Object{$_.Block.title.EndsWith(':TARGET_BLOCKS/SELF')}|Select-Object -First 1
    $list.SelectedItem=$choice;$editor.FindName('BtnConnectChild').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    $choice=$list.Items|Where-Object{$_.Block.title.EndsWith(':TARGET_ACTIONS/HEAL_HP')}|Select-Object -First 1
    $list.SelectedItem=$choice;$editor.FindName('BtnConnectChild').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    $leaf=$roots[0].subCodeBlocks[0].subCodeBlocks[0].subCodeBlocks[0]
    $control=$editor.FindName('SqlCodeBlocks').Children|Where-Object{$_.Block -eq $leaf}|Select-Object -First 1
    Check (!$control.FindName('BtnAddNode').IsEnabled -and $control.FindName('WindowBg').StrokeThickness -eq 3) 'The selected action is highlighted and has no invalid child button'
    $control.FindName('TbxPara_0').Text='bad'
    Check (!$editor.FindName('BtnCompileDLL').IsEnabled -and $editor.FindName('TblValidation').Text.Contains('整数')) 'Invalid input disables compilation with an inline explanation'
    $control.FindName('TbxPara_0').Text='5'
    Check ($editor.FindName('BtnCompileDLL').IsEnabled -and $editor.FindName('TbxTextEditor').Text.Contains('RecoverHP(5)')) 'Correcting the parameter restores a compilable generated source'
    Check ([IO.File]::ReadAllText((Join-Path $OutputDirectory ('SourceFiles\'+$uiName+'.json'))).Contains('targetVariable')) 'Saved projects retain modular target bindings'
    Capture $editor 'assistant-action'
    $parent=$roots[0].subCodeBlocks[0].subCodeBlocks[0]
    $select.Invoke($editor,@($parent))|Out-Null
    $editor.FindName('TbxChildSearch').Text='恢复对象体力'
    Check ($list.Items.Count -eq 1 -and $list.Items[0].Name -eq '恢复对象体力') 'Searching filters only the compatible children of the selected parent'
    $editor.FindName('TbxChildSearch').Text=''
    $choice=$list.Items|Where-Object{$_.Block.title.EndsWith(':TARGET_ACTIONS/RECOVER_LIGHT')}|Select-Object -First 1
    $list.SelectedItem=$choice;$editor.FindName('BtnConnectChild').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    $light=$parent.subCodeBlocks[1]
    $control=$editor.FindName('SqlCodeBlocks').Children|Where-Object{$_.Block -eq $light}|Select-Object -First 1
    $control.FindName('BtnUp').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    Check ($parent.subCodeBlocks[0] -eq $light -and $editor.FindName('TbxTextEditor').Text.IndexOf('RecoverPlayPoint(1)') -lt $editor.FindName('TbxTextEditor').Text.IndexOf('RecoverHP(5)')) 'Moving an action updates both execution order and saved source'
    $control=$editor.FindName('SqlCodeBlocks').Children|Where-Object{$_.Block -eq $light}|Select-Object -First 1
    $control.FindName('BtnDelete').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    Check ($parent.subCodeBlocks.Count -eq 1 -and $editor.FindName('TblSelectedBlock').Text.Contains('自身')) 'Deleting an action returns selection to its parent'
    $select.Invoke($editor,@($roots[0].subCodeBlocks[0]))|Out-Null
    Capture $editor 'assistant-parent'
    $editor.Width=1120;$editor.Height=650
    Capture $editor 'assistant-small'
}finally{if($editor){$editor.Close()};$main.Close();$application.Shutdown()}
Write-Output ('PASS COUNT: '+$passed)
Write-Output ('Artifacts: '+$OutputDirectory)
