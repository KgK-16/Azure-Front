param([Parameter(Mandatory=$true)][ValidateSet("Seablade","Recon")][string]$Aircraft,
    [string]$Game="C:/Program Files (x86)/Steam/steamapps/common/SimplePlanes 2",
    [string]$Kit="$PSScriptRoot/../../Logs/SP2Kit")
$ErrorActionPreference="Stop"
$profilePath="$env:USERPROFILE/AppData/LocalLow/Jundroo/SimplePlanes 2"
$mod="$profilePath/Mods/Recorder.sp2-mod"
$editor="$profilePath/Crafts/__editor__.xml"
$settings="$profilePath/AppSettings.xml"
$craft=if($Aircraft -eq "Recon"){"XFA Recon"}else{"XFA Seablade 6.1"}
$path="$profilePath/Crafts/$craft.xml"
$expected=(Get-Content "$PSScriptRoot/../../Docs/Fighter/$Aircraft.json" -Raw | ConvertFrom-Json).sha256
if((Get-FileHash $path).Hash -ne $expected){throw "Review the new craft revision first"}
if(Get-Process 'SimplePlanes 2' -ErrorAction SilentlyContinue){throw 'Game already active'}
$xml=[IO.File]::ReadAllText($settings)
if(!(Test-Path $mod) -or !$xml.Contains('name="SP2 Flight Recorder"')){throw 'Install the persistent recorder first'}
$dir=(New-Item -ItemType Directory -Path "$Kit/Run-$Aircraft-$(Get-Date -Format yyyyMMdd-HHmmss)").FullName
Copy-Item $editor,$settings "$dir/"
$flag=if($Aircraft -eq "Recon"){"-afRecon"}else{""}
try {
    Copy-Item $path $editor
    $process=Start-Process "$Game/SimplePlanes 2.exe" -WorkingDirectory $Game -WindowStyle Hidden -ArgumentList "-screen-fullscreen 0 -screen-width 960 -screen-height 540 -logFile `"$dir/game.log`" -afRecorder $flag" -PassThru
    $process.WaitForExit()
    $line=Select-String -Path "$dir/game.log" -Pattern '^AF recorder output (.+)$' | Select-Object -Last 1
    $result=$line.Matches[0].Groups[1].Value
    if((Get-Content "$result/status" -Tail 1) -ne 'complete'){throw "Check $dir/game.log"}
    Write-Output $result
} finally {
    # Never overwrite concurrent changes to the editor snapshot.
    if((Get-FileHash $editor).Hash -eq $expected){Copy-Item "$dir/__editor__.xml" $editor}
    else {Write-Warning "Editor changed during the flight. Backup at $dir"}
}
