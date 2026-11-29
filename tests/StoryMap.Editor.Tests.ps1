param(
    [string]$ApplicationPath='',
    [string]$OutputDirectory=''
)
$ErrorActionPreference='Stop'
if(!$ApplicationPath){$ApplicationPath=Join-Path $PSScriptRoot '..\LORModingBase\LORModingBase\bin\Release\LORModingBase.exe'}
if(!$OutputDirectory){$OutputDirectory=Join-Path $PSScriptRoot '..\outputs\regression\storyline-20261129\editor'}
$OutputDirectory=[IO.Path]::GetFullPath($OutputDirectory)
[IO.Directory]::CreateDirectory($OutputDirectory)|Out-Null
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase
$assembly=[Reflection.Assembly]::LoadFrom([IO.Path]::GetFullPath($ApplicationPath))
[Windows.Application]::ResourceAssembly=$assembly
$static=[Reflection.BindingFlags]'Public,NonPublic,Static'
$instance=[Reflection.BindingFlags]'Public,NonPublic,Instance'
$passed=0
function Check([bool]$Condition,[string]$Message){if(!$Condition){throw ('FAIL: '+$Message)};$script:passed++;Write-Output ('PASS: '+$Message)}
function Set-Editor([string]$Type,[string]$Field,$Value){$assembly.GetType('LORModingBase.'+$Type).GetField($Field,$static).SetValue($null,$Value)}
function Capture($window,[string]$Name){
    $window.UpdateLayout();$window.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::Render)
    $bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new([int]$window.ActualWidth,[int]$window.ActualHeight,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($window);$encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new();$encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream=[IO.File]::Create((Join-Path $OutputDirectory ($Name+'.png')));try{$encoder.Save($stream)}finally{$stream.Dispose()}
}
foreach($entry in @(@('USER_DATA_DIRECTORY',$OutputDirectory),@('CONFIG',(Join-Path $OutputDirectory 'config.json')),@('DIC_EXPORT_DATAS',(Join-Path $OutputDirectory 'exports')),@('DEBUG_TEST',(Join-Path $OutputDirectory 'debug.txt')))){Set-Editor 'DS.PROGRAM_PATHS' $entry[0] $entry[1]}
[IO.File]::WriteAllText((Join-Path $OutputDirectory 'config.json'),' {"isFirstLaunch":false,"localizeOption":"cn"}')
$application=[Activator]::CreateInstance($assembly.GetType('LORModingBase.App'));$application.InitializeComponent()
# 测试自行创建主窗口，避免启动事件再创建一个窗口并重置静态数据。
[Windows.Application].GetField('_startupUri',$instance).SetValue($application,$null)
$application.ShutdownMode=[Windows.ShutdownMode]::OnExplicitShutdown
$main=[Activator]::CreateInstance($assembly.GetType('LORModingBase.MainWindow'));$application.MainWindow=$main
$main.ShowInTaskbar=$false;$main.Left=-10000;$main.Top=-10000;$main.Show()
$picker=$null
try {
    $workspace=Join-Path $OutputDirectory 'mod';[IO.Directory]::CreateDirectory($workspace)|Out-Null
    Set-Editor 'DM.Config' 'CurrentWorkingDirectory' $workspace
    $pickerType=$assembly.GetType('LORModingBase.SubWindows.Global_MapPositionPicker')
    $script:position='';$script:icon=''
    $picker=[Activator]::CreateInstance($pickerType,[object[]]@([Action[string]]{param($v)$script:position=$v},'0,5556','',[Action[string]]{param($v)$script:icon=$v}))
    $picker.ShowInTaskbar=$false;$picker.Left=-10000;$picker.Top=-10000;$picker.Show();$picker.UpdateLayout()
    $references=$picker.FindName('ReferenceCanvas')
    $images=@($references.Children|Where-Object {$_ -is [Windows.Controls.Image]})
    Check ($images.Count -eq 49) 'All 42 native nodes and 7 chapter icons are displayed using only the outline layer'
    $resourceDirectory=Join-Path ([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($ApplicationPath))) 'resources\StoryMap'
    $coordinates=[IO.File]::ReadAllText((Join-Path $resourceDirectory 'Coordinates.json'))|ConvertFrom-Json
    $fullSprites=$true
    foreach($node in @($coordinates.Nodes)+@($coordinates.Chapters)) {
        $layer=$node.Layers[0]
        $image=$images|Where-Object {$_.Source.UriSource.LocalPath.EndsWith($layer.Image)}
        if($image.Source.PixelWidth-ne $layer.PixelWidth -or $image.Source.PixelHeight-ne $layer.PixelHeight){$fullSprites=$false}
        if([Math]::Abs($image.Width/$image.Height-$layer.PixelWidth/$layer.PixelHeight)-gt 0.001){$fullSprites=$false}
    }
    Check $fullSprites 'All outline exports restore native transparent padding and preserve the sprite aspect ratio'
    $rats=$images|Where-Object {$_.Source.UriSource.LocalPath.EndsWith('Rats-Icon.png')}
    $thumb=$images|Where-Object {$_.Source.UriSource.LocalPath.EndsWith('TheThumb-Icon.png')}
    $scale=$pickerType.GetField('MAP_SCALE',$static).GetRawConstantValue()
    Check ([Math]::Abs($rats.Width-179.2*$scale)-lt 0.001) 'Native prefab icon dimensions use the common map scale'
    $dx=[Windows.Controls.Canvas]::GetLeft($thumb)-[Windows.Controls.Canvas]::GetLeft($rats)
    $dy=[Windows.Controls.Canvas]::GetTop($thumb)-[Windows.Controls.Canvas]::GetTop($rats)
    Check ([Math]::Abs($dx-(-650*$scale))-lt 0.001 -and [Math]::Abs($dy-(-(5284-250)*$scale))-lt 0.001) 'Horizontal and vertical distances use exactly the same scale'
    Check ($picker.FindName('MapScroll').ScrollableHeight -gt 1000) 'The entire native map can be scrolled without compressing its height'
    $resource=Join-Path $PSScriptRoot '..\LORModingBase\LORModingBase\Resources\icon.png'
    $pickerType.GetMethod('ImportIcon',$instance).Invoke($picker,[object[]]@([string]$resource))|Out-Null
    $firstPath=$picker.FindName('LblIcon').Text
    Check ((Test-Path (Join-Path $workspace $firstPath)) -and $picker.FindName('SelectedIcon').Source -ne $null) 'External icons are copied into the mod and previewed immediately'
    $firstHash=(Get-FileHash (Join-Path $workspace $firstPath)).Hash
    $pickerType.GetMethod('ImportIcon',$instance).Invoke($picker,[object[]]@([string]$resource))|Out-Null
    Check ($firstPath -ne $picker.FindName('LblIcon').Text -and (Get-FileHash (Join-Path $workspace $firstPath)).Hash -eq $firstHash) 'Importing the same filename preserves the existing resource'
    $canvas=$picker.FindName('MapCanvas')
    $pickerType.GetMethod('UpdateSelection',$instance).Invoke($picker,@([double]440,[double]489.8))|Out-Null
    Check ($picker.FindName('LblPos').Text.Contains('X: 0') -and $picker.FindName('LblPos').Text.Contains('Y: 5556')) 'Cursor-to-node conversion includes the native 145-unit icon offset'
    Capture $picker 'story-map-star'
    $picker.FindName('CbxChapter').SelectedIndex=0;Capture $picker 'story-map-canard'
    Check ($picker.FindName('MapScroll').VerticalOffset -gt 1000) 'Chapter navigation reaches the bottom of the native map'
    $picker.FindName('BtnOK').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    Check ($script:position -eq '0,5556' -and $script:icon.StartsWith('Resource/StoryIcons/')) 'Confirmation returns both native coordinates and a portable relative icon path'
    Write-Output ('PASS: '+$passed+' story-map editor checks')
}finally{if($picker){$picker.Close()};$main.Close();$application.Shutdown()}
