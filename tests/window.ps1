# 창 시험. 플레이어를 실제로 켜서 조작한다. 실패가 있으면 0이 아닌 값으로 끝난다.
# 사용법: powershell -ExecutionPolicy Bypass -File tests\window.ps1
#         powershell -ExecutionPolicy Bypass -File tests\window.ps1 -Feature 화면-1       (기능 하나만)
#         powershell -ExecutionPolicy Bypass -File tests\window.ps1 -App artifacts\app\MusicPlayer.exe       (이미 만든 것을 시험)
# 쓰고 있는 플레이어와 그 설정은 건드리지 않는다. 시험 창이 여러 번 떴다 사라지지만 하던 일은 계속해도 된다.
param([string[]]$Feature, [string]$App)
$ErrorActionPreference = 'Stop'
$env:TESTINGPLATFORM_TELEMETRY_OPTOUT = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$root = Split-Path $PSScriptRoot
if ($App) { $env:CMP_APP = (Resolve-Path $App).Path }
else {
    # 배포본과 같은 Release로 시험한다
    $env:CMP_APP = $null
    dotnet build (Join-Path $root 'src\MusicPlayer\MusicPlayer.csproj') -c Release -p:Platform=x64 -v q --nologo
    if ($LASTEXITCODE) { throw '빌드에 실패했습니다.' }
}
dotnet build (Join-Path $PSScriptRoot 'MusicPlayer.WindowTests\MusicPlayer.WindowTests.csproj') -c Debug -p:Platform=x64 -v q --nologo
if ($LASTEXITCODE) { throw '빌드에 실패했습니다.' }
$exe = Join-Path $PSScriptRoot 'MusicPlayer.WindowTests\bin\x64\Debug\net10.0-windows10.0.26100.0\win-x64\MusicPlayer.WindowTests.exe'
$options = if ($Feature) { @('--filter', (($Feature | ForEach-Object { "TestCategory=$_" }) -join '|')) } else { @() }
& $exe @options
exit $LASTEXITCODE
