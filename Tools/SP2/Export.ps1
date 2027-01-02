param([Parameter(Mandatory=$true)][string]$Craft,
    [string]$Game="C:/Program Files (x86)/Steam/steamapps/common/SimplePlanes 2",
    [string]$Blender="C:/Program Files/Blender Foundation/Blender 5.3/blender.exe",
    [string]$Destination="$PSScriptRoot/../../Logs/Geometry")
$ErrorActionPreference='Stop'
if(!(Test-Path -LiteralPath $Blender)){throw "Blender not found: $Blender"}
$root="$env:USERPROFILE/AppData/LocalLow/Jundroo/SimplePlanes 2"
if(Get-Process 'SimplePlanes 2' -ErrorAction SilentlyContinue){throw 'Close SP2 before exporting'}
if(!(Test-Path "$root/Mods/Recorder.sp2-mod")){throw 'Install the geometry-enabled recorder first'}
$source=(Get-Item -LiteralPath $Craft).FullName
$name=([xml](Get-Content -LiteralPath $source -Raw -Encoding UTF8)).Aircraft.name
if(!$name){throw 'No aircraft name'}
$dir=(New-Item -ItemType Directory -Path "$Destination/$(Get-Date -Format yyyyMMdd-HHmmssfff)" -Force).FullName
$backup=(New-Item -ItemType Directory -Path "$dir/backup").FullName
$editor="$root/Crafts/__editor__.xml"
$files=@($editor,"$editor.bak")
foreach($file in $files){if(Test-Path $file){Copy-Item -LiteralPath $file -Destination $backup}}
Copy-Item -LiteralPath $source -Destination "$dir/source.xml"
[IO.File]::WriteAllText("$dir/request.txt",$name)
Write-Output $dir
try {
    Copy-Item "$dir/source.xml" $editor
    $p=Start-Process "$Game/SimplePlanes 2.exe" -WorkingDirectory $Game -WindowStyle Hidden -ArgumentList "-screen-fullscreen 0 -screen-width 960 -screen-height 540 -logFile `"$dir/game.log`" -afGeometry `"$dir`"" -PassThru
    if(!$p.WaitForExit(90000)){
        [void]$p.CloseMainWindow()
        [void]$p.WaitForExit(15000)
        throw "Designer timeout. Backup at $backup"
    }
    if(!(Test-Path "$dir/complete")){throw "Check $dir/game.log"}
} finally {
    if(Get-Process 'SimplePlanes 2' -ErrorAction SilentlyContinue){throw "SP2 still running. Backup at $backup"}
    foreach($file in $files){
        $old=Join-Path $backup (Split-Path $file -Leaf)
        if(Test-Path $old){
            if(Test-Path $file){Copy-Item -LiteralPath $file -Destination "$dir/after-$(Split-Path $file -Leaf)"}
            Copy-Item -LiteralPath $old -Destination $file
            if((Get-FileHash $file).Hash -ne (Get-FileHash $old).Hash){throw "Restore failed: $file"}
        }elseif(Test-Path $file){Move-Item -LiteralPath $file -Destination $dir}
    }
}
if((Get-FileHash -LiteralPath $source).Hash -ne (Get-FileHash "$dir/source.xml").Hash){throw 'Source changed'}
$convert=Start-Process $Blender -WindowStyle Hidden -ArgumentList "-b --factory-startup --python-exit-code 1 --python `"$PSScriptRoot/Convert.py`" -- `"$dir`"" -RedirectStandardOutput "$dir/convert.log" -RedirectStandardError "$dir/errors.log" -Wait -PassThru
if($convert.ExitCode -or !(Test-Path "$dir/verification.json")){throw "Check $dir/errors.log"}
Get-Content "$dir/verification.json" -Raw
