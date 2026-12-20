$ErrorActionPreference='Stop'
$root=Join-Path $PSScriptRoot '..\artifacts\media'
New-Item -ItemType Directory "$root\internal","$root\sd" -Force|Out-Null
# At zero seconds red, around one second blue, afterwards green.
ffmpeg -v error -y -f lavfi -i 'color=c=red:s=640x360:r=25:d=0.6' -f lavfi -i 'color=c=blue:s=640x360:r=25:d=0.8' -f lavfi -i 'color=c=green:s=640x360:r=25:d=8.6' -filter_complex '[0][1][2]concat=n=3:v=1:a=0[v]' -map '[v]' -c:v libx264 -g 75 -movflags +faststart "$root\internal\VID_20261219_124010_001.mp4"
if($LASTEXITCODE){throw 'ffmpeg'}
ffmpeg -v error -y -i "$root\internal\VID_20261219_124010_001.mp4" -vf scale=320:180 -c:v libx264 -f mp4 "$root\internal\LRV_20261219_124010_001.lrv"
if($LASTEXITCODE){throw 'ffmpeg LRV'}
ffmpeg -v error -y -f lavfi -i 'testsrc2=s=640x360:rate=25:duration=5' -c:v libx264 -g 50 "$root\sd\VID_20261218_093255_002.mp4"
Copy-Item "$root\sd\VID_20261218_093255_002.mp4" "$root\sd\LRV_20261218_093255_002.lrv" -Force
ffmpeg -v error -y -f lavfi -i 'smptebars=size=640x360' -frames:v 1 "$root\internal\IMG_20261217_173921_003.jpg"
ffmpeg -v error -y -f lavfi -i 'testsrc2=s=360x640:rate=25:duration=3' -c:v libx264 "$root\sd\VID_20261216_141500_004.mp4"
if($LASTEXITCODE){throw 'ffmpeg'}
