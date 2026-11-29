param(
    [string]$ApplicationPath=(Join-Path $PSScriptRoot '..\LORModingBase\LORModingBase\bin\Release\LORModingBase.exe'),
    [string]$GameRoot='G:\SteamLibrary\steamapps\common\Library Of Ruina',
    [string]$OutputDirectory=(Join-Path $PSScriptRoot '..\outputs\regression\full-game-api-20261130')
)
$ErrorActionPreference='Stop'
$ApplicationPath=[IO.Path]::GetFullPath($ApplicationPath);$OutputDirectory=[IO.Path]::GetFullPath($OutputDirectory)
[IO.Directory]::CreateDirectory($OutputDirectory)|Out-Null
[Console]::OutputEncoding=New-Object Text.UTF8Encoding($false)
$editor=[Reflection.Assembly]::LoadFrom($ApplicationPath)
$flags=[Reflection.BindingFlags]'Public,NonPublic,Static'
$count=0
function Check([bool]$Condition,[string]$Message){if(!$Condition){throw ('FAIL: '+$Message)};$script:count++;Write-Output ('PASS: '+$Message)}
function Invoke-Editor([string]$Type,[string]$Method,[object[]]$Arguments=@()){return ,$editor.GetType('LORModingBase.'+$Type).GetMethod($Method,$flags).Invoke($null,$Arguments)}
function Set-Editor([string]$Type,[string]$Field,$Value){$editor.GetType('LORModingBase.'+$Type).GetField($Field,$flags).SetValue($null,$Value)}
function Block([string]$Path){return (Invoke-Editor 'DLLEditor.CodeBlockDataManagement' 'GetBaseBlockFromTargetPathOrTitle' @($Path)).Copy()}
function Compile([string]$Source,[string]$Name){
    [IO.File]::WriteAllText((Join-Path $OutputDirectory ($Name+'.cs')),$Source)
    [object[]]$arguments=@($Source,$Name,$null)
    $success=$editor.GetType('LORModingBase.DLLEditor.CompileDLL').GetMethod('TryCompile',$flags).Invoke($null,$arguments)
    [IO.File]::WriteAllText((Join-Path $OutputDirectory ($Name+'.log')),[string]$arguments[2])
    Check $success ($Name+' compiles against the installed game: '+$arguments[2])
}
foreach($entry in @(@('USER_DATA_DIRECTORY',$OutputDirectory),@('CONFIG',(Join-Path $OutputDirectory 'config.json')),@('DIC_EXPORT_DATAS',(Join-Path $OutputDirectory 'exports')))){Set-Editor 'DS.PROGRAM_PATHS' $entry[0] $entry[1]}
[IO.File]::WriteAllText((Join-Path $OutputDirectory 'config.json'),(@{LORFolderPath=$GameRoot;isFirstLaunch=$false;localizeOption='cn';isDirectBaseModeExport=$false}|ConvertTo-Json))
Invoke-Editor 'DM.Config' 'LoadData'|Out-Null
Invoke-Editor 'DM.LocalizeCore' 'LoadAllDatas'|Out-Null
Invoke-Editor 'DLLEditor.CodeBlockDataManagement' 'LoadData'|Out-Null
Set-Editor 'DM.Config' 'CurrentWorkingDirectory' $OutputDirectory
Invoke-Editor 'DM.Config' 'CreateModFolderStructure' @($OutputDirectory)|Out-Null
$applicationRoot=Split-Path -Parent $ApplicationPath
$catalog=[IO.File]::ReadAllText((Join-Path $applicationRoot 'resources\GameApi.json'))|ConvertFrom-Json
Check ((Get-FileHash -LiteralPath (Join-Path $GameRoot 'LibraryOfRuina_Data\Managed\Assembly-CSharp.dll') -Algorithm SHA256).Hash -eq $catalog.AssemblyHash) 'The complete API catalog matches the installed game assembly hash'
$families=@{
    PassiveAbilityBase=@('GAME_API_PASSIVE','BASE_PASSIVE_CODES/BASE_KEY_CARD_PASSIVE')
    BattleUnitBuf=@('GAME_API_BUFF','BASE_UNIT_BUFF_CODES/BASE_BATTLE_UNIT_BUF')
    DiceCardAbilityBase=@('GAME_API_DICE','BASE_CARD_ABILITY_CODES/BASE_CARD_ABILITY')
    DiceCardSelfAbilityBase=@('GAME_API_CARD','BASE_CARD_ABILITY_SELF_CODES/BASE_DICE_CARD_SELF_ABILITY')
}
$roots=[Collections.Generic.List[LORModingBase.DLLEditor.CodeBlock]]::new();$index=950000
foreach($base in $catalog.Bases|Where-Object{$families.ContainsKey($_.Name)}){
    $group,$rootPath=$families[$base.Name]
    $actual=@{}
    foreach($file in Get-ChildItem -LiteralPath (Join-Path $applicationRoot ('codeBlockDictionary\'+$group)) -Filter '*.json'){
        $data=[IO.File]::ReadAllText($file.FullName)|ConvertFrom-Json
        Check (!$actual.ContainsKey($data.apiSignature[0])) ('Unique complete-interface entry: '+$base.Name+'.'+$data.apiSignature[0])
        $actual[$data.apiSignature[0]]=$true
        $root=Block $rootPath;$root.inputtedParameterList[0]=[string]$index;$index++
        $hook=Block ($group+'/'+$file.BaseName);$root.subCodeBlocks.Add($hook);$roots.Add($root)
    }
    Check ($actual.Count -eq $base.Members.Count) ('Every overridable member is represented: '+$base.Name)
    foreach($member in $base.Members){Check ($actual.ContainsKey($member.Signature)) ('Metadata coverage: '+$base.Name+'.'+$member.Signature)}
}
Check ($roots.Count -eq 287) 'All 287 core virtual methods and properties are represented'
$errors=Invoke-Editor 'DLLEditor.CodeBlockGuidance' 'Validate' (,$roots)
Check ($errors.Count -eq 0) ('Complete interface chains pass validation: '+($errors -join '; '))
$source=Invoke-Editor 'DLLEditor.CodeBlockGenerator' 'GenerateSource' @($roots,'FullGameApiProbe')
Compile $source 'all-core-interfaces'

$game=[Reflection.Assembly]::LoadFrom((Join-Path $GameRoot 'LibraryOfRuina_Data\Managed\Assembly-CSharp.dll'))
$enum=[Enum]::GetNames($game.GetType('KeywordBuf'))
$choices=[IO.File]::ReadAllText((Join-Path $applicationRoot 'codeBlockGroup\ENUM_KEY_WORD_BUF.json'))|ConvertFrom-Json
$values=@($choices|ForEach-Object{$_.Substring($_.LastIndexOf('-')+1)})
Check ($enum.Count -eq 94 -and @($enum|Where-Object{$values -notcontains $_}).Count -eq 0 -and $values.Count -eq $enum.Count) 'All 94 native keyword values are selectable without invented enum names'
$native=[IO.File]::ReadAllText((Join-Path $applicationRoot 'codeBlockGroup\ENUM_NATIVE_BUFF.json'))|ConvertFrom-Json
$constructible=@($catalog.Buffs|Where-Object CanConstruct)
Check ($catalog.Buffs.Count -eq 439 -and $constructible.Count -eq 404) 'All original status classes are cataloged with constructor accessibility'
Check ($native.Count -eq $constructible.Count) 'The original-status selector includes only directly constructible classes'
$constructors='using System; public static class NativeBuffConstructorProbe { public static void Check() { BattleUnitBuf value; '+(($constructible|ForEach-Object{'value = new '+$_.CSharpType+'();'}) -join [Environment]::NewLine)+' } }'
Compile $constructors 'all-public-native-statuses'
Write-Output ('PASS COUNT: '+$count)
