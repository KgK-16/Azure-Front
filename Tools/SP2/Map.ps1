param([string]$Game="C:/Program Files (x86)/Steam/steamapps/common/SimplePlanes 2")
$ErrorActionPreference="Stop"
if(Get-Process 'SimplePlanes 2' -ErrorAction SilentlyContinue){throw 'Close SP2 first'}
$root="$env:USERPROFILE/AppData/LocalLow/Jundroo/SimplePlanes 2"
$dest=(New-Item -ItemType Directory -Force "$root/FlightRecorder").FullName
$snapshot="$root/Crafts/__editor__.xml"
$craft=([xml](Get-Content $snapshot -Raw)).Aircraft.name
if(!$craft){throw 'No named editor snapshot'}
if(!(Test-Path "$root/Mods/Recorder.sp2-mod")){throw 'Install the recorder first'}
[IO.File]::WriteAllText("$dest/request.txt",$craft)
$log="$dest/Map-$(Get-Date -Format yyyyMMdd-HHmmss).log"
$hash=(Get-FileHash $snapshot).Hash
$p=Start-Process "$Game/SimplePlanes 2.exe" -WorkingDirectory $Game -WindowStyle Hidden -ArgumentList "-screen-fullscreen 0 -screen-width 960 -screen-height 540 -logFile `"$log`" -afMap" -PassThru
if(!$p.WaitForExit(150000)){
    [void]$p.CloseMainWindow()
    throw "Timeout, check $log"
}
if($hash -ne (Get-FileHash $snapshot).Hash){throw 'Snapshot changed during run'}
$line=Select-String -Path $log -Pattern '^AF profile output (.+)$' | Select-Object -Last 1
if(!$line){throw "No profile, check $log"}
$folder=$line.Matches[0].Groups[1].Value
if((Get-Content "$folder/status") -ne 'complete'){throw "Interrupted, check $log"}
Set-Content "$folder/source.sha256" $hash
& python -B -X utf8 "$PSScriptRoot/Summary.py" $folder
if($LASTEXITCODE){throw "Check raw data in $folder"}
