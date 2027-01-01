# 시험용 음원을 만든다. 모두 계산으로 만든 소리라 저작권이 없다. 만든 파일은 저장소에 넣어 두므로 음원을 바꿀 때만 돌린다.
# 사용법: powershell -ExecutionPolicy Bypass -File tests\audio\make.ps1
# 필요한 것: ffmpeg (winget install Gyan.FFmpeg)
#
# sweep-*: 높이가 고르게 오르는 소리(300Hz에서 시작해 1초에 40Hz씩). 높이로 지금 몇 초를 재생하는지 알 수 있다.
#          앞부분에만 잡음을 섞어, 가변 비트레이트에서 앞뒤의 비트레이트가 다르게 한다.
# six-*, eight-*: 채널마다 높이가 다른 소리(Tones.cs의 표와 같아야 한다). 채널이 뒤바뀌면 드러난다.
$ErrorActionPreference = 'Stop'
$out = $PSScriptRoot
$temp = Join-Path ([IO.Path]::GetTempPath()) "cmp-audio-$PID"
New-Item -ItemType Directory $temp | Out-Null

function Invoke-Encoder([string]$from, [string]$to, [string[]]$options) {
    & ffmpeg -v error -y -i (Join-Path $temp $from) -map_metadata -1 -fflags +bitexact -flags:a +bitexact @options (Join-Path $out $to)
    if ($LASTEXITCODE) { throw "$to 을(를) 만들지 못했습니다." }
}
function New-Sound([string]$name, [string]$expression, [int]$rate, [double]$seconds, [string]$layout) {
    & ffmpeg -v error -y -f lavfi -i "aevalsrc='$expression':s=${rate}:d=${seconds}:c=$layout" -c:a pcm_s24le (Join-Path $temp $name)
    if ($LASTEXITCODE) { throw "$name 을(를) 만들지 못했습니다." }
}
function Get-Tones([int[]]$tones) { ($tones | ForEach-Object { "0.4*sin(2*PI*$_*t)" }) -join '|' }

try {
    $sweep = '0.4*sin(2*PI*(300*t+20*t*t))'
    New-Sound 'sweep.wav' "$sweep+if(lt(t\,3)\,0.25*(random(0)-0.5)\,0)" 44100 10 mono
    New-Sound 'sweep-48.wav' "$sweep+if(lt(t\,3)\,0.25*(random(0)-0.5)\,0)" 48000 10 mono
    New-Sound 'sweep-96.wav' $sweep 96000 4 stereo
    New-Sound 'sweep-short.wav' $sweep 44100 4 mono
    # 비트레이트가 계속 바뀌는 긴 소리. 1초에 10Hz씩 오른다
    New-Sound 'sweep-long.wav' '0.4*sin(2*PI*(300*t+5*t*t))+0.15*(random(0)-0.5)*(1+sin(2*PI*t/7))' 44100 120 mono
    New-Sound 'six.wav' (Get-Tones 300, 500, 700, 80, 1100, 1300) 48000 2 '5.1'
    New-Sound 'eight.wav' (Get-Tones 300, 500, 700, 80, 1100, 1300, 1500, 1700) 48000 2 '7.1'
    New-Sound 'blip.wav' '0.4*sin(2*PI*440*t)' 44100 0.7 mono

    Invoke-Encoder 'sweep.wav' 'sweep.flac' @('-c:a', 'flac', '-sample_fmt', 's16')
    Invoke-Encoder 'sweep-96.wav' 'sweep-96k24.flac' @('-c:a', 'flac', '-sample_fmt', 's32')
    Invoke-Encoder 'sweep.wav' 'sweep-cbr.mp3' @('-c:a', 'libmp3lame', '-b:a', '128k')
    Invoke-Encoder 'sweep.wav' 'sweep-nolength.mp3' @('-c:a', 'libmp3lame', '-q:a', '4', '-write_xing', '0', '-id3v2_version', '0')
    Invoke-Encoder 'sweep-long.wav' 'sweep-vbr-long.mp3' @('-c:a', 'libmp3lame', '-q:a', '4')
    Invoke-Encoder 'sweep-48.wav' 'sweep-aac.m4a' @('-c:a', 'aac', '-b:a', '96k')
    Invoke-Encoder 'sweep.wav' 'sweep-alac.m4a' @('-c:a', 'alac', '-sample_fmt', 's16p')
    Invoke-Encoder 'sweep-96.wav' 'sweep-96k24-alac.m4a' @('-c:a', 'alac', '-sample_fmt', 's32p')
    Invoke-Encoder 'sweep-48.wav' 'sweep.aac' @('-c:a', 'aac', '-b:a', '96k', '-f', 'adts')
    Invoke-Encoder 'sweep-short.wav' 'sweep.wav' @('-c:a', 'pcm_s16le')
    Invoke-Encoder 'sweep.wav' 'sweep.wma' @('-c:a', 'wmav2', '-b:a', '96k')
    Invoke-Encoder 'sweep-48.wav' 'sweep-vorbis.ogg' @('-c:a', 'libvorbis')
    Invoke-Encoder 'sweep-48.wav' 'sweep.opus' @('-c:a', 'libopus', '-b:a', '64k')
    Copy-Item (Join-Path $out 'sweep.opus') (Join-Path $out 'sweep-opus.ogg')       # 확장자는 .ogg이고 내용은 Opus인 파일
    Invoke-Encoder 'blip.wav' 'blip.flac' @('-c:a', 'flac', '-sample_fmt', 's16')
    Invoke-Encoder 'blip.wav' 'blip.ogg' @('-c:a', 'libvorbis')

    foreach ($name in 'six', 'eight') {
        Invoke-Encoder "$name.wav" "$name.flac" @('-c:a', 'flac', '-sample_fmt', 's16')
        Invoke-Encoder "$name.wav" "$name.ogg" @('-c:a', 'libvorbis')
        Invoke-Encoder "$name.wav" "$name.opus" @('-c:a', 'libopus', '-mapping_family', '1', '-b:a', '256k')
    }
    Invoke-Encoder 'six.wav' 'six.m4a' @('-c:a', 'aac', '-b:a', '384k')
}
finally { Remove-Item $temp -Recurse -Force }
Get-ChildItem $out -Exclude make.ps1 | Measure-Object Length -Sum | ForEach-Object { "{0}개, {1:0.0} MB" -f $_.Count, ($_.Sum / 1MB) }
